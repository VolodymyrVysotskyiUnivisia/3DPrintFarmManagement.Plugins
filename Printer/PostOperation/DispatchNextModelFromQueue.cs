using Base;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement.Shared.Helpers;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PrintFarmManagement
{
    public class DispatchNextModelFromQueue : IPlugin
    {
        private const string PreImageName = "DispatchNextModelFromQueuePreImage";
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
                    // Order - 1
                    // Message - Update
                    // Stage - Post-Operation (40)
                    // Trigger fields - statuscode
                    // Image - PreImage (Alias: DispatchNextModelFromQueuePreImage, Fields: statuscode)

                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);
                    var printer = Extentions.GetMergedEntity(entity, context, PreImageName).ToEntity<U1_Printer>();

                    if (printer.StatusCode != U1_Printer_StatusCode.Free)
                    {
                        return;
                    }

                    var nextModel = GetNextModelFromQueue(service, printer.Id);
                    if (nextModel == null)
                    {
                        return;
                    }
                    var finalModel = new U1_Model
                    {
                        Id = nextModel.Id,
                        StatusCode = U1_Model_StatusCode.Printing
                    };

                    service.Update(finalModel);
                    tracer.Trace("End of PluginName - {0}", DateTime.UtcNow);
                }
                catch (Exception ex)
                {
                    tracer.Trace("Plugin Exception: {0}", ex.ToString());
                    throw new InvalidPluginExecutionException(Constants.UnexpectedErrorMassage);
                }
            }
        }

        private Entity GetNextModelFromQueue(IOrganizationService service, Guid printerId)
        {
            QueryExpression query = new QueryExpression(U1_Model.EntityLogicalName)
            {
                ColumnSet = new ColumnSet(U1_Model.Fields.Id),
                TopCount = 1
            };

            query.Criteria.AddCondition(U1_Model.Fields.U1_Printer, ConditionOperator.Equal, printerId);
            query.Criteria.AddCondition(U1_Model.Fields.StatusCode, ConditionOperator.Equal, (int)U1_Model_StatusCode.InQueue);
            query.AddOrder(U1_Model.Fields.U1_QueuedOn, OrderType.Ascending);

            EntityCollection result = service.RetrieveMultiple(query);

            if (result.Entities.Count == 0)
            {
                return null;
            }
            return result.Entities.First();

        }
    }
}
