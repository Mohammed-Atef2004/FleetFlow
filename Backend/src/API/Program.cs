using API.Errors;
using API.Exceptions;
using API.Observability;
using API.Security;
using Application.Common.Interfaces;
using Application;
using Infrastructure.Identity;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Data;
using Infrastructure.Seed;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Console;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using System.Security.Cryptography;
using API.Middlewares;
using API.Middleware;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;

namespace API
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();

            var builder = WebApplication.CreateBuilder(args);

            ValidateDeploymentConfiguration(builder);

            // Configuration precedence is the framework default: appsettings ?
            // appsettings.{Environment} ? user secrets (Development only, using
            // the UserSecretsId in API.csproj) ? environment variables ?
            // command line. Production must supply Jwt__SecretKey and friends
            // as environment variables; never call AddUserSecrets() here, as
            // that would let a local secrets file override real env vars.

            // ==========================
            // 1. Controllers & Swagger
            // ==========================
            builder.Services.AddControllers()
                .ConfigureApiBehaviorOptions(options =>
                {
                    // Model-binding failures ([ApiController] automatic 400)
                    // use the same Problem Details contract as controller
                    // results and the global exception handler.
                    options.InvalidModelStateResponseFactory = ModelValidationProblem.Create;
                });
            builder.Services.AddScoped<ShipmentOwnershipFilter>();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddMemoryCache();

            // Central exception handling (IExceptionHandler + Problem Details).
            // Registered before anything else so every downstream failure is
            // converted into a safe, consistent response.
            builder.Services.AddGlobalExceptionHandling();
            builder.Services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new OpenApiInfo { Title = "SLFM", Version = "v1" });

                options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    Scheme = "Bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Please enter your JWT token like this: Bearer {your_token}"
                });

                options.AddSecurityRequirement(_ =>
                    new OpenApiSecurityRequirement
                    {
                        {
                            new OpenApiSecuritySchemeReference("Bearer"),
                            new List<string>()
                        }
                    });
            });

            // ==========================
            // Structured logging
            // ==========================
            // JSON in containers (one parseable object per line, with the
            // ambient trace/span ids attached) and a compact human-readable
            // console in local development.
            builder.Logging.ClearProviders();
            if (builder.Configuration.GetValue("Logging:UseJsonConsole", false))
            {
                builder.Logging.AddJsonConsole(options =>
                {
                    options.IncludeScopes = true;
                    options.UseUtcTimestamp = true;
                    options.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ";
                    options.JsonWriterOptions = new JsonWriterOptions { Indented = false };
                });
            }
            else
            {
                builder.Logging.AddSimpleConsole(options =>
                {
                    options.IncludeScopes = true;
                    options.SingleLine = true;
                    options.TimestampFormat = "HH:mm:ss ";
                });
            }

            builder.Logging.Configure(options =>
                // Every log entry now carries the ids of the activity that
                // produced it, so a log line can be joined to its trace.
                options.ActivityTrackingOptions =
                    ActivityTrackingOptions.TraceId |
                    ActivityTrackingOptions.SpanId |
                    ActivityTrackingOptions.ParentId);

            builder.Services.AddObservability(builder.Configuration);

            // ==========================
            // Health checks
            // ==========================
            // /health/live answers "is the process up?"; /health/ready also
            // proves the database is reachable, so an orchestrator does not
            // route traffic to an API that cannot serve it.
            builder.Services
                .AddHealthChecks()
                .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"])
                .AddCheck<DistributedCacheHealthCheck>("distributed-cache", tags: ["ready"]);

            builder.Services.AddAutoMapper(cfg =>
                cfg.AddMaps(typeof(ApplicationAssemblyMarker).Assembly));

            // ==========================
            // 2. Database & Core Services
            // ==========================
            builder.Services.AddDbContext<AppDbContext>(options =>
            {
                options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"));
            });

            builder.Services.AddInfrastructure(builder.Configuration);
            var dataProtectionKeysPath = builder.Configuration["DataProtection:KeysPath"];
            if (!string.IsNullOrWhiteSpace(dataProtectionKeysPath))
            {
                var resolvedKeysPath = Path.GetFullPath(
                    dataProtectionKeysPath,
                    builder.Environment.ContentRootPath);
                builder.Services.AddDataProtection()
                    .SetApplicationName("SLFMS")
                    .PersistKeysToFileSystem(new DirectoryInfo(resolvedKeysPath));
            }
            // AddApplication registers MediatR (handlers + pipeline behaviors).
            // Do not call AddMediatR here as well: a second scan registers every
            // notification handler twice, so each domain event runs its side
            // effects twice.
            builder.Services.AddApplication(builder.Configuration);

            // ==========================
            // 3. Identity Setup
            // ==========================
            builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                // Prefer passphrase length over arbitrary character-class rules.
                // Local testers can use an 8-character password; production
                // defaults to the current NIST single-factor minimum.
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
                options.Password.RequiredLength = builder.Configuration.GetValue(
                    "Identity:Password:RequiredLength",
                    builder.Environment.IsDevelopment() ? 8 : 15);
                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

            builder.Services.AddScoped<IIdentityService, IdentityService>();
            builder.Services.AddScoped<ITokenService, TokenService>();

            // ==========================
            // 4. Token Blacklist (distributed cache)
            // ==========================
            // Redis when configured (survives restarts and is shared across
            // instances); the in-process distributed memory cache otherwise so
            // local development needs no extra infrastructure.
            var redisConnection = builder.Configuration["Redis:ConnectionString"];
            if (!string.IsNullOrWhiteSpace(redisConnection))
            {
                builder.Services.AddStackExchangeRedisCache(options =>
                {
                    options.Configuration = redisConnection;
                    options.InstanceName = "slfms:";
                });
            }
            else
            {
                builder.Services.AddDistributedMemoryCache();
            }

            builder.Services.AddSingleton<ITokenBlacklistService, TokenBlacklistService>();

            // ==========================
            // 5. JWT Authentication
            // ==========================
            var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
            var jwtOptions = jwtSection.Get<JwtOptions>();

            // Generate a process-local key only for local development so a
            // tester can start the API without configuring User Secrets.
            if (builder.Environment.IsDevelopment() &&
                string.IsNullOrWhiteSpace(jwtOptions?.SecretKey))
            {
                builder.Configuration["Jwt:SecretKey"] =
                    Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
                jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>();
            }

            // Fail fast with an actionable message. Without a signing key the
            // JwtBearer handler throws an opaque ArgumentNullException on the
            // first authenticated request instead of at startup.
            if (jwtOptions is null || string.IsNullOrWhiteSpace(jwtOptions.SecretKey))
            {
                throw new InvalidOperationException(
                    "Missing 'Jwt:SecretKey'. Configure it for development with " +
                    "`dotnet user-secrets set \"Jwt:SecretKey\" \"<at-least-32-characters>\"` " +
                    "inside the API project, or set the 'Jwt__SecretKey' environment variable in production.");
            }

            if (jwtOptions.SecretKey.Length < 32)
            {
                throw new InvalidOperationException(
                    "'Jwt:SecretKey' must be at least 32 characters: HS256 needs a 256-bit key.");
            }

            if (string.IsNullOrWhiteSpace(jwtOptions.Issuer) ||
                string.IsNullOrWhiteSpace(jwtOptions.Audience))
            {
                throw new InvalidOperationException(
                    "Both 'Jwt:Issuer' and 'Jwt:Audience' must be configured for token validation.");
            }

            if (jwtOptions.AccessTokenMinutes <= 0 || jwtOptions.RefreshTokenDays <= 0)
            {
                throw new InvalidOperationException(
                    "JWT access-token minutes and refresh-token days must both be greater than zero.");
            }

            builder.Services.Configure<JwtOptions>(jwtSection);

            builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidAudience = jwtOptions.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey)),
                    ClockSkew = TimeSpan.Zero
                };
            });

            // ==========================
            // 6. CORS Angular Frontend)
            // ==========================
            // Origins come from configuration so a deployment can allow its
            // real frontend host without a code change. The localhost default
            // keeps `dotnet run` + `ng serve` working out of the box.
            var allowedOrigins = builder.Configuration
                .GetSection("Cors:AllowedOrigins")
                .Get<string[]>() ?? ["http://localhost:4200"];

            builder.Services.AddCors(options =>
            {
                options.AddPolicy("AllowAngular", policy =>
                {
                    policy.WithOrigins(allowedOrigins)
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .AllowCredentials();
                });
            });

            // ==========================
            // 6b. Rate limiting
            // ==========================
            // Throttle authentication and public email-link attempts per IP.
            // Email-change messages are throttled by client IP + authenticated
            // account so one user cannot flood a mailbox with confirmation mail.
            var authPermitLimit = builder.Configuration
                .GetValue("RateLimiting:Auth:PermitLimit", 10);
            var authWindowSeconds = builder.Configuration
                .GetValue("RateLimiting:Auth:WindowSeconds", 60);
            var emailVerificationPermitLimit = builder.Configuration
                .GetValue("RateLimiting:EmailVerification:PermitLimit", 10);
            var emailVerificationWindowSeconds = builder.Configuration
                .GetValue("RateLimiting:EmailVerification:WindowSeconds", 60);
            var emailChangePermitLimit = builder.Configuration
                .GetValue("RateLimiting:EmailChange:PermitLimit", 5);
            var emailChangeWindowSeconds = builder.Configuration
                .GetValue("RateLimiting:EmailChange:WindowSeconds", 60);
            var aiPermitLimit = builder.Configuration
                .GetValue("RateLimiting:Ai:PermitLimit", 10);
            var aiWindowSeconds = builder.Configuration
                .GetValue("RateLimiting:Ai:WindowSeconds", 60);

            builder.Services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                options.AddPolicy(RateLimitPolicies.Authentication, httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = authPermitLimit,
                            Window = TimeSpan.FromSeconds(authWindowSeconds),
                            QueueLimit = 0,
                            AutoReplenishment = true,
                        }));

                options.AddPolicy(RateLimitPolicies.EmailVerification, httpContext =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = emailVerificationPermitLimit,
                            Window = TimeSpan.FromSeconds(emailVerificationWindowSeconds),
                            QueueLimit = 0,
                            AutoReplenishment = true,
                        }));

                options.AddPolicy(RateLimitPolicies.EmailChange, httpContext =>
                {
                    var ipAddress = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                    var userId = httpContext.User.FindFirst("domain_user_id")?.Value ?? "anonymous";
                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: $"{ipAddress}:{userId}",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = emailChangePermitLimit,
                            Window = TimeSpan.FromSeconds(emailChangeWindowSeconds),
                            QueueLimit = 0,
                            AutoReplenishment = true,
                        });
                });

                options.AddPolicy(RateLimitPolicies.Ai, httpContext =>
                {
                    // AI is backed by a paid external provider. Public demo
                    // visitors share seeded accounts, so rate-limit by domain
                    // user ID to cap spend across all sessions using that role.
                    var userId = httpContext.User.FindFirst("domain_user_id")?.Value
                        ?? httpContext.Connection.RemoteIpAddress?.ToString()
                        ?? "unknown";
                    return RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: userId,
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = aiPermitLimit,
                            Window = TimeSpan.FromSeconds(aiWindowSeconds),
                            QueueLimit = 0,
                            AutoReplenishment = true,
                        });
                });
            });

            // Authenticated by default: a new controller is protected unless it
            // explicitly opts out with [AllowAnonymous]. The anonymous slice of
            // the API (register/login/confirm-email/... and the health probes)
            // opts out deliberately.
            builder.Services.AddAuthorization(options =>
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build();
            });

            var app = builder.Build();

            // Optional, opt-in schema bootstrap for containerised runs. It is
            // disabled by default and enabled by docker-compose
            // (Database__AutoMigrate=true) so the API can start against a fresh
            // SQL Server container without a separate migration step.
            if (builder.Configuration.GetValue<bool>("Database:AutoMigrate"))
            {
                using var scope = app.Services.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                dbContext.Database.Migrate();
            }

            // Optional startup seeding (roles + first SuperAdmin). Runs after
            // migrations so the identity tables exist. No-op unless
            // Seed:Enabled is true.
            if (builder.Configuration.GetValue<bool>("Seed:Enabled"))
            {
                using var scope = app.Services.CreateScope();
                var seeder = scope.ServiceProvider.GetRequiredService<IdentitySeeder>();
                await seeder.SeedAsync();
            }

            // Optional demo business data (fleet, warehouses, inventory,
            // shipments, invoices, payments, claims). Requires Seed:Enabled as
            // well and is a no-op when any business aggregate already has rows.
            if (builder.Configuration.GetValue<bool>("Seed:DemoData:Enabled"))
            {
                using var scope = app.Services.CreateScope();
                var demoSeeder = scope.ServiceProvider.GetRequiredService<DemoDataSeeder>();
                await demoSeeder.SeedAsync();
            }

            // ==========================
            // 7. Middleware Pipeline
            // ==========================
            // Outermost middleware: catches every exception from the rest of the
            // pipeline and returns a Problem Details payload. This intentionally
            // replaces both the old custom middleware and the Developer
            // Exception Page, so development and production share one contract.
            app.UseExceptionHandler();

            // Fills in the same contract for error responses produced without a
            // body by the framework itself: authentication challenges (401),
            // authorization failures (403), routing 404/405, etc.
            app.UseStatusCodePages(ApiProblemDetails.WriteStatusCodeProblemAsync);

            if (app.Environment.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();
            app.UseCors("AllowAngular");

            // MonsterASP's free tier is one IIS website plus one MSSQL
            // database. The deployment package places Angular's production
            // files in wwwroot so the UI and API share one origin.
            var spaIndexPath = Path.Combine(app.Environment.WebRootPath ?? string.Empty, "index.html");
            var hasBundledSpa = File.Exists(spaIndexPath);
            if (hasBundledSpa)
            {
                app.UseDefaultFiles();
                app.UseStaticFiles();
            }

            app.UseAuthentication();

            // Run after authentication so account-scoped policies can use the
            // persisted domain user ID claim from the validated access token.
            app.UseRateLimiter();

            app.UseMiddleware<BlacklistMiddleware>();

            // The public demo staff accounts are shared by all visitors. Keep
            // user-account administration read-only for those accounts so a
            // visitor cannot lock out or remove another demo persona.
            app.UseMiddleware<PublicDemoAccountGuardMiddleware>();

            app.UseAuthorization();

            app.MapControllers();

            // Health probes are infrastructure endpoints: they must stay
            // reachable without a token because the caller is the orchestrator.
            app.MapHealthChecks("/health/live", new HealthCheckOptions
            {
                Predicate = _ => false,
            }).AllowAnonymous();
            app.MapHealthChecks("/health/ready", new HealthCheckOptions
            {
                Predicate = check => check.Tags.Contains("ready"),
            }).AllowAnonymous();

            if (hasBundledSpa)
            {
                app.MapFallback(async context =>
                {
                    if (context.Request.Path.StartsWithSegments("/api") ||
                        context.Request.Path.StartsWithSegments("/health") ||
                        context.Request.Path.StartsWithSegments("/swagger"))
                    {
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                        return;
                    }

                    if (Path.HasExtension(context.Request.Path.Value))
                    {
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                        return;
                    }

                    context.Response.ContentType = "text/html; charset=utf-8";
                    await context.Response.SendFileAsync(spaIndexPath);
                }).AllowAnonymous();
            }

            app.Run();
        }

        private static void ValidateDeploymentConfiguration(WebApplicationBuilder builder)
        {
            var configuration = builder.Configuration;
            var email = configuration.GetSection("EmailSettings").Get<Application.Common.Settings.EmailSettings>();

            if (builder.Environment.IsEnvironment("Demo"))
            {
                if (email is null || !email.IsDemoDelivery)
                    throw new InvalidOperationException("The Demo environment requires EmailSettings:DeliveryMode=Demo so no verification or reset tokens are written to hosting logs.");

                if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("DefaultConnection")))
                    throw new InvalidOperationException("The Demo environment requires the hosted SQL Server connection string.");

                if (string.IsNullOrWhiteSpace(configuration["DataProtection:KeysPath"]))
                    throw new InvalidOperationException("The Demo environment requires DataProtection:KeysPath pointing at MonsterASP's private persistent folder.");

                if (!configuration.GetValue<bool>("Database:AutoMigrate") ||
                    !configuration.GetValue<bool>("Seed:DemoData:Enabled"))
                    throw new InvalidOperationException("The Demo environment requires Database:AutoMigrate=true and Seed:DemoData:Enabled=true to initialize its disposable demo database.");

                var demoRoles = new[] { "DemoCustomer", "DemoDispatcher", "DemoAdmin", "DemoSuperAdmin" };
                if (!configuration.GetValue<bool>("Seed:Enabled") ||
                    demoRoles.Any(role => new[] { "Email", "Username", "Password" }
                        .Any(field => string.IsNullOrWhiteSpace(configuration[$"Seed:{role}:{field}"]))))
                    throw new InvalidOperationException("The Demo environment requires configured demo accounts for Customer, Dispatcher, Admin and SuperAdmin.");

                var demoEmails = demoRoles.Select(role => configuration[$"Seed:{role}:Email"]!.Trim());
                var bootstrapEmail = configuration["Seed:SuperAdmin:Email"]?.Trim();
                if (demoEmails.Distinct(StringComparer.OrdinalIgnoreCase).Count() != demoRoles.Length ||
                    (!string.IsNullOrWhiteSpace(bootstrapEmail) && demoEmails.Contains(bootstrapEmail, StringComparer.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Each public demo role must have a unique email distinct from the private SuperAdmin bootstrap account.");

                var demoClientUrl = configuration["ApiSettings:ClientBaseUrl"];
                if (!Uri.TryCreate(demoClientUrl, UriKind.Absolute, out var demoClientUri) || demoClientUri.Scheme != Uri.UriSchemeHttps)
                    throw new InvalidOperationException("The Demo environment requires ApiSettings:ClientBaseUrl to be an absolute HTTPS URL.");

                return;
            }

            if (!builder.Environment.IsProduction())
                return;

            var stripe = configuration.GetSection(Application.Common.Payments.StripeSettings.SectionName)
                .Get<Application.Common.Payments.StripeSettings>();
            if (stripe is null || !stripe.IsConfigured)
                throw new InvalidOperationException(
                    "Production requires Stripe secret/webhook keys, USD currency, and HTTPS success/cancel URLs. Use a supported merchant account and test webhooks before live payments.");

            if (email is null || email.IsConsoleDelivery || email.IsDemoDelivery ||
                string.IsNullOrWhiteSpace(email.Host) ||
                string.IsNullOrWhiteSpace(email.Email) ||
                string.IsNullOrWhiteSpace(email.Password))
            {
                throw new InvalidOperationException(
                    "Production requires EmailSettings:DeliveryMode=Smtp and valid EmailSettings credentials. Console delivery exposes account links in logs and cannot deliver verification or reset mail.");
            }

            if (string.IsNullOrWhiteSpace(configuration["Redis:ConnectionString"]))
                throw new InvalidOperationException("Production requires Redis:ConnectionString for shared token revocation state.");

            if (string.IsNullOrWhiteSpace(configuration["DataProtection:KeysPath"]))
                throw new InvalidOperationException("Production requires DataProtection:KeysPath pointing to durable shared storage.");

            if (configuration.GetValue<bool>("Database:AutoMigrate"))
                throw new InvalidOperationException("Database:AutoMigrate must be false in Production. Apply reviewed EF migrations as a release step before deploying the API.");

            var clientUrl = configuration["ApiSettings:ClientBaseUrl"];
            if (!Uri.TryCreate(clientUrl, UriKind.Absolute, out var clientUri) || clientUri.Scheme != Uri.UriSchemeHttps)
                throw new InvalidOperationException("Production requires ApiSettings:ClientBaseUrl to be an absolute HTTPS URL.");

            var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            if (origins.Length == 0 || origins.Any(origin =>
                    !Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps))
                throw new InvalidOperationException("Production requires Cors:AllowedOrigins to contain only approved HTTPS origins.");

            var connectionString = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("Production requires ConnectionStrings:DefaultConnection.");
            var sql = new SqlConnectionStringBuilder(connectionString);
            if (!sql.Encrypt || sql.TrustServerCertificate)
                throw new InvalidOperationException("Production SQL connections must enable Encrypt and must not trust an unverified server certificate.");
        }
    }
}
