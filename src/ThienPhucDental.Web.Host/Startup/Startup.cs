using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Abp.AspNetCore;
using Abp.AspNetCore.Configuration;
using Abp.AspNetCore.Mvc.Antiforgery;
using Abp.AspNetCore.Mvc.Extensions;
using Abp.AspNetCore.SignalR.Hubs;
using Abp.AspNetZeroCore.Web.Authentication.JwtBearer;
using Abp.Castle.Logging.Log4Net;
using Abp.Extensions;
using Abp.Hangfire;
using Abp.PlugIns;
using Castle.Facilities.Logging;
using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ThienPhucDental.Authorization;
using ThienPhucDental.Configuration;
using ThienPhucDental.EntityFrameworkCore;
using ThienPhucDental.Identity;
using ThienPhucDental.Web.Chat.SignalR;
using ThienPhucDental.Web.Common;
using ThienPhucDental.Web.Swagger;
using Stripe;
using ILoggerFactory = Microsoft.Extensions.Logging.ILoggerFactory;
using GraphQL.Server.Ui.Playground;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi.Models;
using ThienPhucDental.Configure;
using ThienPhucDental.Schemas;
using ThienPhucDental.Web.HealthCheck;
using Owl.reCAPTCHA;
using HealthChecksUISettings = HealthChecks.UI.Configuration.Settings;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using ThienPhucDental.Web.MultiTenancy;
using Abp.HtmlSanitizer;
using Microsoft.AspNetCore.Authentication.Cookies;
using ThienPhucDental.Web.OpenIddict;
using ThienPhucDental.ProcedureHelpers;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ThienPhucDental.Helper;
using ThienPhucDental.Heplers;
using Microsoft.AspNetCore.Http;
using ThienPhucDental.Web.Startup.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using static ThienPhucDental.ProcedureHelpers.StoreProcedureProvider;
using Tweetinvi.Core.Models.Properties;
using ThienPhucDental.Bkav;
using Aspose.Words;
using Microsoft.Extensions.Logging;

namespace ThienPhucDental.Web.Startup
{
    public class Startup
    {
        private const string DefaultCorsPolicyName = "localhost";

        private readonly IConfigurationRoot _appConfiguration;
        private readonly IWebHostEnvironment _hostingEnvironment;

        public Startup(IWebHostEnvironment env)
        {
            _hostingEnvironment = env;
            _appConfiguration = env.GetAppConfiguration();
        }

        public IServiceProvider ConfigureServices(IServiceCollection services)
        {
            //ĐĂNG KÝ DAPPER TYPE HANDLER — chạy 1 lần khi app khởi động
            Dapper.SqlMapper.AddTypeHandler(new NullableDateTimeHandler());

            // Đăng ký BkavOptions từ appsettings
            services.AddSingleton(new BkavOptions
            {
                Endpoint = _appConfiguration["Bkav:Endpoint"],
                PartnerGuid = _appConfiguration["Bkav:PartnerGuid"],
                PartnerToken = _appConfiguration["Bkav:PartnerToken"],
                TimeoutSeconds = int.Parse(_appConfiguration["Bkav:TimeoutSeconds"] ?? "60")
            });

            //MVC
            var mvcBuilder = services.AddControllersWithViews(options =>
            {
                options.Filters.Add(new AbpAutoValidateAntiforgeryTokenAttribute());
                options.AddAbpHtmlSanitizer();
            });
#if DEBUG
            mvcBuilder.AddRazorRuntimeCompilation();
#endif

            // Thêm dịch vụ Memory Cache cho hệ thống caching
            services.AddMemoryCache();

            services.AddSignalR();

            //Configure CORS for angular2 UI
            services.AddCors(options =>
            {
                options.AddPolicy(DefaultCorsPolicyName, builder =>
                {
                    //App:CorsOrigins in appsettings.json can contain more than one address with splitted by comma.
                    builder
                        .WithOrigins(
                            // App:CorsOrigins in appsettings.json can contain more than one address separated by comma.
                            _appConfiguration["App:CorsOrigins"]
                                .Split(",", StringSplitOptions.RemoveEmptyEntries)
                                .Select(o => o.RemovePostFix("/"))
                                .ToArray()
                        )
                        .SetIsOriginAllowedToAllowWildcardSubdomains()
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                        .AllowCredentials();
                });
            });

            if (bool.Parse(_appConfiguration["KestrelServer:IsEnabled"]))
            {
                ConfigureKestrel(services);
            }

            IdentityRegistrar.Register(services);
            AuthConfigurer.Configure(services, _appConfiguration);

            services.AddHttpContextAccessor();
            services.AddScoped<IStoreProcedureProvider, StoreProcedureProvider>();

            if (bool.Parse(_appConfiguration["OpenIddict:IsEnabled"]))
            {
                OpenIddictRegistrar.Register(services, _appConfiguration);

                services.Configure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme,
                    options => { options.LoginPath = "/Ui/Login"; });
            }
            else
            {
                services.Configure<SecurityStampValidatorOptions>(opts =>
                {
                    opts.OnRefreshingPrincipal = SecurityStampValidatorCallback.UpdatePrincipal;
                });
            }

