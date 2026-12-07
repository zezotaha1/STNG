using Volo.Abp.PermissionManagement;
using Volo.Abp.SettingManagement;
using Volo.Abp.Account;
using Volo.Abp.Identity;
using Volo.Abp.Mapperly;
using Volo.Abp.FeatureManagement;
using Volo.Abp.Modularity;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.FluentValidation;

namespace STNG;

[DependsOn(
    typeof(STNGDomainModule),
    typeof(AbpFluentValidationModule),
    typeof(STNGApplicationContractsModule),
    typeof(AbpPermissionManagementApplicationModule),
    typeof(AbpFeatureManagementApplicationModule),
    typeof(AbpIdentityApplicationModule),
    typeof(AbpAccountApplicationModule),
    typeof(AbpSettingManagementApplicationModule)
    )]
public class STNGApplicationModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        context.Services.AddTransient<STNG.Wallet.IFamilyDaySchedule, STNG.Missions.FamilyRewardExpiry>();
        Configure<STNG.Lessons.PdfExtractionOptions>(context.Services.GetConfiguration().GetSection("Library:PdfExtraction"));
        Configure<STNG.Wallet.ReconciliationExperiment>(context.Services.GetConfiguration().GetSection("Usage:ReconciliationExperiment"));
        Configure<STNG.Missions.RewardExpiryOptions>(context.Services.GetConfiguration().GetSection("Rewards:Expiry"));
    }
}
