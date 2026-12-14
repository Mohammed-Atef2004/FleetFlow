using Application.Common.Settings;
using Domain.Claims;
using Domain.Claims.ValueObjects;
using Domain.Drivers;
using Domain.Drivers.Enums;
using Domain.Drivers.ValueObjects;
using Domain.Inventory;
using Domain.Inventory.Enums;
using Domain.Inventory.ValueObjects;
using Domain.Invoices;
using Domain.Payments;
using Domain.SharedKernel;
using Domain.Shifts;
using Domain.Shipments.Enums;
using Domain.Users;
using Domain.Shipments.ValueObjects;
using Domain.Vehicles;
using Domain.Vehicles.Enums;
using Domain.Vehicles.ValueObjects;
using Domain.Warehouse.ValueObjects;
using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ShipmentAggregate = Domain.Shipments.Shipment;
using VehicleAggregate = Domain.Vehicles.Vehicle;
using WarehouseAggregate = Domain.Warehouse.Warehouse;

namespace Infrastructure.Seed;

/// <summary>
/// Opt-in demo dataset: a small but realistic fleet, set of warehouses, stock,
/// shipments, invoices, payments and insurance claims. It exists so the UI has
/// something meaningful to show during a demo instead of an empty database.
///
/// Guards:
/// <list type="bullet">
/// <item>Runs only when <c>Seed:Enabled</c> and <c>Seed:DemoData:Enabled</c> are both true.</item>
/// <item>Skips entirely if any business aggregate already has rows, so it can
/// never duplicate data or overwrite an operator's work.</item>
/// <item>Builds everything with the real aggregate APIs, then saves once, so a
/// failure leaves the database untouched.</item>
/// <item>Clears domain events before saving: seeded rows must not enqueue
/// outbox messages (which could send demo emails or trigger async handlers).</item>
/// </list>
/// </summary>
public sealed class DemoDataSeeder
{
    private readonly AppDbContext _dbContext;
    private readonly SeedSettings _settings;
    private readonly ILogger<DemoDataSeeder> _logger;

    public DemoDataSeeder(
        AppDbContext dbContext,
        IOptions<SeedSettings> settings,
        ILogger<DemoDataSeeder> logger)
    {
        _dbContext = dbContext;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (!_settings.Enabled || !_settings.DemoData.Enabled)
        {
            _logger.LogDebug(
                "Demo data seeding is disabled (Seed:Enabled and Seed:DemoData:Enabled must both be true).");
            return;
        }

        if (await HasBusinessDataAsync(ct))
        {
            _logger.LogInformation(
                "Demo data seeding skipped: business data already exists.");
            return;
        }

        var now = DateTime.UtcNow;
        var customerId = await ResolveCustomerIdAsync(ct);

        try
        {
            var dataset = Build(now, customerId);

            _dbContext.Warehouse.AddRange(dataset.Warehouses);
            _dbContext.InventoryItems.AddRange(dataset.InventoryItems);
            _dbContext.InventoryMovements.AddRange(dataset.InventoryMovements);
            _dbContext.Vehicles.AddRange(dataset.Vehicles);
            _dbContext.VehicleFuelReadings.AddRange(dataset.FuelReadings);
            _dbContext.Drivers.AddRange(dataset.Drivers);
            _dbContext.Shifts.AddRange(dataset.Shifts);
            _dbContext.Shipments.AddRange(dataset.Shipments);
            _dbContext.Invoices.AddRange(dataset.Invoices);
            _dbContext.Payments.AddRange(dataset.Payments);
            _dbContext.InsuranceClaims.AddRange(dataset.Claims);

            await _dbContext.SaveChangesAsync(ct);

            _logger.LogInformation(
                "Seeded demo data: {Warehouses} warehouses, {Items} inventory items, " +
                "{Vehicles} vehicles, {Drivers} drivers, {Shifts} shifts, {Shipments} shipments, " +
                "{Invoices} invoices, {Payments} payments, {Claims} claims.",
                dataset.Warehouses.Count,
                dataset.InventoryItems.Count,
                dataset.Vehicles.Count,
                dataset.Drivers.Count,
                dataset.Shifts.Count,
                dataset.Shipments.Count,
                dataset.Invoices.Count,
                dataset.Payments.Count,
                dataset.Claims.Count);
        }
        catch (InvalidOperationException ex)
        {
            // The dataset is built in memory and saved in one go, so nothing was
            // written. Keep the API usable and surface the reason in the log.
            _dbContext.ChangeTracker.Clear();
            _logger.LogError(ex, "Demo data seeding failed; no business data was written.");
        }
        catch (DbUpdateException ex)
        {
            // A relational constraint can reject the dataset even when the domain
            // accepted it. Never take the whole API down because of demo data.
            _dbContext.ChangeTracker.Clear();
            _logger.LogError(ex, "Demo data seeding failed on save; no business data was written.");
        }
    }

