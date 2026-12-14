using Domain.Drivers;
using Domain.Inventory;
using Domain.Shifts;
using Domain.Shipments;
using Application.Common.Ai;
using Application.Common.Interfaces;
using Application.Features.Users.Services;
using Domain.Claims;
using Domain.Invoices;
using Domain.Payments;
using Domain.Users;
using Domain.Vehicles;
using Domain.Warehouse;
using Application.Features.Audit;
using Application.Common.Payments;
using Infrastructure.Payments;
using Infrastructure.Identity;
using Infrastructure.Persistence.Repositories;
using Infrastructure.Persistence.Data;
using Infrastructure.Persistence.Interceptors;
using Infrastructure.Persistence.Outbox;
using Infrastructure.Repositories;
using Infrastructure.Repositories.Shared;
using Infrastructure.Seed;
using Infrastructure.Services;
using Infrastructure.Services.Ai;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Infrastructure.Persistence
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration)
        {
            services.AddScoped<DomainEventInterceptor>();

            services.AddDbContext<AppDbContext>((sp, options) =>
            {
                var interceptor = sp.GetRequiredService<DomainEventInterceptor>();
                var connectionString = configuration.GetConnectionString("DefaultConnection");

                options.UseSqlServer(connectionString);
                options.AddInterceptors(interceptor);
            });

            services.AddScoped<IUnitOfWork, UnitOfWork>();

            // Durable, at-least-once domain-event dispatch. The interceptor writes
            // outbox rows in the same transaction; this worker replays them.
            services.Configure<OutboxOptions>(configuration.GetSection(OutboxOptions.SectionName));
            services.AddHostedService<OutboxProcessor>();
            services.Configure<StripeSettings>(configuration.GetSection(StripeSettings.SectionName));

            // Settings used by infrastructure services (bound once, injected via IOptions)
            services.Configure<Application.Common.Settings.EmailSettings>(
                configuration.GetSection(Application.Common.Settings.EmailSettings.SectionName));

            services.AddScoped<IVehicleRepository, VehicleRepository>();
            services.AddScoped<IVehicleFuelReadingRepository, VehicleFuelReadingRepository>();
            services.AddScoped<IWarehouseRepository, WarehouseRepository>();
            services.AddScoped<IInventoryItemRepository, InventoryItemRepository>();
            services.AddScoped<IInventoryMovementRepository, InventoryMovementRepository>();
            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IInvoiceRepository, InvoiceRepository>();
            services.AddScoped<IClaimRepository,ClaimRepository>();
            services.AddScoped<IPaymentRepository,PaymentRepository>();
            services.AddScoped<IAuditLogReadRepository, AuditLogReadRepository>();
            services.AddScoped<IDriverRepository, DriverRepository>();
            services.AddScoped<IShiftRepository, ShiftRepository>();
            services.AddScoped<IShipmentRepository, ShipmentRepository>();
            // IVehicleRepository already implements IVehicleUniquenessChecker,
            // but the domain service is injected on its own into Vehicle.Create flows.
            services.AddScoped<IVehicleUniquenessChecker, VehicleUniquenessChecker>();
            services.AddScoped<IDriverUniquenessChecker, DriverUniquenessChecker>();
            services.AddScoped<IPaymentGateway, MockPaymentGateway>();
            services.AddHttpClient<IStripePaymentService, StripePaymentService>(client =>
            {
                client.BaseAddress = new Uri("https://api.stripe.com/");
                client.Timeout = TimeSpan.FromSeconds(20);
            });

            // OpenAI-compatible client. The typed client is registered even when
            // Ai:Enabled is false; the service then returns Ai.NotConfigured
            // without making a network call, so slices can degrade gracefully.
            services.AddHttpClient<IAiService, OpenAiService>((sp, client) =>
            {
                var settings = sp.GetRequiredService<IOptions<AiSettings>>().Value;
                client.Timeout = TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 5, 120));
            });

            // 7. Register Services
            services.AddHttpContextAccessor();
            services.AddScoped<IIdentityService, IdentityService>();
            services.AddScoped<IdentitySeeder>();
            services.AddScoped<DemoDataSeeder>();
            services.AddScoped<ITotpService, TotpService>();
            services.AddScoped<IAuditService, AuditService>();
            services.AddScoped<ITokenService, TokenService>();
            services.AddTransient<IEmailService, EmailService>();
            services.AddDataProtection();
            services.AddSingleton<IPasswordHasher, PasswordHasher>();

            return services;
        }
    }
}
