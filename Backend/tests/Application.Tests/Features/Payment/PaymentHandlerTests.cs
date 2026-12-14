using Application.Payments.Commands.ProcessPayment;
using Application.Payments.Commands.RefundPayment;
using Application.Payments.EventHandlers;
using Application.Tests.Fakes;
using Domain.Invoices;
using Domain.Invoices.Enums;
using Domain.Invoices.ValueObjects;
using Domain.Payments;
using Domain.Payments.Enums;
using Domain.Payments.Errors;
using Domain.Payments.Events;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace Application.Tests.Features.Payments;

/// <summary>
/// Handler-level tests for the Payments module: invoice-state gating, method
/// validation, gateway failure propagation, tracked refunds and the
/// payment-to-invoice event handler.
/// </summary>
public class PaymentHandlerTests
{
    private readonly FakePaymentRepository _paymentRepo = new();
    private readonly FakeInvoiceRepository _invoiceRepo = new();
    private readonly FakeUnitOfWork _uow = new();

    private static Invoice IssuedInvoice(decimal price = 100)
    {
        var invoice = Invoice.Create().Value;
        invoice.AddItem("Item", price, 1);
        invoice.Issue();
        return invoice;
    }

    private static ProcessPaymentCommand CashCommand(Guid invoiceId, decimal amount = 100)
        => new(invoiceId, amount, "Cash", null, null);

    // ───────────────────────── Process ─────────────────────────