    private async Task<bool> HasBusinessDataAsync(CancellationToken ct) =>
        await _dbContext.Warehouse.AnyAsync(ct)
        || await _dbContext.InventoryItems.AnyAsync(ct)
        || await _dbContext.Vehicles.AnyAsync(ct)
        || await _dbContext.Drivers.AnyAsync(ct)
        || await _dbContext.Shipments.AnyAsync(ct)
        || await _dbContext.Invoices.AnyAsync(ct)
        || await _dbContext.InsuranceClaims.AnyAsync(ct);

    private async Task<Guid> ResolveCustomerIdAsync(CancellationToken ct)
    {
        // Claims only store a customer Guid. Reuse the first real account when
        // one exists so the demo data points at a plausible user.
        var existing = await _dbContext.DomainUsers
            .AsNoTracking()
            .Where(user => user.Role == UserRole.Customer)
            .Select(user => (Guid?)user.Id)
            .FirstOrDefaultAsync(ct);

        return existing ?? Guid.Parse("11111111-1111-1111-1111-111111111111");
    }

    // ─────────────────────────── Dataset ───────────────────────────

    private static DemoDataset Build(DateTime now, Guid customerId)
    {
        // ---------- Warehouses ----------
        var cairo = NewWarehouse(
            "Cairo Central Warehouse",
            "12 Industrial Zone, 6th of October",
            "Cairo", "Egypt", "12568");
        var cairoA1 = AddLocation(cairo, "A-01", 200);
        var cairoA2 = AddLocation(cairo, "A-02", 150);

        var alexandria = NewWarehouse(
            "Alexandria Port Hub",
            "48 El-Gaish Road, Port District",
            "Alexandria", "Egypt", "21599");
        var alexB1 = AddLocation(alexandria, "B-01", 120);

        var giza = NewWarehouse(
            "Giza Distribution Center",
            "7 Industrial Estate, Sheikh Zayed",
            "Giza", "Egypt", "12588");
        var gizaC1 = AddLocation(giza, "C-01", 80);

        // ---------- Inventory ----------
        var bearings = NewItem(
            "SKU-1001", "Industrial Bearings",
            "Sealed bearing set for conveyor rollers",
            quantity: 420, reorderThreshold: 100, weightKg: 12m,
            cairo, cairoA1);
        var hydraulicOil = NewItem(
            "SKU-1002", "Hydraulic Oil 20L",
            "ISO VG 46 hydraulic fluid",
            quantity: 85, reorderThreshold: 40, weightKg: 20m,
            cairo, cairoA2);
        var palletWrap = NewItem(
            "SKU-2001", "Pallet Wrap Film",
            "Stretch film, 500 mm x 300 m",
            quantity: 35, reorderThreshold: 60, weightKg: 8m,
            alexandria, alexB1);
        var shippingLabels = NewItem(
            "SKU-2002", "Shipping Labels (roll)",
            "Thermal labels, 100 x 150 mm",
            quantity: 12, reorderThreshold: 25, weightKg: 2m,
            giza, gizaC1);
        var sensors = NewItem(
            "SKU-3001", "Refrigeration Sensors",
            "Cold-chain temperature sensors",
            quantity: 0, reorderThreshold: 15, weightKg: 1m,
            giza, gizaC1);
        var cargoStraps = NewItem(
            "SKU-3002", "Cargo Straps",
            "Heavy-duty ratchet straps, 5 m",
            quantity: 160, reorderThreshold: 50, weightKg: 5m,
            cairo, cairoA1);

        var items = new List<InventoryItem>
        {
            bearings, hydraulicOil, palletWrap, shippingLabels, sensors, cargoStraps
        };

        var movements = new List<InventoryMovement>
        {
            NewMovement(bearings, InventoryMovementType.InitialStock, 500, 500, "Opening stock", now.AddDays(-40)),
            NewMovement(bearings, InventoryMovementType.StockRemoved, 80, 420, "Production line pick", now.AddDays(-12)),
            NewMovement(hydraulicOil, InventoryMovementType.InitialStock, 85, 85, "Opening stock", now.AddDays(-40)),
            NewMovement(palletWrap, InventoryMovementType.InitialStock, 90, 90, "Opening stock", now.AddDays(-40)),
            NewMovement(palletWrap, InventoryMovementType.StockRemoved, 35, 55, "Outbound packing", now.AddDays(-18)),
            NewMovement(palletWrap, InventoryMovementType.StockRemoved, 20, 35, "Outbound packing", now.AddDays(-5)),
            NewMovement(shippingLabels, InventoryMovementType.InitialStock, 40, 40, "Opening stock", now.AddDays(-40)),
            NewMovement(shippingLabels, InventoryMovementType.StockRemoved, 18, 22, "Label reprints", now.AddDays(-9)),
            NewMovement(shippingLabels, InventoryMovementType.StockRemoved, 10, 12, "Label reprints", now.AddDays(-3)),
            NewMovement(sensors, InventoryMovementType.InitialStock, 25, 25, "Opening stock", now.AddDays(-40)),
            NewMovement(sensors, InventoryMovementType.StockRemoved, 25, 0, "Deployed to reefer fleet", now.AddDays(-7)),
            NewMovement(cargoStraps, InventoryMovementType.InitialStock, 160, 160, "Opening stock", now.AddDays(-40)),
        };

        // ---------- Vehicles ----------
        var volvo = NewVehicle("CAI-4821", "Volvo FH", 2023, "Diesel");
        var mercedes = NewVehicle("ALX-7734", "Mercedes-Benz Actros", 2022, "Diesel");
        var iveco = NewVehicle("GIZ-2098", "Iveco Stralis", 2021, "Diesel");
        var hilux = NewVehicle("CAI-5510", "Toyota Hilux", 2020, "Petrol");
        var man = NewVehicle("ALX-6620", "MAN TGX", 2024, "Diesel");
        var scania = NewVehicle("CAI-3147", "Scania R450", 2023, "Diesel");
        var isuzu = NewVehicle("GIZ-8852", "Isuzu NPR", 2022, "Diesel");
        var hyundai = NewVehicle("ALX-4076", "Hyundai Mighty", 2021, "Diesel");
        var renault = NewVehicle("CAI-9263", "Renault Trucks T", 2024, "Diesel");
        var mitsubishi = NewVehicle("GIZ-1735", "Mitsubishi Fuso Canter", 2020, "Diesel");
        var nissan = NewVehicle("CAI-7038", "Nissan UD Quon", 2022, "Diesel");
        var jac = NewVehicle("ALX-2509", "JAC N-Series", 2021, "Diesel");
        var chevrolet = NewVehicle("GIZ-4162", "Chevrolet N300", 2019, "Petrol");
        var sprinter = NewVehicle("CAI-8314", "Mercedes-Benz Sprinter", 2024, "Diesel");
        var volvoFmx = NewVehicle("ALX-9451", "Volvo FMX", 2023, "Diesel");

        Ok(mercedes.ScheduleMaintenance(
            now.AddDays(1),
            Ok(MaintenanceDescription.Create("Scheduled 80,000 km service"), "maintenance description")),
            "schedule vehicle maintenance");
        Ok(mercedes.CompleteMaintenance(
            mercedes.MaintenanceSchedules.Last().Id,
            Ok(MaintenanceRemarks.Create("Oil, filters and brake pads replaced."), "maintenance remarks")),
            "complete vehicle maintenance");

        Ok(volvo.ScheduleMaintenance(
            now.AddDays(10),
            Ok(MaintenanceDescription.Create("Oil and filter change"), "maintenance description")),
            "schedule vehicle maintenance");
        Ok(volvo.ScheduleMaintenance(
            now.AddDays(30),
            Ok(MaintenanceDescription.Create("Brake system inspection"), "maintenance description")),
            "schedule vehicle maintenance");

        Ok(iveco.UpdateStatus(VehicleStatus.InMaintenance), "vehicle status");
        Ok(iveco.ScheduleMaintenance(
            now.AddDays(2),
            Ok(MaintenanceDescription.Create("Engine diagnostics and turbo check"), "maintenance description")),
            "schedule vehicle maintenance");

        Ok(man.UpdateStatus(VehicleStatus.InUse), "vehicle status");
        Ok(hilux.Retire(), "retire vehicle");

        var vehicles = new List<VehicleAggregate>
        {
            volvo, mercedes, iveco, hilux, man, scania, isuzu, hyundai, renault, mitsubishi,
            nissan, jac, chevrolet, sprinter, volvoFmx
        };

        var fuelReadings = new List<VehicleFuelReading>();
        AddFuelHistory(fuelReadings, volvo.Id.Value, now,
            (65m, 122_300m, 10),
            (58m, 122_880m, 5),
            (61m, 123_540m, 1));
        AddFuelHistory(fuelReadings, mercedes.Id.Value, now,
            (72m, 98_200m, 14),
            (66m, 98_860m, 4));
        AddFuelHistory(fuelReadings, man.Id.Value, now,
            (54m, 41_120m, 6));
        Ok(volvo.RecordFuelConsumption(
            Ok(FuelConsumption.Create(61m, 123_540m), "fuel consumption")), "record fuel consumption");
        Ok(mercedes.RecordFuelConsumption(
            Ok(FuelConsumption.Create(66m, 98_860m), "fuel consumption")), "record fuel consumption");

        // ---------- Drivers ----------
        var ahmed = NewDriver("Ahmed Hassan", "DL-100200300", now.AddYears(2), "C");
        Ok(ahmed.RecordTripRating(4.8), "driver rating");

        var mona = NewDriver("Mona Salem", "DL-400500600", now.AddMonths(18), "B");
        Ok(mona.RecordTripRating(4.5), "driver rating");

        var omar = NewDriver("Omar Khaled", "DL-700800900", now.AddMonths(12), "C");
        Ok(omar.Suspend(DriverSuspensionReason.AdminAction), "suspend driver");

        var sara = NewDriver("Sara Nabil", "DL-111222333", now.AddMonths(6), "B");
        Ok(sara.Terminate(), "terminate driver");

        var youssef = NewDriver("Youssef Ibrahim", "DL-222333444", now.AddYears(3), "C");
        Ok(youssef.RecordTripRating(4.9), "driver rating");
        var farah = NewDriver("Farah Mahmoud", "DL-333444555", now.AddYears(2), "B");
        Ok(farah.RecordTripRating(4.7), "driver rating");
        var tarek = NewDriver("Tarek Mostafa", "DL-444555666", now.AddMonths(20), "C");
        var dina = NewDriver("Dina Ashraf", "DL-555666777", now.AddYears(1), "B");
        var kareem = NewDriver("Kareem Samir", "DL-666777888", now.AddYears(2), "C");
        var salma = NewDriver("Salma Hossam", "DL-777888999", now.AddYears(3), "B");
        var mazen = NewDriver("Mazen Reda", "DL-888999000", now.AddMonths(22), "C");
        var reem = NewDriver("Reem Fawzy", "DL-999000111", now.AddYears(1), "B");
        var hany = NewDriver("Hany Adel", "DL-101112131", now.AddYears(2), "C");
        var laila = NewDriver("Laila Nasser", "DL-141516171", now.AddYears(3), "B");

        var drivers = new List<Driver>
        {
            ahmed, mona, omar, sara, youssef, farah, tarek, dina,
            kareem, salma, mazen, reem, hany, laila
        };

        // ---------- Shifts ----------
        var tomorrowMorning = NewShift(ahmed, now.Date.AddDays(1).AddHours(8), now.Date.AddDays(1).AddHours(16));
        Ok(ahmed.AssignShift(tomorrowMorning.Id), "assign shift");

        var activeShift = NewShift(mona, now.AddHours(-2), now.AddHours(4));
        Ok(activeShift.Start(), "start shift");
        Ok(mona.AssignShift(activeShift.Id), "assign shift");

        var completedShift = NewShift(ahmed, now.AddMinutes(-30), now.AddHours(3));
        // A completed shift records real start/end times; the demo window is
        // still open so the aggregate accepts the transition.
        Ok(completedShift.Start(), "start shift");
        Ok(completedShift.Complete(), "complete shift");

        var cancelledShift = NewShift(mona, now.Date.AddDays(3).AddHours(8), now.Date.AddDays(3).AddHours(16));
        Ok(cancelledShift.Cancel(), "cancel shift");

        var shifts = new List<Shift>
        {
            tomorrowMorning, activeShift, completedShift, cancelledShift
        };

        // ---------- Shipments ----------
        var delivered = NewShipment(customerId,
            "SLFMS-DEMO-1001", ShipmentPriority.Express,
            "Mona Adel", "+20 100 111 2233",
            "18 Nile Street", "Alexandria", "Alexandria", "21500", "Egypt",
            new PackageSpec("Laptop docking stations", 12m, 60, 40, 30, DeclaredValue: 1_800m, Category: "Electronics"));
        Ok(delivered.AssignCarrier("Nile Express", now.AddDays(-1)), "assign carrier");
        Ok(delivered.Dispatch(), "dispatch");
        Ok(delivered.AddRoutePoint("Cairo Central Warehouse", "Picked up from sender", now.AddDays(-5), RoutePointType.Origin), "route point");
        Ok(delivered.AddRoutePoint("Cairo Sorting Facility", "Sorted for Alexandria route", now.AddDays(-3), RoutePointType.Transit), "route point");
        Ok(delivered.AddRoutePoint("Alexandria Delivery Station", "Out for delivery", now.AddDays(-1), RoutePointType.OutForDelivery), "route point");
        Ok(delivered.MarkDelivered(now.AddHours(-6), "Mona Adel"), "mark delivered");

        var inTransit = NewShipment(customerId,
            "SLFMS-DEMO-1002", ShipmentPriority.Standard,
            "Karim Fathy", "+20 122 555 7788",
            "5 El-Horreya Road", "Tanta", "Gharbia", "31511", "Egypt",
            new PackageSpec("Office chairs", 35m, 80, 60, 90, DeclaredValue: 950m, Category: "Furniture"),
            new PackageSpec("Printer paper", 20m, 50, 40, 30, DeclaredValue: 120m));
        Ok(inTransit.AssignCarrier("Delta Cargo", now.AddDays(2)), "assign carrier");
        Ok(inTransit.Dispatch(), "dispatch");
        Ok(inTransit.AddRoutePoint("Cairo Central Warehouse", "Loaded onto Delta Cargo truck", now.AddDays(-1), RoutePointType.Origin), "route point");
        Ok(inTransit.AddRoutePoint("Tanta Transit Hub", "Arrived at transit hub", now.AddHours(-4), RoutePointType.Transit), "route point");

        var atCustoms = NewShipment(customerId,
            "SLFMS-DEMO-1003", ShipmentPriority.Standard,
            "Nour Trading LLC", "+971 50 123 4567",
            "Warehouse 4, Jebel Ali Free Zone", "Dubai", "Dubai", "00000", "United Arab Emirates",
            new PackageSpec("Textile rolls", 120m, 120, 80, 80, DeclaredValue: 3_400m, Category: "Textiles"));
        Ok(atCustoms.AssignCarrier("Gulf Freight", now.AddDays(4)), "assign carrier");
        Ok(atCustoms.Dispatch(), "dispatch");
        Ok(atCustoms.AddRoutePoint("Cairo Central Warehouse", "Export paperwork prepared", now.AddDays(-2), RoutePointType.Origin), "route point");
        Ok(atCustoms.AddRoutePoint("Cairo Airport Customs", "Awaiting customs clearance", now.AddHours(-10), RoutePointType.CustomsClearance), "route point");

        var outForDelivery = NewShipment(customerId,
            "SLFMS-DEMO-1004", ShipmentPriority.Overnight,
            "Hala Mostafa", "+20 111 909 3344",
            "22 El-Nasr Street", "Giza", "Giza", "12511", "Egypt",
            new PackageSpec("Medical supplies", 6m, 40, 30, 20, Fragile: true, Refrigerated: true, DeclaredValue: 2_100m, Category: "Healthcare"));
        Ok(outForDelivery.AssignCarrier("Rapid Courier", now), "assign carrier");
        Ok(outForDelivery.Dispatch(), "dispatch");
        Ok(outForDelivery.AddRoutePoint("Giza Distribution Center", "Picked from warehouse", now.AddHours(-5), RoutePointType.Origin), "route point");
        Ok(outForDelivery.AddRoutePoint("Dokki Delivery Station", "Out for delivery", now.AddHours(-1), RoutePointType.OutForDelivery), "route point");

        var deliveryFailed = NewShipment(customerId,
            "SLFMS-DEMO-1005", ShipmentPriority.Express,
            "Youssef Samir", "+20 100 777 6655",
            "9 El-Gomhoreya Street", "Mansoura", "Dakahlia", "35511", "Egypt",
            new PackageSpec("Smartphones", 4m, 30, 20, 10, DeclaredValue: 2_800m, Category: "Electronics"));
        Ok(deliveryFailed.AssignCarrier("Rapid Courier", now), "assign carrier");
        Ok(deliveryFailed.Dispatch(), "dispatch");
        Ok(deliveryFailed.AddRoutePoint("Cairo Sorting Facility", "Handed to courier", now.AddDays(-1), RoutePointType.Origin), "route point");
        Ok(deliveryFailed.AddRoutePoint("Mansoura Delivery Station", "Out for delivery", now.AddHours(-3), RoutePointType.OutForDelivery), "route point");
        Ok(deliveryFailed.MarkDeliveryFailed("Recipient unavailable at the address."), "mark delivery failed");

        var awaitingPackages = NewShipment(customerId,
            "SLFMS-DEMO-1006", ShipmentPriority.Economy,
            "Tarek Ibrahim", "+20 109 445 2211",
            "31 Corniche El-Nil", "Aswan", "Aswan", "81511", "Egypt");

        var cancelled = NewShipment(customerId,
            "SLFMS-DEMO-1007", ShipmentPriority.Standard,
            "Salma Youssef", "+20 128 330 9911",
            "3 El-Thawra Street", "Luxor", "Luxor", "85951", "Egypt",
            new PackageSpec("Garden furniture", 60m, 150, 80, 60, DeclaredValue: 1_250m, Category: "Furniture"));
        Ok(cancelled.Cancel("Customer requested cancellation before pickup.", "demo.operator"), "cancel shipment");

        var shipments = new List<ShipmentAggregate>
        {
            delivered, inTransit, atCustoms, outForDelivery, deliveryFailed, awaitingPackages, cancelled
        };

        // ---------- Invoices & payments ----------
        var draftInvoice = NewInvoice(customerId, awaitingPackages.Id.Value,
            ("Freight — Cairo to Alexandria", 1_200m, 1),
            ("Fuel surcharge", 150m, 1));

        var issuedInvoice = NewInvoice(customerId, delivered.Id.Value,
            ("Freight — Cairo to Tanta", 980m, 1),
            ("Handling and packing", 120m, 2));
        Ok(issuedInvoice.Issue(), "issue invoice");

        var paidInvoice = NewInvoice(customerId, inTransit.Id.Value,
            ("Cold-chain shipment to Giza", 1_650m, 1),
            ("Refrigeration surcharge", 250m, 1));
        Ok(paidInvoice.Issue(), "issue invoice");
        Ok(paidInvoice.Pay(), "pay invoice");

        var refundedInvoice = NewInvoice(customerId, atCustoms.Id.Value,
            ("Export documentation — Dubai lane", 420m, 1));
        Ok(refundedInvoice.Issue(), "issue invoice");

        var cancelledInvoice = NewInvoice(customerId, cancelled.Id.Value,
            ("Cancelled pickup — Luxor", 300m, 1));
        Ok(cancelledInvoice.Cancel(), "cancel invoice");

        var invoices = new List<Invoice>
        {
            draftInvoice, issuedInvoice, paidInvoice, refundedInvoice, cancelledInvoice
        };

        var bankTransfer = Ok(PaymentMethod.BankTransfer(), "payment method");


        // Each payment must own its PaymentMethod instance. The value object is
        // mapped as an owned type, and EF Core writes NULL when the same
        // instance is shared between two owners.
        var processedPayment = Ok(
            Payment.Create(
                paidInvoice.Id,
                paidInvoice.TotalPrice,
                Ok(PaymentMethod.CreditCard("Visa", "4242"), "payment method")),
            "payment");
        Ok(processedPayment.Process("DEMO-TX-1001"), "process payment");

        var refundedPayment = Ok(
            Payment.Create(
                refundedInvoice.Id,
                refundedInvoice.TotalPrice,
                Ok(PaymentMethod.BankTransfer(), "payment method")),
            "payment");
        Ok(refundedPayment.Process("DEMO-TX-1002"), "process payment");
        Ok(refundedPayment.Refund(), "refund payment");

        var failedPayment = Ok(
            Payment.Create(issuedInvoice.Id, issuedInvoice.TotalPrice,
                Ok(PaymentMethod.CreditCard("Visa", "4242"), "payment method")),
            "payment");
        Ok(failedPayment.Fail("DEMO-TX-1003", "Card declined by the issuing bank."), "fail payment");

        var payments = new List<Payment>
        {
            processedPayment, refundedPayment, failedPayment
        };

        // ---------- Insurance claims ----------
        var claimDocument = Ok(
            ClaimDocument.Create(
                "damage-report.pdf",
                "https://demo.slfms.local/docs/damage-report.pdf",
                "application/pdf",
                245_000),
            "claim document");

        var submittedClaim = Ok(
            InsuranceClaim.Submit(
                delivered.Id.Value,
                customerId,
                Ok(ClaimAmount.TryCreate(1_500m, "USD"), "claim amount"),
                "Water damage to two pallets discovered after delivery.",
                claimDocument),
            "submit claim");

        var underReviewClaim = Ok(
            InsuranceClaim.Submit(
                deliveryFailed.Id.Value,
                customerId,
                Ok(ClaimAmount.TryCreate(800m, "USD"), "claim amount"),
                "Delivery failed and the parcel could not be recovered."),
            "submit claim");
        Ok(underReviewClaim.StartReview(), "start claim review");

        var paidClaim = Ok(
            InsuranceClaim.Submit(
                inTransit.Id.Value,
                customerId,
                Ok(ClaimAmount.TryCreate(2_000m, "USD"), "claim amount"),
                "Forklift damage during warehouse handling."),
            "submit claim");
        Ok(paidClaim.AddItem(
            "Replacement pallet", Ok(ClaimAmount.TryCreate(900m, "USD"), "claim amount"), 1),
            "claim item");
        Ok(paidClaim.AddItem(
            "Repacking labour", Ok(ClaimAmount.TryCreate(400m, "USD"), "claim amount"), 1),
            "claim item");
        Ok(paidClaim.StartReview(), "start claim review");
        Ok(paidClaim.Approve(Ok(ClaimAmount.TryCreate(1_800m, "USD"), "claim amount")), "approve claim");
        Ok(paidClaim.ProcessPayment(), "process claim payment");

        var rejectedClaim = Ok(
            InsuranceClaim.Submit(
                awaitingPackages.Id.Value,
                customerId,
                Ok(ClaimAmount.TryCreate(500m, "USD"), "claim amount"),
                "Cosmetic damage reported before the shipment was dispatched."),
            "submit claim");
        Ok(rejectedClaim.StartReview(), "start claim review");
        Ok(rejectedClaim.Reject("Damage was pre-existing and not covered by the policy."), "reject claim");

        var claims = new List<InsuranceClaim>
        {
            submittedClaim, underReviewClaim, paidClaim, rejectedClaim
        };

        // Seeded rows must not emit domain events: the outbox would later send
        // demo emails or run async handlers against data that is already final.
        SilenceEvents(
            warehouses: [cairo, alexandria, giza],
            items,
            vehicles,
            drivers,
            shifts,
            shipments,
            invoices,
            payments,
            claims);

        return new DemoDataset(
            [cairo, alexandria, giza],
            items,
            movements,
            vehicles,
            fuelReadings,
            drivers,
            shifts,
            shipments,
            invoices,
            payments,
            claims);
    }