            if (WebConsts.SwaggerUiEnabled)
            {
                //Swagger - Enable this line and the related lines in Configure method to enable swagger UI
                ConfigureSwagger(services);
            }

            //Recaptcha
            services.AddreCAPTCHAV3(x =>
            {
                x.SiteKey = _appConfiguration["Recaptcha:SiteKey"];
                x.SiteSecret = _appConfiguration["Recaptcha:SecretKey"];
            });

            if (WebConsts.HangfireDashboardEnabled)
            {
                //Hangfire(Enable to use Hangfire instead of default job manager)
                services.AddHangfire(config =>
                {
                    config.UseSqlServerStorage(_appConfiguration.GetConnectionString("Default"));
                });

                services.AddHangfireServer(options =>
                {
                    // 1. Khai báo danh sách Queue (Thứ tự ưu tiên từ trái sang phải)
                    options.Queues = new[] { "reminder", "pdf", "batch", "default" };

                    // 2. Giảm WorkerCount xuống mức an toàn (8-10 là đủ cho quy mô của bạn)
                    options.WorkerCount = 8;
                });
            }

            if (WebConsts.GraphQL.Enabled)
            {
                services.AddAndConfigureGraphQL();
            }

            if (bool.Parse(_appConfiguration["HealthChecks:HealthChecksEnabled"]))
            {
                ConfigureHealthChecks(services);
            }

            services.AddAntiforgery(options =>
            {
                // Đổi tên Header để Swagger và ABP nhận diện đồng bộ
                options.HeaderName = "X-XSRF-TOKEN";

                // Cấu hình cookie xử lý nghiêm ngặt theo đúng Base Path trên IIS
                options.Cookie.Path = "/api"; // Thay "/api" bằng tên chính xác của Sub-Application trên IIS của bạn
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            });

            services.TryAddSingleton<IClientConnection, ClientConnection>();
            services.AddScoped<IDetailLoggerHelper, DetailLoggerHelper>();

            // ================= RATE LIMITING CHO BIOMETRICS (NET 8) =================
            services.AddRateLimiter(options =>
            {
                // Trả về mã lỗi HTTP 429 khi vượt ngưỡng
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                // Policy cho luồng điểm danh & đăng ký khuôn mặt
                options.AddFixedWindowLimiter("BiometricsPolicy", opt =>
                {
                    opt.PermitLimit = 1;                          // Cho phép tối đa 1 request
                    opt.Window = TimeSpan.FromSeconds(3);          // Trong khung thời gian 3 giây
                    opt.QueueLimit = 0;                           // Không xếp hàng chờ, từ chối ngay lập tức
                });
            });
            // ========================================================================

