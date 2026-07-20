using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using System;
using PrintFarmManagement.Shared.Helpers;
using System.Runtime.InteropServices;

namespace PrintFarmManagement
{
    public class CreateTemplateOnPrinterCreate : IPlugin
    {
        private const string PreImageName = "CreateTemplateOnPrinterCreatePreImage";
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
                    // Order - 10
                    // Message - Create
                    // Stage - Post-Operation (40)
                    // Trigger fields - None (Create event has no trigger fields)
                    // Image - None
                    // Description:
                    // Automatically generates default templates/maintenance records when a new printer is registered in the system.
                    tracer.Trace("Start of CreateTemplateOnPrinterCreate - {0}", DateTime.UtcNow);

                    var printer = Extentions.GetMergedEntity(entity, context, PreImageName);
                    var printerName = printer.GetAttributeValue<string>(U1_Printer.Fields.U1_Name);
                    var printerSize = printer.GetAttributeValue<OptionSetValue>(U1_Printer.Fields.U1_BedSize);
                    var printeIsMultiColor = printer.GetAttributeValue<bool>(U1_Printer.Fields.U1_SupportsMultiColor);

                    if (printerName == null || printerSize == null)
                    {
                        throw new InvalidPluginExecutionException("Printer name, size, or multi-color support information is missing.");
                    }

                    var template = new Entity(U1_Template.EntityLogicalName);

                    template[U1_Printer.Fields.U1_Name] = printerName;
                    template[U1_Template.Fields.U1_Size] = printerSize;
                    template[U1_Template.Fields.U1_IsMultiColor] = printeIsMultiColor;
                    template[U1_Template.Fields.U1_Printer] = new EntityReference(entity.LogicalName, entity.Id);

                    service.Create(template);
                    tracer.Trace("End of CreateTemplateOnPrinterCreate - {0}", DateTime.UtcNow);
                }
                catch (Exception ex)
                {
                    tracer.Trace("Plugin Exception: {0}", ex.ToString());
                    throw new InvalidPluginExecutionException("Detail errorS: " + ex.Message);
                }
            }
        }
    }
}