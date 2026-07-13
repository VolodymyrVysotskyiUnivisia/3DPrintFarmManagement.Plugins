using Base;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement;
using PrintFarmManagement.Shared.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PrintFarmManagement
{
    public class ValidateModelPrinterCapabilities : IPlugin
    {
        private const string ValidateModelPrinterCapabilitiesPreImage = "ValidateModelPrinterCapabilitiesPreImage";

        public void Execute(IServiceProvider serviceProvider)
        {
            var tracer = serviceProvider.Get<ITracingService>();
            var context = serviceProvider.Get<IPluginExecutionContext>();
            var serviceFactory = serviceProvider.Get<IOrganizationServiceFactory>();
            var service = serviceFactory.CreateOrganizationService(context.UserId);

            if (context.InputParameters.Contains(Constants.Target) && context.InputParameters[Constants.Target] is Entity)
            {
                var entity = (Entity)context.InputParameters[Constants.Target];
                try
                {
                    // Order - 10
                    // Message - Create, Update
                    // Stage - Pre-Operation (20)
                    // Trigger fields (Update) - u1_printer, u1_size, u1_ismulticolor
                    // Image - PreImage (Alias: ValidateModelPrinterCapabilitiesPreImage, Fields: u1_printer, u1_size, u1_ismulticolor)
                    // Description:
                    // Validates if the selected printer supports the model's multi-color requirement and bed size limits. Throws an error if validation fails.
                    tracer.Trace("=== Start of ValidateModelPrinterCapabilities ===");

                    var model = Extentions.GetMergedEntity(entity, context, ValidateModelPrinterCapabilitiesPreImage);
                    var printerRef = model.GetAttributeValue<EntityReference>(U1_Model.Fields.U1_Printer);
                    var size = model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.U1_Size);
                    var isMultiColor = model.GetAttributeValue<bool>(U1_Model.Fields.U1_IsMultiColor);

                    if (size == null)
                    {
                        tracer.Trace("The size is not specified, no verification is required. Entrance.");
                        return;
                    }

                    if (printerRef == null)
                    {
                        tracer.Trace("The printer is not specified, no verification is required. Entrance.");
                        return;
                    }

                    Entity printerRecord = GetPrinterById(service, printerRef.Id);
                    if (printerRecord == null)
                    {
                        tracer.Trace("Referenced printer record not found: {0}", printerRef.Id);
                        return;
                    }

                    var printerSupportsColor = printerRecord.GetAttributeValue<bool>(U1_Printer.Fields.U1_SupportsMultiColor);
                    var printerBedSize = printerRecord.GetAttributeValue<OptionSetValue>(U1_Printer.Fields.U1_BedSize);

                    if (printerBedSize == null)
                    {
                        throw new InvalidPluginExecutionException("Error: The selected printer does not have a defined bed size!");
                    }

                    if (isMultiColor == true && printerSupportsColor == false)
                    {
                        tracer.Trace("Validation Failed: Multi-color mismatch.");
                        throw new InvalidPluginExecutionException("Error: The model requires multi-color printing, but the selected printer does not support it!");
                    }

                    if (size.Value != printerBedSize.Value)
                    {
                        tracer.Trace("Validation Failed: Size mismatch.");
                        throw new InvalidPluginExecutionException("Error: The size of the model exceeds the dimensions of the bed of the selected printer!");
                    }

                    tracer.Trace("=== End of ValidateModelPrinterCapabilities ===");
                }
                catch (InvalidPluginExecutionException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    tracer.Trace("System Plugin Exception: {0}", ex.ToString());
                    throw new InvalidPluginExecutionException(Constants.UnexpectedErrorMassage);
                }
            }
        }

        private Entity GetPrinterById(IOrganizationService service, Guid printerId)
        {
            var printer = service.Retrieve(
                        U1_Printer.EntityLogicalName,
                        printerId,
                        new ColumnSet(U1_Printer.Fields.U1_BedSize, U1_Printer.Fields.U1_SupportsMultiColor)
                        );
            return printer;
        }
    }
}