    // ─────────────────────────── Builders ───────────────────────────

    private static WarehouseAggregate NewWarehouse(
        string name, string street, string city, string country, string zipCode)
    {
        var address = Ok(Address.Create(street, city, country, zipCode), "warehouse address");
        return Ok(
            WarehouseAggregate.Create(WarehouseId.New(), name, address),
            "warehouse");
    }

    private static StorageLocationId AddLocation(WarehouseAggregate warehouse, string name, int capacity)
    {
        var locationId = StorageLocationId.New();
        Ok(
            warehouse.AddStorageLocation(
                locationId,
                name,
                Ok(Capacity.Create(capacity), "storage capacity")),
            $"storage location {name}");
        return locationId;
    }

    private static InventoryItem NewItem(
        string sku,
        string name,
        string? description,
        int quantity,
        int reorderThreshold,
        decimal weightKg,
        WarehouseAggregate warehouse,
        StorageLocationId locationId)
    {
        var item = Ok(
            InventoryItem.Create(
                InventoryItemId.New(),
                Ok(ProductInfo.Create(sku, name, description), "product info"),
                Ok(StockLevel.Create(quantity, reorderThreshold), "stock level"),
                Weight.InKilograms(weightKg)),
            $"inventory item {sku}");

        Ok(item.AssignToLocation(warehouse.Id, locationId), $"assign inventory item {sku}");
        return item;
    }

