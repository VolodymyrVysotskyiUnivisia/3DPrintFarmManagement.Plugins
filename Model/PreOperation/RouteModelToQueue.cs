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
    public class RouteModelToQueue: IPlugin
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
                    // Order - 1
                    // Message - Create, Update
                    // Stage - Pre-Operation (20)
                    // Trigger fields (Update) - statuscode, u1_printer
                    // Image - PreImage (Alias: PreImage, Fields: u1_printer)
                    // Description:
                    // Intercepts models being sent to print. If the target printer is currently Busy, automatically overrides the Target status to "In Queue".
                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);

                    var model = Extentions.GetMergedEntity(entity, context, PreImageName).ToEntity<U1_Model>();

                    //if (model.StatusCode != U1_Model_StatusCode.Printing) return;

                    var status = model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.StatusCode);
                    if (status.Value != (int)U1_Model_StatusCode.Printing) return;

                    var printerRef = model.GetAttributeValue<EntityReference>(U1_Model.Fields.U1_Printer);

                    if (printerRef == null)
                    {
                        tracer.Trace("The model is not bound to any printer. Nothing to update.");
                        return;
                    }

                    U1_Printer printer = GetPrinterById(service, printerRef.Id);

                    if (printer == null) 
                    {
                        tracer.Trace("Not found printer");
                        return;
                    }
                    if(printer.StatusCode == U1_Printer_StatusCode.Busy)
                    {
                        tracer.Trace("Printer is Busy");
                        model.StatusCode = U1_Model_StatusCode.InQueue;
                        model.U1_QueuedOn = DateTime.Now;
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

        private U1_Printer GetPrinterById(IOrganizationService service, Guid printerId)
        {
            var printer = service.Retrieve( // запхати в окреми метод, var замість типу, використовувати get atribute 
                        U1_Printer.EntityLogicalName,
                        printerId,
                        new ColumnSet(U1_Printer.Fields.StatusCode)
                        ).ToEntity<U1_Printer>();
            return printer;
        }
    }
}
