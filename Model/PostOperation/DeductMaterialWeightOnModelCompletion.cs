using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using PrintFarmManagement.Shared.Helpers;
using PrintFarmManagement.Shared.Services;
using System;

namespace PrintFarmManagement
{
    public class DeductMaterialWeightOnModelCompletion : IPlugin
    {
        private const string PreImageName = "DeductMaterialWeightOnModelCompletionPreImage";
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
                    // Trigger fields - u1_modelstatus
                    // Image - PreImage (Alias: DeductMaterialWeightOnModelCompletionPreImage, Fields: u1_modelstatus, u1_ismulticolor, u1_modelweightg)
                    // Description:
                    // Automatically deducts the used material weight from the associated spool's balance when a single-color model print is successfully completed.

                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);

                    var model = Extentions.GetMergedEntity(entity, context, PreImageName);
                    var modelStatus = model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.U1_ModelStatus);
                    var isMultiColor = model.GetAttributeValue<bool>(U1_Model.Fields.U1_IsMultiColor);

                    if (modelStatus == null || modelStatus.Value != (int)U1_ModelStatus.Completed)
                    {
                        tracer.Trace("Model status is not completed. Exiting plugin.");
                        return;
                    }

                    if (isMultiColor)
                    {
                        tracer.Trace("Model is multi-color. Exiting plugin.");
                        return;
                    }

                    var modelWeight = model.GetAttributeValue<int?>(U1_Model.Fields.U1_ModelWeightG);

                    if (modelWeight == null || modelWeight <= 0)
                    {
                        tracer.Trace("Model weight is less than or equal to zero or null. Exiting plugin.");
                        return;
                    }

                    var material = Services.GetMaterial(service, model.Id);

                    if (material == null)
                    {
                        tracer.Trace("Associated material record not found. Exiting plugin.");
                        return;
                    }

                    var materialWeight = material.GetAttributeValue<int?>(U1_MaterialsPool.Fields.U1_InitialWeightG);

                    if (materialWeight == null || materialWeight <= 0)
                    {
                        tracer.Trace("Material weight is less than or equal to zero or null. Exiting plugin.");
                        return;
                    }

                    material[U1_MaterialsPool.Fields.U1_InitialWeightG] = materialWeight - modelWeight;
                    service.Update(material);

                    tracer.Trace("End of PluginName - {0}", DateTime.UtcNow);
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