    [Fact]
    public async Task Process_Valid_Should_AddProcessedPayment()
    {
        var invoice = IssuedInvoice();
        _invoiceRepo.Seed(invoice);
        var gateway = new FakePaymentGateway();
        var handler = new ProcessPaymentHandler(_paymentRepo, _invoiceRepo, gateway, _uow);

        var result = await handler.Handle(
            CashCommand(invoice.Id.Id), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        gateway.Calls.Should().Be(1);
        _paymentRepo.Added.Should().ContainSingle();
        _paymentRepo.Added[0].Status.Should().Be(PaymentStatus.Processed);
        _paymentRepo.Added[0].InvoiceId.Should().Be(invoice.Id);
        _uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Process_MissingInvoice_Should_ReturnNotFound()
    {
        var gateway = new FakePaymentGateway();
        var handler = new ProcessPaymentHandler(_paymentRepo, _invoiceRepo, gateway, _uow);

        var result = await handler.Handle(
            CashCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvoiceErrors.NotFound);
        gateway.Calls.Should().Be(0);
        _paymentRepo.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task Process_DraftInvoice_Should_RejectNotIssued()
    {
        var invoice = Invoice.Create().Value;
        _invoiceRepo.Seed(invoice);
        var gateway = new FakePaymentGateway();
        var handler = new ProcessPaymentHandler(_paymentRepo, _invoiceRepo, gateway, _uow);

        var result = await handler.Handle(
            CashCommand(invoice.Id.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvoiceErrors.NotIssued);
        gateway.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Process_PaidInvoice_Should_RejectPaid()
    {
        var invoice = IssuedInvoice();
        invoice.Pay();
        _invoiceRepo.Seed(invoice);
        var gateway = new FakePaymentGateway();
        var handler = new ProcessPaymentHandler(_paymentRepo, _invoiceRepo, gateway, _uow);

        var result = await handler.Handle(
            CashCommand(invoice.Id.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(InvoiceErrors.Paid);
        gateway.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Process_AmountThatDiffersFromInvoice_Should_RejectBeforeGateway()
    {
        var invoice = IssuedInvoice();
        _invoiceRepo.Seed(invoice);
        var gateway = new FakePaymentGateway();
        var handler = new ProcessPaymentHandler(_paymentRepo, _invoiceRepo, gateway, _uow);

        var result = await handler.Handle(CashCommand(invoice.Id.Id, 99m), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(PaymentErrors.AmountDoesNotMatchInvoice);
        gateway.Calls.Should().Be(0);
        _paymentRepo.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task Process_GatewayFailure_Should_PersistFailedPayment_AndReturnFailure()
    {
        var invoice = IssuedInvoice();
        _invoiceRepo.Seed(invoice);
        var gateway = new FakePaymentGateway(
            new PaymentGatewayResult(false, "TXN-FAIL", "Insufficient funds"));
        var handler = new ProcessPaymentHandler(_paymentRepo, _invoiceRepo, gateway, _uow);

        var result = await handler.Handle(
            CashCommand(invoice.Id.Id), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(PaymentErrors.Failed.Code);
        _paymentRepo.Added.Should().ContainSingle();
        _paymentRepo.Added[0].Status.Should().Be(PaymentStatus.Failed);
        _paymentRepo.Added[0].Transaction!.FailureReason.Should().Be("Insufficient funds");
        _uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Process_InvalidMethod_Should_FailBeforeGateway()
    {
        var invoice = IssuedInvoice();
        _invoiceRepo.Seed(invoice);
        var gateway = new FakePaymentGateway();
        var handler = new ProcessPaymentHandler(_paymentRepo, _invoiceRepo, gateway, _uow);

        var result = await handler.Handle(
            new ProcessPaymentCommand(invoice.Id.Id, 100, "PayPal", null, null),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(PaymentErrors.InvalidMethod);
        gateway.Calls.Should().Be(0);
        _paymentRepo.Added.Should().BeEmpty();
    }

    [Fact]
    public async Task Process_CreditCardWithoutProvider_Should_Fail()
    {
        var invoice = IssuedInvoice();
        _invoiceRepo.Seed(invoice);
        var gateway = new FakePaymentGateway();
        var handler = new ProcessPaymentHandler(_paymentRepo, _invoiceRepo, gateway, _uow);

        var result = await handler.Handle(
            new ProcessPaymentCommand(invoice.Id.Id, 100, "CreditCard", null, "1234"),
            CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(PaymentErrors.ProviderRequired);
        gateway.Calls.Should().Be(0);
    }

    // ───────────────────────── Refund ─────────────────────────

    [Fact]
    public async Task Refund_ProcessedPayment_Should_UseTrackedRead_AndPersist()
    {
        var payment = Payment.Create(
            new InvoiceId(Guid.NewGuid()), 100, PaymentMethod.Cash().Value).Value;
        payment.Process("TXN-1");
        _paymentRepo.Seed(payment);
        var handler = new RefundPaymentCommandHandler(_paymentRepo, _uow);

        var result = await handler.Handle(
            new RefundPaymentCommand(payment.Id.Value), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _paymentRepo.TrackedLookups.Should().Be(1);
        _paymentRepo.Updated.Should().ContainSingle();
        payment.Status.Should().Be(PaymentStatus.Refunded);
        _uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task Refund_PendingPayment_Should_PropagateCannotRefund()
    {
        var payment = Payment.Create(
            new InvoiceId(Guid.NewGuid()), 100, PaymentMethod.Cash().Value).Value;
        _paymentRepo.Seed(payment);
        var handler = new RefundPaymentCommandHandler(_paymentRepo, _uow);

        var result = await handler.Handle(
            new RefundPaymentCommand(payment.Id.Value), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(PaymentErrors.CannotRefundUnprocessed);
        payment.Status.Should().Be(PaymentStatus.Pending);
        _uow.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Refund_StripePayment_Should_RejectUntilProviderRefundIsIntegrated()
    {
        var method = PaymentMethod.Create("Online", "Stripe").Value;
        var payment = Payment.Create(new InvoiceId(Guid.NewGuid()), 100m, method).Value;
        payment.Process("pi_test_refund");
        _paymentRepo.Seed(payment);
        var handler = new RefundPaymentCommandHandler(_paymentRepo, _uow);

        var result = await handler.Handle(new RefundPaymentCommand(payment.Id.Value), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(PaymentErrors.ProviderRefundUnavailable);
        payment.Status.Should().Be(PaymentStatus.Processed);
        _uow.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task Refund_MissingPayment_Should_ReturnNotFound()
    {
        var handler = new RefundPaymentCommandHandler(_paymentRepo, _uow);

        var result = await handler.Handle(
            new RefundPaymentCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Be(PaymentErrors.NotFound);
    }

    // ───────────────────────── Event handler ─────────────────────────

    [Fact]
    public async Task PaymentProcessed_Should_MarkIssuedInvoiceAsPaid()
    {
        var invoice = IssuedInvoice();
        _invoiceRepo.Seed(invoice);
        var handler = new PaymentProcessedEventHandler(
            _invoiceRepo, _uow, NullLogger<PaymentProcessedEventHandler>.Instance);

        await handler.Handle(
            new PaymentProcessedEvent(
                new Domain.Payments.ValueObjects.PaymentId(Guid.NewGuid()),
                invoice.Id,
                100),
            CancellationToken.None);

        invoice.Status.Should().Be(InvoiceStatus.Paid);
        _uow.SaveCount.Should().Be(1);
    }

    [Fact]
    public async Task PaymentProcessed_UnknownInvoice_Should_NotThrow()
    {
        var handler = new PaymentProcessedEventHandler(
            _invoiceRepo, _uow, NullLogger<PaymentProcessedEventHandler>.Instance);

        var act = () => handler.Handle(
            new PaymentProcessedEvent(
                new Domain.Payments.ValueObjects.PaymentId(Guid.NewGuid()),
                new InvoiceId(Guid.NewGuid()),
                100),
            CancellationToken.None);

        await act.Should().NotThrowAsync();
        _uow.SaveCount.Should().Be(0);
    }

    [Fact]
    public async Task PaymentProcessed_AlreadyPaidInvoice_Should_NotThrow()
    {
        var invoice = IssuedInvoice();
        invoice.Pay();
        _invoiceRepo.Seed(invoice);
        var handler = new PaymentProcessedEventHandler(
            _invoiceRepo, _uow, NullLogger<PaymentProcessedEventHandler>.Instance);

        var act = () => handler.Handle(
            new PaymentProcessedEvent(
                new Domain.Payments.ValueObjects.PaymentId(Guid.NewGuid()),
                invoice.Id,
                100),
            CancellationToken.None);

        await act.Should().NotThrowAsync();
        invoice.Status.Should().Be(InvoiceStatus.Paid);
        _uow.SaveCount.Should().Be(0);
    }
}
