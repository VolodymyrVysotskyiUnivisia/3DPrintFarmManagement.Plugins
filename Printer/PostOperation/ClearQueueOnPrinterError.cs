using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement.Shared.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PrintFarmManagement
{
    public class ClearQueueOnPrinterError : IPlugin
    {
        private const string PreImageName = "ClearQueueOnPrinterErrorPreImage";
        public void Execute(IServiceProvider serviceProvider)
        {
            var tracer = serviceProvider.Get<ITracingService>();
            var context = serviceProvider.Get<IPluginExecutionContext>();
            var serviceFactory = serviceProvider.Get<IOrganizationServiceFactory>();
            var service = serviceFactory.CreateOrganizationService(null);

            if (context.InputParameters.Contains(Constants.Target) && context.InputParameters[Constants.Target] is Entity)
            {
                var entity = (Entity)context.InputParameters[Constants.Target];
                try
                {
                    // Order - 1
                    // Message - Update
                    // Stage - Post-Operation (40)
                    // Trigger fields - u1_printerstatus
                    // Image - PreImage (Alias: ClearQueueOnPrinterErrorPreImage, Fields: u1_printerstatus, u1_bedsize, u1_supportsmulticolor)
                    // Description:
                    // Automatically detects printer failures. Reroutes pending model queues to identical free hardware resources
                    // and updates printer allocation statuses dynamically.
                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);
                    var printer = Extentions.GetMergedEntity(entity, context, PreImageName);
                    var printerStatus = printer.GetAttributeValue<OptionSetValue>(U1_Printer.Fields.U1_PrinterStatus);

                    if (printerStatus == null || printerStatus.Value != (int)CRA2A_PrinterStatus.Error)
                    {
                        return;
                    }

                    var modelsInQueue = GetModelsInQueue(service, printer.Id);

                    if (modelsInQueue.Count == 0)
                    {
                        return;
                    }

                    var freeSimilarPrinter = FindFreeSimilarPrinter(service, printer);

                    if (freeSimilarPrinter == null)
                    {
                        throw new InvalidPluginExecutionException("No free similar printer found. Please check the printer status and try again.");
                    }

                    freeSimilarPrinter[U1_Printer.Fields.U1_PrinterStatus] = new OptionSetValue((int)CRA2A_PrinterStatus.Busy);
                    service.Update(freeSimilarPrinter);

                    foreach (var model in modelsInQueue)
                    {
                        model[U1_Model.Fields.U1_Printer] = freeSimilarPrinter.ToEntityReference();
                        model[U1_Model.Fields.U1_ModelStatus] = new OptionSetValue((int)U1_ModelStatus.InQueue);
                        service.Update(model);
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

        private List<Entity> GetModelsInQueue(IOrganizationService service, Guid printerId)
        {
            QueryExpression query = new QueryExpression(U1_Model.EntityLogicalName)
            {
                Criteria = new FilterExpression(LogicalOperator.And)
                {
                    Conditions ={
                    new ConditionExpression(U1_Model.Fields.U1_Printer, ConditionOperator.Equal, printerId),
                    new ConditionExpression(U1_Model.Fields.U1_ModelStatus, ConditionOperator.Equal, (int)U1_ModelStatus.InQueue)
                }
                }
            };

            return service.RetrieveMultiple(query).Entities.ToList();
        }
        private Entity FindFreeSimilarPrinter(IOrganizationService service, Entity printer)
        {
            var bedSize = printer.GetAttributeValue<OptionSetValue>(U1_Printer.Fields.U1_BedSize);
            var supportsmulticolor = printer.GetAttributeValue<bool>(U1_Printer.Fields.U1_SupportsMultiColor);

            if (bedSize == null)
            {
                return null;
            }
            QueryExpression query = new QueryExpression(U1_Printer.EntityLogicalName)
            {
                Criteria = new FilterExpression(LogicalOperator.And)
                {
                    Conditions ={
                    new ConditionExpression(U1_Printer.Fields.U1_BedSize, ConditionOperator.Equal, bedSize.Value),
                    new ConditionExpression(U1_Printer.Fields.U1_SupportsMultiColor, ConditionOperator.Equal, supportsmulticolor),
                    new ConditionExpression(U1_Printer.Fields.U1_PrinterStatus, ConditionOperator.Equal, (int)CRA2A_PrinterStatus.Free)
                }
                }
            };

            return service.RetrieveMultiple(query).Entities.FirstOrDefault();
        }
    }
}
