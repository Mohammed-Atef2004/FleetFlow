using API.Tests.Integration;
using Application.Common.Settings;
using FluentAssertions;
using Infrastructure.Persistence.Data;
using Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace API.Tests.Infrastructure;

/// <summary>
/// Exercises the opt-in demo data seeder against the same EF Core in-memory
/// database the API integration tests use. The seeder builds every aggregate
/// through its real API, so this also guards the demo dataset against domain
/// rule changes.
/// </summary>
public class DemoDataSeederTests
{
    [Fact]
    public async Task Seeder_populates_every_business_area_and_skips_when_data_exists()
    {
        await using var factory = new ApiFactory();
        _ = factory.CreateClient(); // boot the host so the in-memory store exists

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();

        var seeder = new DemoDataSeeder(
            db,
            Options.Create(new SeedSettings
            {
                Enabled = true,
                DemoData = new DemoDataSeedSettings { Enabled = true }
            }),
            NullLogger<DemoDataSeeder>.Instance);

        await seeder.SeedAsync();

        (await db.Warehouse.CountAsync()).Should().Be(3);
        (await db.InventoryItems.CountAsync()).Should().Be(6);
        (await db.InventoryMovements.CountAsync()).Should().BeGreaterThan(0);
        (await db.Vehicles.CountAsync()).Should().Be(15);
        (await db.VehicleFuelReadings.CountAsync()).Should().BeGreaterThan(0);
        (await db.Drivers.CountAsync()).Should().Be(14);
        (await db.Shifts.CountAsync()).Should().Be(4);
        (await db.Shipments.CountAsync()).Should().Be(7);
        (await db.Invoices.CountAsync()).Should().Be(5);
        (await db.Payments.CountAsync()).Should().Be(3);
        (await db.InsuranceClaims.CountAsync()).Should().Be(4);

        // Seeded rows must not enqueue outbox messages.
        (await db.OutboxMessages.CountAsync()).Should().Be(0);

        // A restart (second run) must not duplicate the dataset.
        await seeder.SeedAsync();
        (await db.Shipments.CountAsync()).Should().Be(7);
        (await db.Vehicles.CountAsync()).Should().Be(15);
    }
}
