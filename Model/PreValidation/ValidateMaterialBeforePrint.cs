using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using PrintFarmManagement.Shared.Helpers;
using PrintFarmManagement.Shared.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PrintFarmManagement
{
    public class ValidateMaterialBeforePrint : IPlugin
    {
        private const string PreImageEntity = "ValidateMaterialBeforePrintPreImage";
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
                    // Order - 10
                    // Message - Create Update
                    // Stage - Pre-Validation (10)
                    // Trigger fields - u1_modelstatus
                    // Image - PreImage (Alias: ValidateMaterialBeforePrintPreImage, Fields: u1_modelstatus, u1_modelweightg)
                    // Description:
                    // Validates if the selected material spool contains enough filament weight before the model transitions to the 'Printing' state.
                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);

                    var model = Extentions.GetMergedEntity(entity, context, PreImageEntity);
                    var modelWeight = model.GetAttributeValue<int?>(U1_Model.Fields.U1_ModelWeightG);
                    var modelStatus = model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.U1_ModelStatus);

                    if (modelStatus == null || modelStatus.Value != (int)U1_ModelStatus.Printing)
                    {
                        return;
                    }

                    if (modelWeight == null || modelWeight <= 0)
                    {
                        tracer.Trace("Material weight is not available or less than or equal to zero.");
                        return;
                    }

                    var material = Services.GetMaterial(service, model.Id);

                    if (material == null)
                    {
                        throw new InvalidPluginExecutionException("Error: There is no material attached to the model. Assign a coil before printing!");
                    }

                    var materialWeight = material.GetAttributeValue<int?>(U1_MaterialsPool.Fields.U1_InitialWeightG);

                    if (materialWeight == null || materialWeight <= 0)
                    {
                        throw new InvalidPluginExecutionException("Error: There is no material attached to the model. Assign a coil before printing!");
                    }

                    if (modelWeight > materialWeight)
                    {
                        throw new InvalidPluginExecutionException("Material weight is less than the model weight. Please add more material to the pool.");
                    }

                    tracer.Trace("End of PluginName - {0}", DateTime.UtcNow);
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
