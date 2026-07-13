using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement.Shared.Helpers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;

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
                    // Order - 50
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
                    //------------------------------
                    var freeSimilarPrinter = FindFreeSimilarPrinter(service, printer);

                    if (freeSimilarPrinter != null)
                    {
                        foreach (var model in modelsInQueue)
                        {
                            model[U1_Model.Fields.U1_Printer] = freeSimilarPrinter.ToEntityReference();
                            model[U1_Model.Fields.U1_ModelStatus] = new OptionSetValue((int)U1_ModelStatus.InQueue);
                            service.Update(model);
                        }
                        return;
                    }

                    var similarPrintersQueueCounts = FindSimilarPrinterAndCalculateQueueCounts(service, tracer, printer);

                    if(similarPrintersQueueCounts == null)
                    {
                        tracer.Trace("No suitable similar printers found.");
                        throw new InvalidPluginExecutionException("No suitable similar printers found.");
                    }

                    foreach(var model in modelsInQueue)
                    {
                        Guid bestPrinterId = similarPrintersQueueCounts.OrderBy(p => p.Value).First().Key;
                        Entity updateModel = new Entity(U1_Model.EntityLogicalName, model.Id)
                        {
                            [U1_Model.Fields.U1_Printer] = new EntityReference(U1_Printer.EntityLogicalName, bestPrinterId)
                        };
                        service.Update(updateModel);
                        similarPrintersQueueCounts[bestPrinterId]++;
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

        private Dictionary<Guid, int> FindSimilarPrinterAndCalculateQueueCounts(IOrganizationService service, ITracingService tracer, Entity printer)
        {
            var bedSize = printer.GetAttributeValue<OptionSetValue>(U1_Printer.Fields.U1_BedSize);
            var supportsmulticolor = printer.GetAttributeValue<bool>(U1_Printer.Fields.U1_SupportsMultiColor);

            if (bedSize == null)
            {
                return null;
            }

            QueryExpression printerQuery = new QueryExpression(U1_Printer.EntityLogicalName)
            {
                Criteria = new FilterExpression(LogicalOperator.And)
                {
                    Conditions ={
                    new ConditionExpression(U1_Printer.Fields.U1_PrinterStatus, ConditionOperator.NotEqual, (int)CRA2A_PrinterStatus.Error),
                    new ConditionExpression(U1_Printer.Fields.U1_BedSize, ConditionOperator.Equal, bedSize.Value),
                    new ConditionExpression(U1_Printer.Fields.U1_SupportsMultiColor, ConditionOperator.Equal, supportsmulticolor),
                }
                }
            };

            var printers = service.RetrieveMultiple(printerQuery).Entities.ToList();
            var printersId = printers.Select(p => p.Id).ToList();

            QueryExpression modelQuery = new QueryExpression(U1_Model.EntityLogicalName)
            {
                ColumnSet = new ColumnSet(U1_Model.Fields.U1_Printer),
                Criteria = new FilterExpression(LogicalOperator.And)
                {
                    Conditions ={
                    new ConditionExpression(U1_Model.Fields.U1_Printer, ConditionOperator.In, printersId.Cast<Object>().ToArray()),
                    new ConditionExpression(U1_Model.Fields.U1_ModelStatus, ConditionOperator.Equal, (int)U1_ModelStatus.InQueue)
                }
                }
            };

            var modelsInQueue = service.RetrieveMultiple(modelQuery).Entities.ToList();

            Dictionary<Guid,int> printerQueueCounts = modelsInQueue.GroupBy(m =>m.GetAttributeValue<EntityReference>(U1_Model.Fields.U1_Printer)?.Id ?? Guid.Empty)
                .ToDictionary(g => g.Key, g => g.Count());

            return printerQueueCounts;
        }
    }
}
