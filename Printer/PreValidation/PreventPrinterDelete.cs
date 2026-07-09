using Base;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement.Shared.Helpers;
using System;
using System.IdentityModel.Metadata;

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
                try
                {
                    // Order - 1
                    // Message - Delete
                    // Stage - Pre-Validation (10)
                    // Trigger fields - None (Delete operation executes on the entire record destruction)
                    // Image - PreEntityImage (Alias: PreventPrinterDeletePreImage, Fields: u1_printerstatus)
                    // Description:
                    // Data integrity gatekeeper. Intercepts the deletion transaction and validates hardware status/queue length 
                    // before allowing the database to remove the hardware record.
                    tracer.Trace("Start of PreventPrinterDelete - {0}", DateTime.UtcNow);

                    var printer = context.PreEntityImages[PreImagePrinter];
                    var printerStatus = printer.GetAttributeValue<OptionSetValue>(U1_Printer.Fields.U1_PrinterStatus);
                    tracer.Trace("Printer Status: {0}", printerStatus?.Value);

                    if (printerStatus.Value == (int)CRA2A_PrinterStatus.Busy || GetModelCountInQueue(service, printer.Id) > 0)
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

        public int GetModelCountInQueue(IOrganizationService service, Guid printerId)
        {
            QueryExpression query = new QueryExpression(U1_Model.EntityLogicalName)
            {
                Criteria = new FilterExpression(LogicalOperator.And)
                {
                    Conditions ={
                        new ConditionExpression(U1_Model.Fields.U1_Printer, ConditionOperator.Equal, printerId),
                        new ConditionExpression(U1_Model.Fields.U1_ModelStatus, ConditionOperator.Equal, (int)U1_ModelStatus.InQueue)
                    }
                },
            };
            EntityCollection result = service.RetrieveMultiple(query);
            return result.Entities.Count;
        }
    }
}