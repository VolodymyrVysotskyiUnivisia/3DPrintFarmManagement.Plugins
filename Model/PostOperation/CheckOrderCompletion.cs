using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement.Shared.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PrintFarmManagement
{
    public class CheckOrderCompletion : IPlugin
    {
        private const string PreImageName = "CheckOrderCompletionPreImage";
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
                    // Order - 70
                    // Message - Update, Create
                    // Stage - Post-Operation (40)
                    // Trigger fields - u1_modelstatus
                    // Image - PreImage (Alias: CheckOrderCompletionPreImage, Fields: u1_modelstatus, u1_orderid)
                    // Description:
                    // Automatically checks if all child models associated with a parent order are completed. 
                    // If all models are completed, it updates the parent Order status to Completed.

                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);
                    var model = Extentions.GetMergedEntity(entity, context, PreImageName);
                    var modelStatus = model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.U1_ModelStatus);
                    var orderRef = model.GetAttributeValue<EntityReference>(U1_Model.Fields.U1_OrderId);

                    if (modelStatus == null || modelStatus.Value != (int)U1_ModelStatus.Completed)
                    {
                        tracer.Trace("Model is not completed. Exiting plugin.");
                        return;
                    }

                    if (orderRef == null)
                    {
                        tracer.Trace("Order ID is null. Exiting plugin.");
                        return;
                    }

                    var order = service.Retrieve(orderRef.LogicalName, orderRef.Id, new ColumnSet(false));

                    var orderModels = GetOrderModels(service, orderRef);

                    var countModels = orderModels.Count;
                    var coundCompletedModels = orderModels.Count(
                        m => m.GetAttributeValue<OptionSetValue>(U1_Model.Fields.U1_ModelStatus)?.Value == (int)U1_ModelStatus.Completed);

                    if (countModels == coundCompletedModels)
                    {
                        order[U1_Order.Fields.U1_OrderStatus] = new OptionSetValue((int)U1_OrderStatus.Completed);
                        service.Update(order);
                        tracer.Trace("Order marked as completed.");

                    }
                    else
                    {
                        tracer.Trace("Not all models are completed. Order remains unchanged.");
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

        private List<Entity> GetOrderModels(IOrganizationService service, EntityReference orderRef)
        {
            var query = new QueryExpression(U1_Model.EntityLogicalName)
            {
                ColumnSet = new ColumnSet(U1_Model.Fields.U1_ModelStatus),
                Criteria =
                    {
                        Conditions =
                        {
                            new ConditionExpression(U1_Model.Fields.U1_OrderId, ConditionOperator.Equal, orderRef.Id)
                        }
                    }
            };
            return service.RetrieveMultiple(query).Entities.ToList();
        }
    }
}