    private static InventoryMovement NewMovement(
        InventoryItem item,
        InventoryMovementType type,
        int units,
        int resultingQuantity,
        string reason,
        DateTime occurredAt) =>
        Ok(
            InventoryMovement.Create(
                item.Id.Value,
                type,
                units,
                resultingQuantity,
                reason,
                occurredAt),
            "inventory movement");

    private static VehicleAggregate NewVehicle(string plate, string model, int year, string engineType) =>
        Ok(
            VehicleAggregate.Register(
                Ok(VehiclePlateNumber.Create(plate), "vehicle plate"),
                Ok(VehicleSpecification.Create(model, year, engineType), "vehicle specification"),
                AlwaysUniqueVehicleChecker.Instance),
            $"vehicle {plate}");

    private static void AddFuelHistory(
        ICollection<VehicleFuelReading> readings,
        Guid vehicleId,
        DateTime now,
        params (decimal Liters, decimal Odometer, int DaysAgo)[] fills)
    {
        decimal? previousOdometer = null;

        foreach (var fill in fills.OrderByDescending(f => f.DaysAgo))
        {
            var reading = Ok(
                VehicleFuelReading.Create(
                    vehicleId,
                    fill.Liters,
                    fill.Odometer,
                    previousOdometer,
                    now.AddDays(-fill.DaysAgo)),
                "fuel reading");

            readings.Add(reading);
            previousOdometer = fill.Odometer;
        }
    }