            //Configure Abp and Dependency Injection
            return services.AddAbp<ThienPhucDentalWebHostModule>(options =>
            {
                //Configure Log4Net logging
                options.IocManager.IocContainer.AddFacility<LoggingFacility>(
                    f => f.UseAbpLog4Net().WithConfig(_hostingEnvironment.IsDevelopment()
                        ? "log4net.config"
                        : "log4net.Production.config")
                );

                options.PlugInSources.AddFolder(Path.Combine(_hostingEnvironment.WebRootPath, "Plugins"),
                    SearchOption.AllDirectories);
            });
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env, ILoggerFactory loggerFactory)
        {
            // =========================================================
            // CẤU HÌNH ASPOSE LICENSE (Chạy 1 lần khi khởi động)
            // =========================================================
            try
            {
                // Trỏ đúng vào thư mục aspose-lic và file Aspose.lic
                var licensePath = Path.Combine(AppContext.BaseDirectory, "aspose-lic", "Aspose.lic");

                if (System.IO.File.Exists(licensePath))
                {
                    var license = new Aspose.Words.License();
                    license.SetLicense(licensePath);
                    loggerFactory.CreateLogger<Startup>().LogInformation("Nạp Aspose.Words license thành công.");
                }
                else
                {
                    loggerFactory.CreateLogger<Startup>().LogWarning($"Không tìm thấy file license tại {licensePath}");
                }
            }
            catch (Exception ex)
            {
                loggerFactory.CreateLogger<Startup>().LogError(ex, "Lỗi khi nạp license Aspose.Words.");
            }
            // =========================================================
            //Initializes ABP framework.
            app.UseAbp(options =>
            {
                options.UseAbpRequestLocalization = false; //used below: UseAbpRequestLocalization
            });

            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
                app.UseHsts();
            }
            else
            {
                app.UseStatusCodePagesWithRedirects("~/Error?statusCode={0}");
                app.UseExceptionHandler("/Error");
            }

            app.UseStaticFiles();

            if (ThienPhucDentalConsts.PreventNotExistingTenantSubdomains)
            {
                app.UseMiddleware<DomainTenantCheckMiddleware>();
            }

            app.UseRouting();

            app.UseCors(DefaultCorsPolicyName); //Enable CORS!

            app.UseAuthentication();
            app.UseRateLimiter();
            app.UseJwtTokenMiddleware();

            if (bool.Parse(_appConfiguration["OpenIddict:IsEnabled"]))
            {
                app.UseAbpOpenIddictValidation();
            }

            app.UseAuthorization();

            using (var scope = app.ApplicationServices.CreateScope())
            {
                if (scope.ServiceProvider.GetService<DatabaseCheckHelper>()
                    .Exist(_appConfiguration["ConnectionStrings:Default"]))
                {
                    app.UseAbpRequestLocalization();
                }
            }

            if (WebConsts.HangfireDashboardEnabled)
            {
                // Hangfire dashboard & server (Enable to use Hangfire instead of default job manager)
                app.UseHangfireDashboard(WebConsts.HangfireDashboardEndPoint, new DashboardOptions
                {
                    Authorization = new[] { new HangfireCustomAuthorizationFilter() },
                    IgnoreAntiforgeryToken = true // Vượt qua kiểm tra CSRF / Anti-Forgery của Hangfire
                });
            }

            if (bool.Parse(_appConfiguration["Payment:Stripe:IsActive"]))
            {
                StripeConfiguration.ApiKey = _appConfiguration["Payment:Stripe:SecretKey"];
            }

            if (WebConsts.GraphQL.Enabled)
            {
                app.UseGraphQL<MainSchema>(WebConsts.GraphQL.EndPoint);
                if (WebConsts.GraphQL.PlaygroundEnabled)
                {
                    // to explorer API navigate https://*DOMAIN*/ui/playground
                    app.UseGraphQLPlayground(
                        WebConsts.GraphQL.PlaygroundEndPoint,
                        new PlaygroundOptions()
                    );
                }
            }

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapHub<AbpCommonHub>("/signalr");
                endpoints.MapHub<AbpCommonHub>("/signalr-common");
                //endpoints.MapHub<ChatHub>("/signalr-chat");

                endpoints.MapControllerRoute("defaultWithArea", "{area}/{controller=Home}/{action=Index}/{id?}");
                endpoints.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

