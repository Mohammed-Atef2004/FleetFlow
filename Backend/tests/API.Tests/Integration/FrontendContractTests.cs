using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace API.Tests.Integration;

/// <summary>
/// Exercises the exact HTTP endpoints, verbs, query strings, and JSON payloads
/// sent by the Angular frontend services against the real ASP.NET Core host.
/// </summary>
public sealed class FrontendContractTests
{
    [Fact]
    public async Task All_frontend_resource_flows_integrate_with_backend_endpoints()
    {
        await using var factory = new ApiFactory();
        var login = await factory.LoginAsync();
        var client = login.Client;
        await factory.LoginCustomerAsync();

        // 1. Admin users & Profile & Security
        var usersResp = await client.GetAsync("/api/admin/users?pageNumber=1&pageSize=20");
        usersResp.StatusCode.Should().Be(HttpStatusCode.OK);
        using var usersDoc = JsonDocument.Parse(await usersResp.Content.ReadAsStringAsync());
        var adminUserId = usersDoc.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid();
        var customerUserId = usersDoc.RootElement.GetProperty("items")
            .EnumerateArray()
            .Single(user => user.GetProperty("role").GetString() == "Customer")
            .GetProperty("id")
            .GetGuid();

        (await client.PostAsJsonAsync($"/api/admin/users/{customerUserId}/unlock", new { }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await client.PutAsJsonAsync("/api/profile/change-name", new { firstName = "Fleet", lastName = "Admin" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await client.GetAsync("/api/security/setup-2fa"))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // 2. Drivers & Shifts
        var hireResp = await client.PostAsJsonAsync("/api/drivers", new
        {
            fullName = "Omar Adel",
            licenseNumber = "EG-DRV-9001",
            expiryDate = DateTime.UtcNow.AddYears(2),
            category = "Heavy"
        });
        hireResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var driverId = await hireResp.Content.ReadFromJsonAsync<Guid>();

        (await client.GetAsync("/api/drivers?pageNumber=1&pageSize=20")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/drivers/{driverId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PutAsJsonAsync($"/api/drivers/{driverId}/name", new { fullName = "Omar Adel Updated" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/drivers/{driverId}/ratings", new { rating = 4.8 }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var shiftStart = DateTime.UtcNow.AddMinutes(30);
        var shiftResp = await client.PostAsJsonAsync("/api/shifts", new
        {
            driverId,
            start = shiftStart,
            end = shiftStart.AddHours(8)
        });
        shiftResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var shiftId = await shiftResp.Content.ReadFromJsonAsync<Guid>();

        (await client.GetAsync($"/api/shifts?driverId={driverId}&status=0&pageNumber=1&pageSize=20"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/shifts/{shiftId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/shifts/{shiftId}/start", new { })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/shifts/{shiftId}/complete", new { })).StatusCode.Should().Be(HttpStatusCode.OK);

        // 3. Vehicles & Maintenance & Fuel
        var vehResp = await client.PostAsJsonAsync("/api/vehicles", new
        {
            plateNumber = "CAI-2026",
            model = "Volvo FH16",
            year = 2025,
            engineType = "Diesel"
        });
        vehResp.StatusCode.Should().Be(HttpStatusCode.OK);
        using var vehDoc = JsonDocument.Parse(await vehResp.Content.ReadAsStringAsync());
        var vehicleId = vehDoc.RootElement.GetProperty("value").GetGuid();

        (await client.GetAsync("/api/vehicles?pageNumber=1&pageSize=20&status=Available"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/vehicles/{vehicleId}/fuel", new { liters = 60m, odometerReading = 12000m }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/vehicles/{vehicleId}/maintenance", new
        {
            scheduledDate = DateTime.UtcNow.AddDays(5),
            description = "Routine inspection"
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        var vehDetailsResp = await client.GetAsync($"/api/vehicles/{vehicleId}");
        vehDetailsResp.StatusCode.Should().Be(HttpStatusCode.OK);
        using var vehDetailsDoc = JsonDocument.Parse(await vehDetailsResp.Content.ReadAsStringAsync());
        var scheduleId = vehDetailsDoc.RootElement.GetProperty("maintenanceSchedules")[0].GetProperty("id").GetGuid();

        (await client.PatchAsJsonAsync($"/api/vehicles/{vehicleId}/maintenance/{scheduleId}", new
        {
            newDate = DateTime.UtcNow.AddDays(6)
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/vehicles/{vehicleId}/maintenance/{scheduleId}/complete", new
        {
            remarks = "Completed cleanly"
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Warehouses & Inventory
        var whResp = await client.PostAsJsonAsync("/api/warehouses", new
        {
            name = "Cairo Hub",
            street = "10 Industrial Rd",
            city = "Cairo",
            country = "Egypt",
            zipCode = "11511"
        });
        whResp.StatusCode.Should().Be(HttpStatusCode.Created);
        using var whDoc = JsonDocument.Parse(await whResp.Content.ReadAsStringAsync());
        var warehouseId = whDoc.RootElement.GetProperty("warehouseId").GetGuid();

        var locResp = await client.PostAsJsonAsync($"/api/warehouses/{warehouseId}/storage-locations", new
        {
            name = "Zone-A1",
            maxSlots = 10
        });
        locResp.StatusCode.Should().Be(HttpStatusCode.Created);
        using var locDoc = JsonDocument.Parse(await locResp.Content.ReadAsStringAsync());
        var locationId = locDoc.RootElement.GetProperty("storageLocationId").GetGuid();

        var invResp = await client.PostAsJsonAsync("/api/inventory", new
        {
            sku = "SKU-E2E-1",
            name = "Hydraulic Filter",
            description = "Heavy duty",
            initialQuantity = 25,
            reorderThreshold = 5,
            weightValue = 2.5m,
            weightUnit = "Kg"
        });
        invResp.StatusCode.Should().Be(HttpStatusCode.Created);
        using var invDoc = JsonDocument.Parse(await invResp.Content.ReadAsStringAsync());
        var itemId = invDoc.RootElement.GetProperty("inventoryItemId").GetGuid();

        (await client.GetAsync($"/api/inventory/{itemId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/inventory/{itemId}/stock/add", new { units = 5 }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PatchAsJsonAsync($"/api/inventory/{itemId}/reorder-threshold", new { newThreshold = 8 }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PatchAsJsonAsync($"/api/inventory/{itemId}/weight", new { weightValue = 3.0m, weightUnit = "Kg" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PostAsJsonAsync(
            $"/api/warehouses/{warehouseId}/storage-locations/{locationId}/items/{itemId}", new { }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/warehouses/{warehouseId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 5. Shipments lifecycle
        var shpResp = await client.PostAsJsonAsync("/api/shipments", new
        {
            senderId = adminUserId.ToString(),
            street = "1 Corniche",
            city = "Alexandria",
            state = "Alex",
            zipCode = "21500",
            country = "Egypt",
            apartmentUnit = (string?)null,
            trackingNumber = "SLF-900001",
            priority = 1,
            recipientName = "Mona",
            recipientPhone = "+201001234567",
            specialInstructions = "Handle with care"
        });
        shpResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var shipmentId = await shpResp.Content.ReadFromJsonAsync<Guid>();

        (await client.PostAsJsonAsync($"/api/shipments/{shipmentId}/packages", new
        {
            description = "Spare parts",
            weightValue = 4m,
            weightUnit = 0,
            length = 30m,
            width = 20m,
            height = 15m,
            dimensionUnit = 0,
            category = "Auto",
            isFragile = false,
            requiresRefrigeration = false,
            declaredValue = 250m,
            currency = "USD"
        })).StatusCode.Should().Be(HttpStatusCode.Created);

        (await client.GetAsync($"/api/shipments/{shipmentId}/packages")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/shipments/{shipmentId}/assign-carrier", new
        {
            carrierName = "Nile Express",
            estimatedDeliveryDate = DateTime.UtcNow.AddDays(3)
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/shipments/{shipmentId}/dispatch", new { }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/shipments/{shipmentId}/route-points", new
        {
            location = "Tanta Hub",
            description = "In transit",
            arrivedAt = DateTime.UtcNow,
            type = 1
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/shipments/{shipmentId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 6. Invoices & Payments
        var invoiceResp = await client.PostAsJsonAsync("/api/invoices", new { shipmentId });
        invoiceResp.StatusCode.Should().Be(HttpStatusCode.Created);
        using var invoiceDoc = JsonDocument.Parse(await invoiceResp.Content.ReadAsStringAsync());
        var invoiceId = invoiceDoc.RootElement.GetProperty("id").GetGuid();

        (await client.PostAsJsonAsync($"/api/invoices/{invoiceId}/add-item", new
        {
            description = "Freight delivery",
            price = 300m,
            quantity = 1
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync($"/api/invoices/{invoiceId}/issue", new { }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/invoices/{invoiceId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        var payResp = await client.PostAsJsonAsync("/api/payments/process", new
        {
            invoiceId,
            amount = 300m,
            paymentMethodType = "CreditCard",
            provider = "Visa",
            last4Digits = "4242"
        });
        payResp.StatusCode.Should().Be(HttpStatusCode.Created);
        using var payDoc = JsonDocument.Parse(await payResp.Content.ReadAsStringAsync());
        var paymentId = payDoc.RootElement.GetProperty("id").GetGuid();

        (await client.GetAsync($"/api/payments/history?invoiceId={invoiceId}&pageNumber=1&pageSize=20"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/payments/{paymentId}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PutAsJsonAsync($"/api/payments/{paymentId}/refund", new { }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        // 7. Insurance Claims
        var claimResp = await client.PostAsJsonAsync("/api/claims/submit", new
        {
            shipmentId,
            customerId = adminUserId,
            amount = 150m,
            currency = "USD",
            description = "Outer carton dented",
            documentFileName = (string?)null,
            documentFileUrl = (string?)null,
            documentContentType = (string?)null,
            documentFileSizeBytes = (long?)null
        });
        claimResp.StatusCode.Should().Be(HttpStatusCode.Created);
        using var claimDoc = JsonDocument.Parse(await claimResp.Content.ReadAsStringAsync());
        var claimId = claimDoc.RootElement.GetProperty("id").GetGuid();

        (await client.GetAsync("/api/claims/pending?pageNumber=1&pageSize=20")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PutAsJsonAsync($"/api/claims/{claimId}/start-review", new { }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"/api/claims/{claimId}/approve", new { approvedAmount = 120m, currency = "USD" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.PutAsJsonAsync($"/api/claims/{claimId}/process-payment", new { }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.GetAsync($"/api/claims/{claimId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        // 8. Dashboard & AI Analytics
        (await client.GetAsync("/api/dashboard/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/ai/maintenance-forecast")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/ai/fuel-anomalies?lookbackDays=90")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/ai/inventory/demand-forecast?lookbackDays=90&horizonDays=30"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/ai/shipments/{shipmentId}/eta")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/ai/claims/{claimId}/risk")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync("/api/ai/assistant", new { question = "Fleet status summary?" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