    private static Driver NewDriver(string name, string licenseNumber, DateTime licenseExpiry, string category) =>
        Ok(
            Driver.Hire(
                name,
                Ok(DriverLicense.Create(licenseNumber, licenseExpiry, category), "driver license"),
                AlwaysUniqueDriverChecker.Instance),
            $"driver {name}");

    private static Shift NewShift(Driver driver, DateTime start, DateTime end) =>
        Ok(
            Shift.Create(driver.Id, start, end),
            $"shift for driver {driver.FullName}");

    private static ShipmentAggregate NewShipment(
        Guid customerId,
        string trackingNumber,
        ShipmentPriority priority,
        string recipientName,
        string recipientPhone,
        string street,
        string city,
        string state,
        string zipCode,
        string country,
        params PackageSpec[] packages)
    {
        var address = Ok(
            DeliveryAddress.Create(street, city, state, zipCode, country),
            "shipment delivery address");

        var shipment = Ok(
            ShipmentAggregate.Create(
                senderId: "demo-customer",
                destinationAddress: address,
                trackingNumber: trackingNumber,
                priority: priority,
                recipientName: recipientName,
                recipientPhone: recipientPhone,
                ownerUserId: customerId),
            $"shipment {trackingNumber}");

        foreach (var package in packages)
        {
            Ok(
                shipment.AddPackage(
                    package.Description,
                    Weight.InKilograms(package.WeightKg),
                    Dimensions.InCentimeters(package.Length, package.Width, package.Height),
                    contentCategory: package.Category,
                    isFragile: package.Fragile,
                    requiresRefrigeration: package.Refrigerated,
                    declaredValue: package.DeclaredValue),
                $"package on {trackingNumber}");
        }

        return shipment;
    }

