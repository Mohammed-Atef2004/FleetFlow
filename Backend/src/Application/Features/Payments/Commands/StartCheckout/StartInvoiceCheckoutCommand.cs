using Application.Common.Payments;
using Domain.Invoices;
using Domain.Invoices.Enums;
using Domain.Invoices.ValueObjects;
using Domain.Payments;

namespace Application.Features.Payments.Commands.StartCheckout;

public sealed record StartInvoiceCheckoutCommand(Guid InvoiceId, Guid CustomerId)
    : IRequest<Result<CheckoutSessionResponse>>;

public sealed record CheckoutSessionResponse(Guid PaymentId, string CheckoutUrl);

public sealed class StartInvoiceCheckoutCommandHandler
    : IRequestHandler<StartInvoiceCheckoutCommand, Result<CheckoutSessionResponse>>
{
    private readonly IInvoiceRepository _invoices;
    private readonly IPaymentRepository _payments;
    private readonly IStripePaymentService _stripe;
    private readonly IUnitOfWork _unitOfWork;

    public StartInvoiceCheckoutCommandHandler(
        IInvoiceRepository invoices,
        IPaymentRepository payments,
        IStripePaymentService stripe,
        IUnitOfWork unitOfWork)
    {
        _invoices = invoices;
        _payments = payments;
        _stripe = stripe;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CheckoutSessionResponse>> Handle(
        StartInvoiceCheckoutCommand request,
        CancellationToken cancellationToken)
    {
        if (request.InvoiceId == Guid.Empty || request.CustomerId == Guid.Empty)
            return Result<CheckoutSessionResponse>.Failure(InvoiceErrors.InvalidId);

        var invoiceId = InvoiceId.From(request.InvoiceId);
        var invoice = await _invoices.GetByIdAsync(invoiceId, cancellationToken);
        if (invoice is null || invoice.CustomerId != request.CustomerId || invoice.Status == InvoiceStatus.Draft)
            return Result<CheckoutSessionResponse>.Failure(InvoiceErrors.NotFound);
        if (invoice.Status != InvoiceStatus.Issued)
            return Result<CheckoutSessionResponse>.Failure(InvoiceErrors.NotIssued);
        if (invoice.TotalPrice <= 0)
            return Result<CheckoutSessionResponse>.Failure(Domain.Payments.Errors.PaymentErrors.AmountMustBePositive);

        var method = PaymentMethod.Create("Online", "Stripe");
        if (method.IsFailure)
            return Result<CheckoutSessionResponse>.Failure(method.Error);

        var payment = await _payments.GetPendingByInvoiceIdAsync(request.InvoiceId, cancellationToken);
        if (payment is not null && payment.CheckoutUrl is not null)
            return Result<CheckoutSessionResponse>.Success(new CheckoutSessionResponse(payment.Id.Value, payment.CheckoutUrl));

        if (payment is null)
        {
            var paymentResult = Payment.Create(invoiceId, invoice.TotalPrice, method.Value);
            if (paymentResult.IsFailure)
                return Result<CheckoutSessionResponse>.Failure(paymentResult.Error);
            payment = paymentResult.Value;
            await _payments.AddAsync(payment, cancellationToken);
            await _unitOfWork.CompleteAsync(cancellationToken);
        }

        try
        {
            var session = await _stripe.CreateCheckoutSessionAsync(
                payment,
                $"SLFMS invoice {request.InvoiceId:N}",
                cancellationToken);
            var sessionResult = payment.SetCheckoutSession(session.Id, session.Url);
            if (sessionResult.IsFailure)
                return Result<CheckoutSessionResponse>.Failure(sessionResult.Error);

            await _unitOfWork.CompleteAsync(cancellationToken);
            return Result<CheckoutSessionResponse>.Success(
                new CheckoutSessionResponse(payment.Id.Value, session.Url));
        }
        catch (HttpRequestException)
        {
            // The row stays Pending so support can reconcile an ambiguous
            // provider timeout. Stripe's idempotency key is the payment ID.
            return Result<CheckoutSessionResponse>.Failure(
                new Error("Payment.ProviderUnavailable", "The payment provider could not be reached. Please retry shortly."));
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Result<CheckoutSessionResponse>.Failure(
                new Error("Payment.ProviderUnavailable", "The payment provider timed out. Please retry shortly."));
        }
        catch (InvalidOperationException)
        {
            return Result<CheckoutSessionResponse>.Failure(
                new Error("Payment.ProviderUnavailable", "Online payment is not configured. Please contact support."));
        }
    }

}
