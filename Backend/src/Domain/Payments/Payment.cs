using Domain.Invoices.ValueObjects;
using Domain.Payments.Enums;
using Domain.Payments.Errors;
using Domain.Payments.Events;
using Domain.Payments.ValueObjects;
using Domain.SharedKernel;

namespace Domain.Payments
{
    /// <summary>
    /// Payment aggregate. A payment starts Pending, is either Processed or
    /// Failed by the gateway result, and only a processed payment can be
    /// refunded. Every transition returns a Result and never mutates on failure.
    /// </summary>
    public sealed class Payment : AggregateRoot<PaymentId>
    {
        public const int MaxTransactionReferenceLength = 200;
        public const int MaxFailureReasonLength = 500;

        public InvoiceId InvoiceId { get; private set; } = default!;

        public decimal Amount { get; private set; }

        public PaymentMethod Method { get; private set; } = default!;

        public PaymentStatus Status { get; private set; }

        public string? CheckoutSessionId { get; private set; }

        public string? CheckoutUrl { get; private set; }

        /// <summary>Null until the payment is processed or failed.</summary>
        public TransactionInfo? Transaction { get; private set; }

        private Payment() { } // EF Core

        private Payment(PaymentId id, InvoiceId invoiceId, decimal amount, PaymentMethod method)
            : base(id)
        {
            InvoiceId = invoiceId;
            Amount = amount;
            Method = method;
            Status = PaymentStatus.Pending;
        }

        // -------------------------
        // Factory Method
        // -------------------------

        public static Result<Payment> Create(InvoiceId invoiceId, decimal amount, PaymentMethod method)
        {
            if (invoiceId is null)
                return Result<Payment>.Failure(PaymentErrors.InvalidInvoice);

            if (method is null)
                return Result<Payment>.Failure(PaymentErrors.InvalidMethod);

            if (amount <= 0)
                return Result<Payment>.Failure(PaymentErrors.AmountMustBePositive);

            var payment = new Payment(PaymentId.New(), invoiceId, amount, method);

            // No event here - the payment is created but not processed yet
            return Result<Payment>.Success(payment);
        }

        // -------------------------
        // Behavior
        // -------------------------

        public Result SetCheckoutSession(string sessionId, string checkoutUrl)
        {
            if (Status != PaymentStatus.Pending)
                return Result.Failure(PaymentErrors.NotPending);

            var normalizedSessionId = sessionId?.Trim();
            if (string.IsNullOrWhiteSpace(normalizedSessionId) || normalizedSessionId.Length > MaxTransactionReferenceLength)
                return Result.Failure(PaymentErrors.InvalidReference);

            if (!Uri.TryCreate(checkoutUrl, UriKind.Absolute, out var uri)
                || uri.Scheme != Uri.UriSchemeHttps
                || uri.Host != "checkout.stripe.com")
                return Result.Failure(PaymentErrors.InvalidReference);

            CheckoutSessionId = normalizedSessionId;
            CheckoutUrl = uri.ToString();
            Touch();
            return Result.Success();
        }

        public void ClearCheckoutUrl() => CheckoutUrl = null;

        /// <summary>Called when the payment gateway returns success.</summary>
        public Result Process(string transactionReference)
        {
            if (Status != PaymentStatus.Pending)
                return Result.Failure(PaymentErrors.NotPending);

            var normalizedReference = transactionReference?.Trim();

            if (string.IsNullOrWhiteSpace(normalizedReference))
                return Result.Failure(PaymentErrors.InvalidReference);

            if (normalizedReference.Length > MaxTransactionReferenceLength)
                return Result.Failure(PaymentErrors.InvalidReference);

            Status = PaymentStatus.Processed;
            Transaction = TransactionInfo.ForSuccess(normalizedReference, DateTime.UtcNow);
            Touch();

            AddDomainEvent(new PaymentProcessedEvent(Id, InvoiceId, Amount));

            return Result.Success();
        }

        /// <summary>Called when the payment gateway returns failure.</summary>
        public Result Fail(string transactionReference, string reason)
        {
            if (Status != PaymentStatus.Pending)
                return Result.Failure(PaymentErrors.NotPending);

            var normalizedReason = reason?.Trim();

            if (string.IsNullOrWhiteSpace(normalizedReason))
                return Result.Failure(PaymentErrors.InvalidReason);

            if (normalizedReason.Length > MaxFailureReasonLength)
                return Result.Failure(PaymentErrors.InvalidReason);

            var normalizedReference = transactionReference?.Trim();

            Status = PaymentStatus.Failed;
            Transaction = TransactionInfo.ForFailure(
                normalizedReference ?? string.Empty,
                DateTime.UtcNow,
                normalizedReason);
            Touch();

            AddDomainEvent(new PaymentFailedEvent(Id, InvoiceId, normalizedReason));

            return Result.Success();
        }

        /// <summary>Called when a refund is requested.</summary>
        public Result Refund()
        {
            if (Status != PaymentStatus.Processed)
                return Result.Failure(PaymentErrors.CannotRefundUnprocessed);

            Status = PaymentStatus.Refunded;
            Touch();

            AddDomainEvent(new PaymentRefundedEvent(Id, Amount));

            return Result.Success();
        }

        private void Touch() => UpdatedAt = DateTime.UtcNow;
    }
}
