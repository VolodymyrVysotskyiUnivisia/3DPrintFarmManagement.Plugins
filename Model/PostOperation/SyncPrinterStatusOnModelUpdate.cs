using Base;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using PrintFarmManagement;
using PrintFarmManagement.Shared.Helpers;
using System;
using System.IdentityModel.Protocols.WSTrust;

namespace PrintFarmManagement
{
    public class SyncPrinterStatusOnModelUpdate : IPlugin
    {
        private const string SyncPrinterStatusOnModelUpdatePreImage = "SyncPrinterStatusOnModelUpdatePreImage";

        public void Execute(IServiceProvider serviceProvider)
        {
            // Order - 1
            // Message - Update
            // Stage - Post-Operation (40)
            // Trigger fields - statuscode
            // Image - PreImage (Alias: SyncPrinterStatusOnModelUpdatePreImage, Fields: u1_printer)
            // Description: Synchronizes the status of the printer based on the update to the model's status
            var tracer = serviceProvider.Get<ITracingService>();
            var context = serviceProvider.Get<IPluginExecutionContext>();
            var serviceFactory = serviceProvider.Get<IOrganizationServiceFactory>();
            var service = serviceFactory.CreateOrganizationService(context.UserId);

            if (context.InputParameters.Contains(Constants.Target) && context.InputParameters[Constants.Target] is Entity)
            {
                var entity = (Entity)context.InputParameters[Constants.Target];

                try
                {
                    var model = Extentions.GetMergedEntity(entity, context, SyncPrinterStatusOnModelUpdatePreImage);
                    var statusCode = model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.StatusCode);

                    if (statusCode == null)
                    {
                        return;
                    }

                    if (statusCode.Value != (int)U1_Model_StatusCode.Printing
                        && statusCode.Value != (int)U1_Model_StatusCode.Completed)
                    {
                        return;
                    }

                    var printerRef = model.GetAttributeValue<EntityReference>(U1_Model.Fields.U1_Printer);

                    if (printerRef == null)
                    {
                        return;
                    }

                    var printerToUpdate = new Entity(printerRef.LogicalName, printerRef.Id);

                    if (statusCode.Value == (int)U1_Model_StatusCode.Printing)
                    {
                        printerToUpdate[U1_Printer.Fields.StatusCode] = new OptionSetValue((int)U1_Printer_StatusCode.Busy);
                    }
                    else if (statusCode.Value == (int)U1_Model_StatusCode.Completed)
                    {
                        printerToUpdate[U1_Printer.Fields.StatusCode] = new OptionSetValue((int)U1_Printer_StatusCode.Free);
                    }

                    service.Update(printerToUpdate);

                    tracer.Trace("END: SyncPrinterStatusOnModelUpdate completed at {0}", DateTime.UtcNow);
                }
                catch (Exception ex)
                {
                    tracer.Trace("EXCEPTION CAUGHT in SyncPrinterStatusOnModelUpdate!");
                    tracer.Trace("Exception Type: {0}", ex.GetType().Name);
                    tracer.Trace("Message: {0}", ex.Message);
                    tracer.Trace("StackTrace: {0}", ex.StackTrace);

                    if (ex.InnerException != null)
                    {
                        tracer.Trace("Inner Exception Message: {0}", ex.InnerException.Message);
                    }

                    throw new InvalidPluginExecutionException(Constants.UnexpectedErrorMassage);
                }
            }
            else
            {
                tracer.Trace("SKIP: Context InputParameters does not contain 'Target' or it is not of type Entity.");
            }
        }
    }
}