using Domain.SharedKernel;

namespace Domain.Payments.Errors
{
    /// <summary>
    /// Single source of truth for payment errors. State conflicts
    /// (<c>NotPending</c>, <c>CannotRefund</c>) are mapped to 409 by the API;
    /// validation codes fall back to 400 and gateway failures to 502.
    /// </summary>
    public static class PaymentErrors
    {
        public static readonly Error NotFound =
            new("Payment.NotFound", "No payment with this id was found.");

        public static readonly Error AlreadyProcessed =
            new("Payment.AlreadyProcessed", "Payment has already been processed.");

        public static readonly Error AmountMustBePositive =
            new("Payment.InvalidAmount", "Payment amount must be greater than zero.");

        public static readonly Error AmountDoesNotMatchInvoice =
            new("Payment.AmountMismatch", "Payment amount must match the issued invoice total.");

        public static readonly Error NotPending =
            new("Payment.NotPending", "Only pending payments can be processed or failed.");

        public static readonly Error CannotRefundUnprocessed =
            new("Payment.CannotRefund", "Only processed payments can be refunded.");

        public static readonly Error ProviderRefundUnavailable =
            new("Payment.ProviderRefundUnavailable", "This payment must be refunded through its payment provider; provider refunds are not enabled yet.");

        public static readonly Error InvalidReference =
            new("Payment.InvalidReference", "Transaction reference is required.");

        public static readonly Error InvalidReason =
            new("Payment.InvalidReason", "Failure reason is required.");

        public static readonly Error InvalidInvoice =
            new("Payment.InvalidInvoice", "A valid invoice reference is required.");

        public static readonly Error InvalidMethod =
            new("PaymentMethod.InvalidType", "Payment method type is invalid.");

        public static readonly Error ProviderRequired =
            new("PaymentMethod.ProviderRequired", "A provider is required for credit card payments.");

        public static readonly Error InvalidCard =
            new("PaymentMethod.InvalidCard", "Last 4 digits must be exactly 4 numeric characters.");

        public static readonly Error Failed =
            new("Payment.Failed", "Payment processing failed.");

        public static readonly Error InvalidStatus =
            new("Payment.InvalidStatus", "Unknown payment status.");
    }
}
