using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Application.Features.Users;
using FluentAssertions;
using Infrastructure.Persistence.Data;
using Infrastructure.Persistence.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace API.Tests.Integration;

public sealed class CustomerOwnershipTests
{
    [Fact]
    public async Task Customers_can_only_read_and_claim_their_own_shipments()
    {
        await using var factory = new ApiFactory();
        var firstCustomer = await factory.LoginCustomerAsync();
        var secondCustomer = await factory.LoginOtherCustomerAsync();

        var firstShipment = await CreateShipmentAsync(firstCustomer.Client, "OWN-CUSTOMER-001");
        var secondShipment = await CreateShipmentAsync(secondCustomer.Client, "OWN-CUSTOMER-002");
        var firstClaim = await SubmitClaimAsync(firstCustomer.Client, firstShipment);
        var secondClaim = await SubmitClaimAsync(secondCustomer.Client, secondShipment);

        using var firstShipments = JsonDocument.Parse(await (await firstCustomer.Client.GetAsync("/api/shipments?pageNumber=1&pageSize=50")).Content.ReadAsStringAsync());
        firstShipments.RootElement.GetProperty("totalCount").GetInt32().Should().Be(1);
        firstShipments.RootElement.GetProperty("items")[0].GetProperty("id").GetString().Should().Be(firstShipment.ToString());

        (await firstCustomer.Client.GetAsync($"/api/shipments/{secondShipment}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firstCustomer.Client.PostAsJsonAsync($"/api/shipments/{secondShipment}/packages", new
        {
            description = "Unauthorized package mutation",
            weightValue = 1m,
            weightUnit = 0,
            length = 10m,
            width = 10m,
            height = 10m,
            dimensionUnit = 0,
        })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firstCustomer.Client.PatchAsJsonAsync($"/api/shipments/{secondShipment}/address", new
        {
            street = "Changed by another customer", city = "Cairo", state = "Cairo",
            zipCode = "11511", country = "Egypt",
        })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firstCustomer.Client.PostAsJsonAsync($"/api/shipments/{secondShipment}/cancel", new
        {
            reason = "Unauthorized cancellation", cancelledBy = "forged actor",
        })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firstCustomer.Client.DeleteAsync(
            $"/api/shipments/{secondShipment}/packages/{Guid.NewGuid()}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firstCustomer.Client.GetAsync($"/api/claims/{firstClaim}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await firstCustomer.Client.GetAsync($"/api/claims/{secondClaim}")).StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var firstClaims = JsonDocument.Parse(await (await firstCustomer.Client.GetAsync("/api/claims?status=Submitted")).Content.ReadAsStringAsync());
        firstClaims.RootElement.GetProperty("totalCount").GetInt32().Should().Be(1);
        firstClaims.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid().Should().Be(firstClaim);

        var crossOwnerClaim = await firstCustomer.Client.PostAsJsonAsync("/api/claims/submit", new
        {
            shipmentId = secondShipment,
            customerId = Guid.NewGuid(),
            amount = 99m,
            currency = "USD",
            description = "Attempt to claim another customer's shipment",
            documentFileName = (string?)null,
            documentFileUrl = (string?)null,
            documentContentType = (string?)null,
            documentFileSizeBytes = (long?)null
        });
        crossOwnerClaim.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Customers_can_only_read_issued_invoices_and_payments_for_their_shipments()
    {
        await using var factory = new ApiFactory();
        var firstCustomer = await factory.LoginCustomerAsync();
        var secondCustomer = await factory.LoginOtherCustomerAsync();
        var firstShipment = await CreateShipmentAsync(firstCustomer.Client, "OWN-FINANCE-001");
        var secondShipment = await CreateShipmentAsync(secondCustomer.Client, "OWN-FINANCE-002");
        var admin = await factory.LoginAsync();

        var firstInvoice = await CreateIssuedInvoiceAsync(admin.Client, firstShipment);
        var secondInvoice = await CreateIssuedInvoiceAsync(admin.Client, secondShipment);
        var draftInvoice = await CreateInvoiceAsync(admin.Client, firstShipment);
        var firstPayment = await ProcessPaymentAsync(admin.Client, firstInvoice);
        var secondPayment = await ProcessPaymentAsync(admin.Client, secondInvoice);

        using var invoices = JsonDocument.Parse(await (await firstCustomer.Client.GetAsync("/api/invoices?pageNumber=1&pageSize=50")).Content.ReadAsStringAsync());
        invoices.RootElement.GetProperty("totalCount").GetInt32().Should().Be(1);
        invoices.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid().Should().Be(firstInvoice);
        (await firstCustomer.Client.GetAsync($"/api/invoices/{draftInvoice}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firstCustomer.Client.GetAsync($"/api/invoices/{secondInvoice}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firstCustomer.Client.PostAsync($"/api/payments/invoices/{secondInvoice}/checkout", content: null))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firstCustomer.Client.GetAsync($"/api/invoices/{firstInvoice}")).StatusCode.Should().Be(HttpStatusCode.OK);

        using var payments = JsonDocument.Parse(await (await firstCustomer.Client.GetAsync("/api/payments/history?pageNumber=1&pageSize=50")).Content.ReadAsStringAsync());
        payments.RootElement.GetProperty("totalCount").GetInt32().Should().Be(1);
        payments.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid().Should().Be(firstPayment);
        (await firstCustomer.Client.GetAsync($"/api/payments/{secondPayment}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await firstCustomer.Client.GetAsync($"/api/payments/{firstPayment}")).StatusCode.Should().Be(HttpStatusCode.OK);

        var forbiddenInvoiceCreate = await firstCustomer.Client.PostAsJsonAsync("/api/invoices", new { shipmentId = firstShipment });
        forbiddenInvoiceCreate.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var forbiddenPaymentCreate = await firstCustomer.Client.PostAsJsonAsync("/api/payments/process", new
        {
            invoiceId = firstInvoice,
            amount = 10m,
            paymentMethodType = "BankTransfer",
            provider = (string?)null,
            last4Digits = (string?)null
        });
        forbiddenPaymentCreate.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Customer_cannot_access_staff_operations_or_financial_controls()
    {
        await using var factory = new ApiFactory();
        var customer = await factory.LoginCustomerAsync();

        (await customer.Client.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.GetAsync("/api/dashboard/summary")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.GetAsync("/api/vehicles")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.GetAsync("/api/drivers")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.GetAsync("/api/shifts")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.GetAsync("/api/warehouses")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.GetAsync("/api/inventory")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.GetAsync("/api/ai/maintenance-forecast")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.GetAsync("/api/claims/pending")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.PutAsJsonAsync($"/api/claims/{Guid.NewGuid()}/start-review", new { }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.PutAsJsonAsync($"/api/claims/{Guid.NewGuid()}/approve", new
            { approvedAmount = 1m, currency = "USD" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.PutAsJsonAsync($"/api/claims/{Guid.NewGuid()}/reject", new
            { reason = "test" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.PutAsync($"/api/payments/{Guid.NewGuid()}/refund", content: null))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.PostAsync($"/api/invoices/{Guid.NewGuid()}/pay", content: null))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Dispatcher_can_use_operations_but_not_admin_or_financial_controls()
    {
        await using var factory = new ApiFactory();
        var dispatcher = await factory.LoginDispatcherAsync();

        (await dispatcher.Client.GetAsync("/api/dashboard/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await dispatcher.Client.GetAsync("/api/vehicles")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await dispatcher.Client.GetAsync("/api/admin/users")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await dispatcher.Client.PostAsJsonAsync("/api/payments/process", new { invoiceId = Guid.NewGuid() }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await dispatcher.Client.PostAsync($"/api/invoices/{Guid.NewGuid()}/pay", content: null))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await dispatcher.Client.PutAsJsonAsync($"/api/claims/{Guid.NewGuid()}/approve", new
            { approvedAmount = 1m, currency = "USD" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Audit_trail_is_paged_filterable_and_admin_only()
    {
        await using var factory = new ApiFactory();
        var admin = await factory.LoginAsync();
        var dispatcher = await factory.LoginDispatcherAsync();
        var customer = await factory.LoginCustomerAsync();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AuditLogs.AddRange(
                AuditLog.Create(Guid.NewGuid(), "Invoice.Issued", "Invoice", Guid.Parse("11111111-1111-1111-1111-111111111111"), "127.0.0.1", true),
                AuditLog.Create(Guid.NewGuid(), "Claim.Rejected", "Claim", Guid.Parse("22222222-2222-2222-2222-222222222222"), "127.0.0.2", false, "Missing evidence"));
            await db.SaveChangesAsync();
        }

        using var all = JsonDocument.Parse(await (await admin.Client.GetAsync("/api/admin/audit-logs?pageNumber=1&pageSize=1"))
            .Content.ReadAsStringAsync());
        all.RootElement.GetProperty("totalCount").GetInt32().Should().BeGreaterThanOrEqualTo(2);
        all.RootElement.GetProperty("items").GetArrayLength().Should().Be(1);

        using var filtered = JsonDocument.Parse(await (await admin.Client.GetAsync(
            "/api/admin/audit-logs?action=Invoice.Issued&succeeded=true"))
            .Content.ReadAsStringAsync());
        filtered.RootElement.GetProperty("totalCount").GetInt32().Should().Be(1);
        filtered.RootElement.GetProperty("items")[0].GetProperty("entityType").GetString().Should().Be("Invoice");

        (await admin.Client.GetAsync("/api/admin/audit-logs?fromUtc=2030-01-01T00:00:00Z&toUtc=2020-01-01T00:00:00Z"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await dispatcher.Client.GetAsync("/api/admin/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await customer.Client.GetAsync("/api/admin/audit-logs")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Successful_claim_and_financial_decisions_are_audited_with_actor()
    {
        await using var factory = new ApiFactory();
        var customer = await factory.LoginCustomerAsync();
        var admin = await factory.LoginAsync();
        var shipmentId = await CreateShipmentAsync(customer.Client, "AUDIT-CLAIM-001");
        var claimId = await SubmitClaimAsync(customer.Client, shipmentId);
        var invoiceId = await CreateIssuedInvoiceAsync(admin.Client, shipmentId);
        await ProcessPaymentAsync(admin.Client, invoiceId);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var records = db.AuditLogs.ToList();
        records.Should().Contain(entry => entry.Action == AuditActions.ClaimSubmitted
            && entry.ActorId != Guid.Empty && entry.EntityId == claimId);
        records.Should().Contain(entry => entry.Action == AuditActions.InvoiceIssued
            && entry.ActorId != Guid.Empty && entry.EntityId == invoiceId);
        records.Should().Contain(entry => entry.Action == AuditActions.PaymentProcessed
            && entry.ActorId != Guid.Empty);
    }

    private static async Task<Guid> CreateShipmentAsync(HttpClient client, string trackingNumber)
    {
        var response = await client.PostAsJsonAsync("/api/shipments", new
        {
            senderId = "client-value-is-overridden",
            street = "1 Test Street",
            city = "Cairo",
            state = "Cairo",
            zipCode = "11511",
            country = "Egypt",
            apartmentUnit = (string?)null,
            trackingNumber = "client-value-is-overridden",
            priority = 0,
            recipientName = trackingNumber,
            recipientPhone = "+201000000000",
            specialInstructions = (string?)null,
            pickupStreet = "2 Pickup Street",
            pickupCity = "Cairo",
            pickupState = "Cairo",
            pickupZipCode = "11512",
            pickupCountry = "Egypt",
            pickupApartmentUnit = (string?)null
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetGuid();
    }

    private static async Task<Guid> SubmitClaimAsync(HttpClient client, Guid shipmentId)
    {
        var response = await client.PostAsJsonAsync("/api/claims/submit", new
        {
            shipmentId,
            customerId = Guid.NewGuid(), // The API must take ownership from the authenticated customer.
            amount = 99m,
            currency = "USD",
            description = "Integration test claim",
            documentFileName = (string?)null,
            documentFileUrl = (string?)null,
            documentContentType = (string?)null,
            documentFileSizeBytes = (long?)null
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateInvoiceAsync(HttpClient client, Guid shipmentId)
    {
        var response = await client.PostAsJsonAsync("/api/invoices", new { shipmentId });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateIssuedInvoiceAsync(HttpClient client, Guid shipmentId)
    {
        var id = await CreateInvoiceAsync(client, shipmentId);
        var addItem = await client.PostAsJsonAsync($"/api/invoices/{id}/add-item", new
        {
            description = "Shipment freight",
            price = 10m,
            quantity = 1
        });
        addItem.StatusCode.Should().Be(HttpStatusCode.OK, await addItem.Content.ReadAsStringAsync());

        var issue = await client.PostAsync($"/api/invoices/{id}/issue", content: null);
        issue.StatusCode.Should().Be(HttpStatusCode.OK, await issue.Content.ReadAsStringAsync());
        return id;
    }

    private static async Task<Guid> ProcessPaymentAsync(HttpClient client, Guid invoiceId)
    {
        var response = await client.PostAsJsonAsync("/api/payments/process", new
        {
            invoiceId,
            amount = 10m,
            paymentMethodType = "BankTransfer",
            provider = (string?)null,
            last4Digits = (string?)null
        });
        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var payload = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return payload.RootElement.GetProperty("id").GetGuid();
    }
}
