using Base;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement.Shared.Helpers;
using System;

namespace PrintFarmManagement
{
    public class PreventPrinterDelete : IPlugin
    {
        private const string PreImagePrinter = "PreventPrinterDeletePreImage";

        public void Execute(IServiceProvider serviceProvider)
        {
            var tracer = serviceProvider.Get<ITracingService>();
            var context = serviceProvider.Get<IPluginExecutionContext>();
            var serviceFactory = serviceProvider.Get<IOrganizationServiceFactory>();
            var service = serviceFactory.CreateOrganizationService(context.UserId);

            if (context.InputParameters.Contains(Constants.Target) && context.InputParameters[Constants.Target] is EntityReference entityReference)
            {
                if (entityReference.LogicalName != U1_Printer.EntityLogicalName) return;

                try
                {
                    tracer.Trace("Start of PreventPrinterDelete - {0}", DateTime.UtcNow);

                    if (!context.PreEntityImages.Contains(PreImagePrinter))
                    {
                        throw new InvalidPluginExecutionException("Configuration error: PreImage Alias mismatch or missing.");
                    }

                    U1_Printer printer = context.PreEntityImages[PreImagePrinter].ToEntity<U1_Printer>();

                    QueryExpression query = new QueryExpression(U1_Model.EntityLogicalName)
                    {
                        ColumnSet = new ColumnSet(U1_Model.Fields.Id),
                    };

                    query.Criteria.AddCondition(U1_Model.Fields.U1_Printer, ConditionOperator.Equal, printer.Id);
                    query.Criteria.AddCondition(U1_Model.Fields.StatusCode, ConditionOperator.Equal, (int)U1_Model_StatusCode.InQueue);

                    EntityCollection result = service.RetrieveMultiple(query);

                    tracer.Trace("Printer Status: {0}, Models in queue: {1}", printer.StatusCode, result.Entities.Count);

                    if (printer.StatusCode == U1_Printer_StatusCode.Busy || result.Entities.Count > 0)
                    {
                        tracer.Trace("Block.");
                        throw new InvalidPluginExecutionException("Stop! Cannot delete a printer that is currently running or has models in the queue. Cancel all orders first.");
                    }

                    tracer.Trace("End of PreventPrinterDelete - {0}", DateTime.UtcNow);
                }
                catch (InvalidPluginExecutionException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    tracer.Trace("Plugin Exception: {0}", ex.ToString());
                    throw new InvalidPluginExecutionException(Constants.UnexpectedErrorMassage);
                }
            }
        }
    }
}