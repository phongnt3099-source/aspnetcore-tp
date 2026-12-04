using Abp.AutoMapper;
using Abp.Dependency;
using Abp.Modules;
using Abp.Reflection.Extensions;
using Abp.Threading.BackgroundWorkers;
using Microsoft.Extensions.Configuration;
using ThienPhucDental.Authorization;
using ThienPhucDental.Bkav;
using ThienPhucDental.Configuration;
using ThienPhucDental.Invoices.Jobs;
using Dapper;
using ThienPhucDental.Common.Storage;
using ThienPhucDental.Common;

namespace ThienPhucDental
{
    /// <summary>
    /// Application layer module of the application.
    /// </summary>
    [DependsOn(
        typeof(ThienPhucDentalApplicationSharedModule),
        typeof(ThienPhucDentalCoreModule)
        )]
    public class ThienPhucDentalApplicationModule : AbpModule
    {
        public override void PreInitialize()
        {
            //Adding authorization providers
            Configuration.Authorization.Providers.Add<AppAuthorizationProvider>();

            //Adding custom AutoMapper configuration
            Configuration.Modules.AbpAutoMapper().Configurators.Add(CustomDtoMapper.CreateMappings);

            Dapper.DefaultTypeMap.MatchNamesWithUnderscores = true;
        }

        public override void Initialize()
        {
            IocManager.RegisterAssemblyByConvention(typeof(ThienPhucDentalApplicationModule).GetAssembly());
            IocManager.Register<IMinioStorageService, MinioStorageService>(DependencyLifeStyle.Transient);
        }

        public override void PostInitialize()
        {
            var workManager = IocManager.Resolve<IBackgroundWorkerManager>();
            workManager.Add(IocManager.Resolve<BatchJobWatchdogWorker>());
        }
    }
}