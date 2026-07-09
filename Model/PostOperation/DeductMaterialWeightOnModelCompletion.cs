using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement.Shared.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Remoting.Messaging;
using System.Text;
using System.Threading.Tasks;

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
                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);

                    var model = Extentions.GetMergedEntity(entity, context, PreImageName);
                    var modelStatus = model.GetAttributeValue<OptionSetValue>(U1_Model.Fields.U1_ModelStatus);
                    var isMultiColor = model.GetAttributeValue<bool>(U1_Model.Fields.U1_IsMultiColor);

                    if (modelStatus.Value != (int)U1_ModelStatus.Completed)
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
                    if (modelWeight <= 0 || modelWeight == null)
                    {
                        tracer.Trace("Model weight is less than or equal to zero or null. Exiting plugin.");
                        return;
                    }

                    var material = Extentions.GetMaterial(service, model.Id);
                    var materialWeight = material.GetAttributeValue<int?>(U1_MaterialsPool.Fields.U1_InitialWeightG);
                    if(materialWeight <= 0 || materialWeight == null)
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
