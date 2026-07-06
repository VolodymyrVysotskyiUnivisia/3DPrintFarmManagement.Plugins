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
            tracer.Trace("INIT: Got ITracingService");

            var context = serviceProvider.Get<IPluginExecutionContext>();
            tracer.Trace("INIT: Got IPluginExecutionContext. Stage: {0}, Message: {1}", context.Stage, context.MessageName);

            var serviceFactory = serviceProvider.Get<IOrganizationServiceFactory>();
            var service = serviceFactory.CreateOrganizationService(context.UserId);
            tracer.Trace("INIT: Got IOrganizationService");

            if (context.InputParameters.Contains(Constants.Target) && context.InputParameters[Constants.Target] is Entity)
            {
                var entity = (Entity)context.InputParameters[Constants.Target];
                tracer.Trace("CONTEXT: Target entity extracted. LogicalName: {0}, Id: {1}", entity.LogicalName, entity.Id);

                try
                {
                    // Order - 1
                    // Message - Create, Update
                    // Stage - Pre-Operation (20)
                    // Trigger fields (Update) - statuscode, u1_printer
                    // Image - PreImage (Alias: PreImage, Fields: u1_printer)
                    // Description:
                    // Intercepts models being sent to print. If the target printer is currently Busy, automatically overrides the Target status to "In Queue".
                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);

                    tracer.Trace("STEP 1: Calling Extentions.GetMergedEntity");
                    var model = Extentions.GetMergedEntity(entity, context, PreImageName);
                    tracer.Trace("STEP 1: model merged successfully.");

                    tracer.Trace("STEP 2: Getting StatusCode from model");
                    var status = model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.StatusCode);
                    tracer.Trace("STEP 2: status object is null? {0}", status == null);

                    tracer.Trace("STEP 3: Checking if status.Value != Printing");
                    if (status.Value != (int)U1_Model_StatusCode.Printing)
                    {
                        tracer.Trace("STEP 3: Condition met: Status.Value ({0}) is NOT Printing ({1}). Returning.", status.Value, (int)U1_Model_StatusCode.Printing);
                        return;
                    }
                    tracer.Trace("STEP 3: Condition passed: Status IS Printing.");

                    tracer.Trace("STEP 4: Getting U1_Printer reference from model");
                    var printerRef = model.GetAttributeValue<EntityReference>(U1_Model.Fields.U1_Printer);
                    tracer.Trace("STEP 4: printerRef object is null? {0}", printerRef == null);

                    if (printerRef == null)
                    {
                        tracer.Trace("The model is not bound to any printer. Nothing to update.");
                        return;
                    }
                    tracer.Trace("STEP 4: PrinterRef info: LogicalName: {0}, Id: {1}", printerRef.LogicalName, printerRef.Id);

                    tracer.Trace("STEP 5: Calling GetPrinterById");
                    var printer = GetPrinterById(service, printerRef.Id);
                    tracer.Trace("STEP 5: printer retrieved. Is null? {0}", printer == null);

                    tracer.Trace("STEP 6: Getting printerStatus OptionSetValue from printer object");
                    var printerStatus = printer.GetAttributeValue<OptionSetValue>(U1_Printer.Fields.StatusCode);
                    tracer.Trace("STEP 6: printerStatus object is null? {0}", printerStatus == null);
                    tracer.Trace("STEP 6: printerStatus.Value: {0}", printerStatus?.Value);

                    if (printer == null)
                    {
                        tracer.Trace("Not found printer");
                        return;
                    }

                    tracer.Trace("STEP 7: Checking if printerStatus.Value == Busy");
                    tracer.Trace("STEP 6: printerStatus.Value: {0}", printerStatus?.Value);
                    if (printerStatus.Value == (int)U1_Printer_StatusCode.Busy)
                    {
                        tracer.Trace("STEP 6: printerStatus.Value: {0}", printerStatus?.Value);
                        tracer.Trace("Printer is Busy");

                        tracer.Trace("STEP 8: Assigning values to 'model' object");
                        model[U1_Model.Fields.StatusCode] = new OptionSetValue((int)U1_Model_StatusCode.InQueue);
                        model[U1_Model.Fields.U1_QueuedOn] = DateTime.Now;

                        tracer.Trace("Updating model status to In Queue");
                        tracer.Trace("status Id: {0}", model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.StatusCode).Value.ToString());
                    }
                    else
                    {
                        tracer.Trace("STEP 7: Printer is NOT Busy. Current printerStatus.Value: {0}", printerStatus.Value);
                    }

                    tracer.Trace("End of PluginName - {0}", DateTime.UtcNow);
                }
                catch (Exception ex)
                {
                    tracer.Trace("Plugin Exception: {0}", ex.ToString());
                    throw new InvalidPluginExecutionException(Constants.UnexpectedErrorMassage);
                }
            }
            else
            {
                tracer.Trace("SKIP: Target is not present or not an Entity.");
            }
        }

        private Entity GetPrinterById(IOrganizationService service, Guid printerId)
        {
            var printer = service.Retrieve(
                        U1_Printer.EntityLogicalName,
                        printerId,
                        new ColumnSet(U1_Printer.Fields.StatusCode)
                        );
            return printer;
        }
    }
}