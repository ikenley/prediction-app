using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using PredictionApi.Middleware;
using PredictionApi.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.IdentityModel.Tokens;
using DotNetEnv;
using Amazon.Scheduler;

namespace PredictionApi
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            // Load the .env file
            Env.Load(); 

            // Fetch connection string
            string connectionString = Environment.GetEnvironmentVariable("CONNECTION_STRING");
            services.AddDbContext<DataContext>(options =>
                options.UseNpgsql(connectionString)
                    .UseSnakeCaseNamingConvention()
            );

            services.AddHttpContextAccessor();

            services.AddDefaultAWSOptions(Configuration.GetAWSOptions());

            services.AddScoped<IUserService, UserService>();
            services.AddScoped<ISharedPredictionService, SharedPredictionService>();
            services.AddScoped<IPredictionService, PredictionService>();

            // Fail fast: scheduling happens inside API requests, which API Gateway cuts off at 30 seconds
            services.AddSingleton<IAmazonScheduler>(_ => new AmazonSchedulerClient(new AmazonSchedulerConfig
            {
                Timeout = TimeSpan.FromSeconds(5),
                MaxErrorRetry = 1,
            }));
            services.AddSingleton(ReminderSchedulerOptions.FromEnvironment());
            services.AddScoped<IReminderScheduler, ReminderScheduler>();

            // Add authentication
            JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();

            string cognitoUserPoolId = Environment.GetEnvironmentVariable("COGNITO_USER_POOL_ID");
            string cognitoClientId = Environment.GetEnvironmentVariable("COGNITO_CLIENT_ID");

            Console.WriteLine($"cognitoUserPoolId={cognitoUserPoolId}");
            Console.WriteLine($"cognitoClientId={cognitoClientId}");
            string cognitoRegion = Environment.GetEnvironmentVariable("AWS_REGION") ?? "us-east-1";
            string cognitoIssuer = $"https://cognito-idp.{cognitoRegion}.amazonaws.com/{cognitoUserPoolId}";

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.Authority = cognitoIssuer;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = cognitoIssuer,
                    ValidateAudience = true,
                    ValidAudience = cognitoClientId,
                    ValidateLifetime = true,
                };
            });

            services.AddCors(options =>
            {
                options.AddDefaultPolicy(
                    policy =>
                    {
                        policy.SetIsOriginAllowed(IsOriginAllowed)
                            .AllowAnyHeader()
                            .AllowAnyMethod()
                            .AllowCredentials();
                    });
            });

            services.AddControllers();
            services.AddMemoryCache();
        }

        /// <summary>
        /// Check for wildcard subdomain
        /// https://stackoverflow.com/questions/60608915/net-core-configure-cors-to-allow-all-subdomains-and-all-localhost-ports-at-the
        /// </summary>
        /// <param name="origin"></param>
        /// <returns></returns>
        private static bool IsOriginAllowed(string origin)
        {
            var uri = new Uri(origin);

            // TODO conver to env variable, enable localhost in dev mode
            var isAllowed = uri.Host.Equals("ikenley.com", StringComparison.OrdinalIgnoreCase)
                            || uri.Host.EndsWith(".ikenley.com", StringComparison.OrdinalIgnoreCase)
                            || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase);

            return isAllowed;
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseSerilogRequestLogging();
            app.UseMiddleware<LogVersionMiddleware>();
            app.UseMiddleware<LogUserIdMiddleware>();

            //app.UseHttpsRedirection();

            app.UseRouting();

            app.UseCors();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
            });

            // https://stackoverflow.com/questions/69961449/net6-and-datetime-problem-cannot-write-datetime-with-kind-utc-to-postgresql-ty
            AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);
        }
    }
}
