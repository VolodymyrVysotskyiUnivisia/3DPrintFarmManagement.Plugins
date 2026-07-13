using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement.Shared.Helpers;
using System;

namespace PrintFarmManagement
{
    public class SetMultiColorOnMaterialAdd: IPlugin
{
        private const string PreImageEntity = "SetMultiColorOnMaterialAddPreImage";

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
                    // Message - Create
                    // Stage - Post-Operation (40)
                    // Trigger fields - None (Create event executes for the entire record)
                    // Image - PreImage (Alias: SetMultiColorOnMaterialAddPreImage, Fields: u1_model)
                    // Description:
                    // Monitors the creation of model-material relations. If a model aggregates 2 or more materials,
                    // it automatically sets the 'u1_ismulticolor' flag on the parent model record to true.
                    tracer.Trace("Start of PluginName - {0}", DateTime.UtcNow);

                    var modelMaterial = Extentions.GetMergedEntity(entity, context, PreImageEntity);
                    var modelRef = modelMaterial.GetAttributeValue<EntityReference>(U1_ModelMaterial.Fields.U1_Model);
                    
                    if (modelRef == null)
                    {
                        tracer.Trace("Model reference is not present on ModelMaterial: {0}", modelMaterial.Id);
                        return;
                    }

                    var model = service.Retrieve(modelRef.LogicalName, modelRef.Id, new ColumnSet(false));

                    if (model == null)
                    {
                        tracer.Trace("Referenced model not found: {0}", modelRef.Id);
                        return;
                    }

                    if (GetCountRelatedMaterials(service, modelRef) > 1)
                    {
                        model[U1_Model.Fields.U1_IsMultiColor] = true;
                        service.Update(model);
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

        private int GetCountRelatedMaterials(IOrganizationService service, EntityReference modelRef)
        {
            QueryExpression query = new QueryExpression(U1_ModelMaterial.EntityLogicalName)
            {
                Criteria = new FilterExpression
                {
                    Conditions =
                    {
                        new ConditionExpression(U1_ModelMaterial.Fields.U1_Model, ConditionOperator.Equal, modelRef.Id)
                    }
                }
            };

            return service.RetrieveMultiple(query).Entities.Count;
        }
    }
}