    private static Invoice NewInvoice(Guid customerId, Guid shipmentId, params (string Description, decimal Price, int Quantity)[] lines)
    {
        var invoice = Ok(Invoice.Create(shipmentId, customerId), "invoice");

        foreach (var line in lines)
        {
            Ok(
                invoice.AddItem(line.Description, line.Price, line.Quantity),
                $"invoice line {line.Description}");
        }

        return invoice;
    }

    // ─────────────────────────── Helpers ───────────────────────────

    private static T Ok<T>(Result<T> result, string step)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException(
                $"Demo data step '{step}' failed: {result.Error.Code} - {result.Error.Message}");
        }

        return result.Value;
    }

    private static void Ok(Result result, string step)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException(
                $"Demo data step '{step}' failed: {result.Error.Code} - {result.Error.Message}");
        }
    }

    private static void SilenceEvents(
        IReadOnlyCollection<WarehouseAggregate> warehouses,
        IReadOnlyCollection<InventoryItem> items,
        IReadOnlyCollection<VehicleAggregate> vehicles,
        IReadOnlyCollection<Driver> drivers,
        IReadOnlyCollection<Shift> shifts,
        IReadOnlyCollection<ShipmentAggregate> shipments,
        IReadOnlyCollection<Invoice> invoices,
        IReadOnlyCollection<Payment> payments,
        IReadOnlyCollection<InsuranceClaim> claims)
    {
        foreach (var aggregate in warehouses.Cast<IAggregateRoot>())
            aggregate.ClearDomainEvents();
        foreach (var aggregate in items.Cast<IAggregateRoot>())
            aggregate.ClearDomainEvents();
        foreach (var aggregate in vehicles.Cast<IAggregateRoot>())
            aggregate.ClearDomainEvents();
        foreach (var aggregate in drivers.Cast<IAggregateRoot>())
            aggregate.ClearDomainEvents();
        foreach (var aggregate in shifts.Cast<IAggregateRoot>())
            aggregate.ClearDomainEvents();
        foreach (var aggregate in shipments.Cast<IAggregateRoot>())
            aggregate.ClearDomainEvents();
        foreach (var aggregate in invoices.Cast<IAggregateRoot>())
            aggregate.ClearDomainEvents();
        foreach (var aggregate in payments.Cast<IAggregateRoot>())
            aggregate.ClearDomainEvents();
        foreach (var aggregate in claims.Cast<IAggregateRoot>())
            aggregate.ClearDomainEvents();
    }

    private sealed record PackageSpec(
        string Description,
        decimal WeightKg,
        decimal Length,
        decimal Width,
        decimal Height,
        bool Fragile = false,
        bool Refrigerated = false,
        decimal DeclaredValue = 0,
        string Category = "General");

    private sealed record DemoDataset(
        IReadOnlyList<WarehouseAggregate> Warehouses,
        IReadOnlyList<InventoryItem> InventoryItems,
        IReadOnlyList<InventoryMovement> InventoryMovements,
        IReadOnlyList<VehicleAggregate> Vehicles,
        IReadOnlyList<VehicleFuelReading> FuelReadings,
        IReadOnlyList<Driver> Drivers,
        IReadOnlyList<Shift> Shifts,
        IReadOnlyList<ShipmentAggregate> Shipments,
        IReadOnlyList<Invoice> Invoices,
        IReadOnlyList<Payment> Payments,
        IReadOnlyList<InsuranceClaim> Claims);

    private sealed class AlwaysUniqueVehicleChecker : IVehicleUniquenessChecker
    {
        public static readonly AlwaysUniqueVehicleChecker Instance = new();

        public bool IsPlateUnique(VehiclePlateNumber plate) => true;
    }

    private sealed class AlwaysUniqueDriverChecker : IDriverUniquenessChecker
    {
        public static readonly AlwaysUniqueDriverChecker Instance = new();

        public bool IsLicenseNumberUnique(DriverLicense license, DriverId? excludingDriverId = null) => true;
    }
}
