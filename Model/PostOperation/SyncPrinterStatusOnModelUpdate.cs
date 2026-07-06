using Base;
using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using PrintFarmManagement;
using PrintFarmManagement.Shared.Helpers;
using System;

namespace PrintFarmManagement
{
    public class SyncPrinterStatusOnModelUpdate : IPlugin
    {
        private const string SyncPrinterStatusOnModelUpdatePreImage = "SyncPrinterStatusOnModelUpdatePreImage";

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
                    // Image - PreImage (Alias: SyncPrinterStatusOnModelUpdatePreImage, Fields: u1_printer)
                    // Description:
                    // Synchronizes the parent Printer's status (Busy/Free) based on the Model's current print status (Printing/Completed).
                    tracer.Trace("Start of SyncPrinterStatusOnModelUpdate - {0}", DateTime.UtcNow);
                        
                    var model = Extentions.GetMergedEntity(entity, context, SyncPrinterStatusOnModelUpdatePreImage).ToEntity<U1_Model>();
                    var statusCode = model.GetAttributeValue<int>(U1_Model.Fields.StatusCode);

                    if (!statusCode.Equals(U1_Model_StatusCode.Printing) &&
                        !statusCode.Equals(U1_Model_StatusCode.Completed))
                    {
                        return;
                    }

                    var printerRef = model.GetAttributeValue<EntityReference>(U1_Model.Fields.U1_Printer);

                    if (printerRef == null)
                    {
                        tracer.Trace("The model is not bound to any printer. Nothing to update.");
                        return;
                    }

                    tracer.Trace("Printer ID: {0}", printerRef.Id);

                    var printerToUpdate = new Entity(printerRef.LogicalName, printerRef.Id);

                    if (statusCode.Equals(U1_Model_StatusCode.Printing))
                    {
                        printerToUpdate[U1_Printer.Fields.StatusCode] = U1_Printer_StatusCode.Busy;
                    }
                    else if (statusCode.Equals(U1_Model_StatusCode.Completed))
                    {
                        printerToUpdate[U1_Printer.Fields.StatusCode] = U1_Printer_StatusCode.Free;
                    }

                    service.Update(printerToUpdate);

                    tracer.Trace("End of SyncPrinterStatusOnModelUpdate - {0}", DateTime.UtcNow);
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