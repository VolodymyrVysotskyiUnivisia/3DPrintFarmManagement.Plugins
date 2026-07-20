using Base;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement.Shared.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PrintFarmManagement
{
    public class RouteModelToQueue : IPlugin
    {
        private const string PreImageName = "RouteModelToQueuePreImage";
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
                    // Order - 20
                    // Message - Create, Update
                    // Stage - Pre-Operation (20)
                    // Trigger fields (Update) - statuscode, u1_printer
                    // Image - PreImage (Alias: PreImage, Fields: u1_printer)
                    // Description:
                    // Intercepts models being sent to print. If the target printer is currently Busy, automatically overrides the Target status to "In Queue".
                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);

                    var model = Extentions.GetMergedEntity(entity, context, PreImageName);
                    var modelStatus = model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.U1_ModelStatus);

                    if (modelStatus == null || modelStatus.Value != (int)U1_ModelStatus.Printing)
                    {
                        return;
                    }

                    var printerRef = model.GetAttributeValue<EntityReference>(U1_Model.Fields.U1_Printer);

                    if (printerRef == null)
                    {
                        tracer.Trace("The model is not bound to any printer. Nothing to update.");
                        return;
                    }

                    var printer = GetPrinterById(service, printerRef.Id);

                    if (printer == null)
                    {
                        tracer.Trace("Not found printer");
                        return;
                    }

                    var printerStatus = printer.GetAttributeValue<OptionSetValue>(U1_Printer.Fields.U1_PrinterStatus);

                    if (printerStatus != null && printerStatus.Value == (int)CRA2A_PrinterStatus.Busy)
                    {
                        tracer.Trace("Printer is Busy");
                        entity[U1_Model.Fields.U1_ModelStatus] = new OptionSetValue((int)U1_ModelStatus.InQueue);
                        entity[U1_Model.Fields.U1_QueuedOn] = DateTime.Now;

                        tracer.Trace("status Id: {0}", entity.GetAttributeValue<OptionSetValue>(U1_Model.Fields.U1_ModelStatus).Value.ToString());
                    }

                    tracer.Trace("End of PluginName - {0}", DateTime.UtcNow);
                }
                catch (Exception ex)
                {
                    tracer.Trace("Plugin Exception: {0}", ex.ToString());
                    throw new InvalidPluginExecutionException(Constants.UnexpectedErrorMassage);
                }
            }
        }

        private Entity GetPrinterById(IOrganizationService service, Guid printerId)
        {
            var printer = service.Retrieve(
                        U1_Printer.EntityLogicalName,
                        printerId,
                        new ColumnSet(U1_Printer.Fields.U1_PrinterStatus)
                        );
            return printer;
        }
    }
}