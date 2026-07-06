/*using Microsoft.Xrm.Sdk;
using Microsoft.Xrm.Sdk.Extensions;
using Microsoft.Xrm.Sdk.Query;
using PrintFarmManagement;
using PrintFarmManagement.Shared.Helpers;
using SolarLandscape.Shared.Helpers;
using SolarLandscape.Shared.Proxy;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SolarLandscape.Plugins
{
    public class SetEmailDomainForRelatedAccount : IPlugin
    {
        private const string PreImageName = "SetEmailDomainForRelatedAccountPreImage";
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
                    // Order - 1
                    // Message -  Create, Update
                    // Field - emailaddress1, parentcustomerid
                    // Description - Populate email domain to related account
                    var contact = Extentions.GetMergedEntity(entity, context, PreImageName);

                    var emailAddress = contact.GetAttributeValue<string>(Contact.Fields.EmailAddress1);
                    var accountRef = contact.GetAttributeValue<EntityReference>(Contact.Fields.ParentCustomerId);

                    if (accountRef == null || string.IsNullOrEmpty(emailAddress))
                    {
                        return;
                    }

                    var emailParts = emailAddress.Split('@');
                    if (emailParts.Length != 2 || string.IsNullOrWhiteSpace(emailParts[1]))
                    {
                        return;
                    }

                    var currentDomain = emailParts[1].ToLowerInvariant();
                    var domains = GetAccountDomains(service, accountRef.Id);

                    if (MergeDomains(domains, currentDomain))
                    {
                        var account = new Entity(accountRef.LogicalName, accountRef.Id);
                        account[Account.Fields.SL_Account_Domains] = string.Join(";", domains) + ";";
                        service.Update(account);
                    }
                }
                catch (Exception ex)
                {
                    tracer.Trace($"SetEmailDomainForRelatedAccount failed: {ex}");
                    throw new InvalidPluginExecutionException(Constants.UnexpectedErrorMassage, ex);
                }
            }
        }

        private List<string> GetAccountDomains(IOrganizationService service, Guid accountId)
        {
            var account = service.Retrieve(Account.EntityLogicalName, accountId, new ColumnSet(Account.Fields.SL_Account_Domains));
            var domains = account.GetAttributeValue<string>(Account.Fields.SL_Account_Domains);

            return domains?.Split(';')
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .Select(d => d.Trim().ToLowerInvariant())
                .ToList() ?? new List<string>();
        }
        private bool MergeDomains(List<string> emails, string email)
        {
            if (emails.Contains(email))
            {
                return false;
            }
            emails.Add(email);
            return true;
        }
    }
}*/