                app.ApplicationServices.GetRequiredService<IAbpAspNetCoreConfiguration>().EndpointConfiguration
                    .ConfigureAllEndpoints(endpoints);
            });

            if (bool.Parse(_appConfiguration["HealthChecks:HealthChecksEnabled"]))
            {
                app.UseHealthChecks("/health", new HealthCheckOptions()
                {
                    Predicate = _ => true,
                    ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
                });

                if (bool.Parse(_appConfiguration["HealthChecks:HealthChecksUI:HealthChecksUIEnabled"]))
                {
                    app.UseHealthChecksUI();
                }
            }

            if (WebConsts.SwaggerUiEnabled)
            {
                // Enable middleware to serve generated Swagger as a JSON endpoint
                app.UseSwagger();
                // Enable middleware to serve swagger-ui assets (HTML, JS, CSS etc.)

                app.UseSwaggerUI(options =>
                {
                    options.SwaggerEndpoint(_appConfiguration["App:SwaggerEndPoint"], "ThienPhucDental API V1");
                    options.IndexStream = () => Assembly.GetExecutingAssembly()
                        .GetManifestResourceStream("ThienPhucDental.Web.wwwroot.swagger.ui.index.html");
                    options.InjectBaseUrl(_appConfiguration["App:ServerRootAddress"]);
                }); //URL: /swagger
            }
        }

        private void ConfigureKestrel(IServiceCollection services)
        {
            services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(options =>
            {
                options.Listen(new System.Net.IPEndPoint(System.Net.IPAddress.Any, 443),
                    listenOptions =>
                    {
                        var certPassword = _appConfiguration.GetValue<string>("Kestrel:Certificates:Default:Password");
                        var certPath = _appConfiguration.GetValue<string>("Kestrel:Certificates:Default:Path");
                        var cert = new System.Security.Cryptography.X509Certificates.X509Certificate2(certPath,
                            certPassword);
                        listenOptions.UseHttps(new HttpsConnectionAdapterOptions()
                        {
                            ServerCertificate = cert
                        });
                    });
            });
        }

        private void ConfigureSwagger(IServiceCollection services)
        {
            services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new OpenApiInfo() {Title = "ThienPhucDental API", Version = "v1"});
                options.DocInclusionPredicate((docName, description) => true);
                options.ParameterFilter<SwaggerEnumParameterFilter>();
                options.SchemaFilter<SwaggerEnumSchemaFilter>();
                options.OperationFilter<SwaggerOperationIdFilter>();
                options.OperationFilter<SwaggerOperationFilter>();
                options.CustomDefaultSchemaIdSelector();

                //add summaries to swagger
                bool canShowSummaries = _appConfiguration.GetValue<bool>("Swagger:ShowSummaries");
                if (canShowSummaries)
                {
                    var hostXmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
                    var hostXmlPath = Path.Combine(AppContext.BaseDirectory, hostXmlFile);
                    options.IncludeXmlComments(hostXmlPath);

                    var applicationXml = $"ThienPhucDental.Application.xml";
                    var applicationXmlPath = Path.Combine(AppContext.BaseDirectory, applicationXml);
                    options.IncludeXmlComments(applicationXmlPath);

                    var webCoreXmlFile = $"ThienPhucDental.Web.Core.xml";
                    var webCoreXmlPath = Path.Combine(AppContext.BaseDirectory, webCoreXmlFile);
                    options.IncludeXmlComments(webCoreXmlPath);
                }
            });
        }

        private void ConfigureHealthChecks(IServiceCollection services)
        {
            services.AddAbpZeroHealthCheck();

            var healthCheckUISection = _appConfiguration.GetSection("HealthChecks")?.GetSection("HealthChecksUI");

            if (bool.Parse(healthCheckUISection["HealthChecksUIEnabled"]))
            {
                services.Configure<HealthChecksUISettings>(settings =>
                {
                    healthCheckUISection.Bind(settings, c => c.BindNonPublicProperties = true);
                });
                services.AddHealthChecksUI()
                    .AddInMemoryStorage();
            }
        }
    }
}