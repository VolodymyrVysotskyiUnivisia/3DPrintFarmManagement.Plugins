using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using PrintFarmManagement.Shared.Helpers;
using PrintFarmManagement.Shared.Models;
using System;
using System.Linq;
using System.Text.Json;

namespace PrintFarmManagement
{
    public class CreateWebOrderPlugin : IPlugin
    {
        public void Execute(IServiceProvider serviceProvider)
        {
            var tracer = serviceProvider.Get<ITracingService>();
            var context = serviceProvider.Get<IPluginExecutionContext>();
            var serviceFactory = serviceProvider.Get<IOrganizationServiceFactory>();
            var service = serviceFactory.CreateOrganizationService(null);

            if (context.MessageName == Constants.CreateWebOrderMessage)
            {
                try
                {
                    tracer.Trace("Start of CreateWebOrderPlugin - {0}", DateTime.UtcNow);

                    var rawJson = (string)context.InputParameters[Constants.CreateWebOrderPayload];
                    var requestData = JsonSerializer.Deserialize<CreateWebOrderPayload>(rawJson);

                    if (requestData == null)
                    {
                        throw new InvalidPluginExecutionException("Invalid payload. JSON is empty.");
                    }

                    if (requestData.Models == null)
                    {
                        throw new InvalidPluginExecutionException("Cart is empty. 'models' array is required.");
                    }

                    var calculatedTotalPrice = requestData.Models.Sum(m => m.Quantity * m.PricePerUnit);
                    var newOrder = new Entity(U1_Order.EntityLogicalName);
                    newOrder[U1_Order.Fields.U1_CustomerName] = $"{requestData.Customer?.FirstName} {requestData.Customer?.LastName}".Trim();
                    newOrder[U1_Order.Fields.U1_CustomerPhone] = requestData.Customer?.Phone;

                    if (requestData.OrderDetails != null)
                    {
                        newOrder[U1_Order.Fields.U1_IsRushOrder] = requestData.OrderDetails.IsRushOrder;
                        newOrder[U1_Order.Fields.U1_Comments] = requestData.OrderDetails.Comments;

                        if (DateTime.TryParse(requestData.OrderDetails.Deadline, out DateTime deadline))
                        {
                            newOrder[U1_Order.Fields.U1_Deadline] = deadline;
                        }
                    }

                    newOrder[U1_Order.Fields.U1_TotalPrice] = new Money(calculatedTotalPrice);
                    var createdOrderId = service.Create(newOrder);

                    foreach (var model in requestData.Models)
                    {
                            var newModel = new Entity(U1_Model.EntityLogicalName);
                            newModel[U1_Model.Fields.U1_Name] = model.Name;
                            newModel[U1_Model.Fields.U1_ModelWeightG] = model.WeightGrams;
                            newModel[U1_Model.Fields.U1_OrderId] = new EntityReference(U1_Order.EntityLogicalName, createdOrderId);

                            service.Create(newModel);
                    }

                    context.OutputParameters[Constants.CreateWebOrderResponse] = createResponse(createdOrderId);

                    tracer.Trace("End of CreateWebOrderPlugin - {0}", DateTime.UtcNow);
                }
                catch (Exception ex)
                {
                    tracer.Trace("Plugin Exception: {0}", ex.ToString());
                    throw new InvalidPluginExecutionException($"Real error: {ex.Message} \nTrace: {ex.StackTrace}");
                }
            }
        }

        private string createResponse(Guid createdOrderId)
        {
            var responseObj = new
            {
                status = "Success",
                orderId = createdOrderId.ToString()
            };

            return JsonSerializer.Serialize(responseObj);
        }
    }
}