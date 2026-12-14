using Domain.Payments.Errors;
using Domain.SharedKernel;

namespace Domain.Payments
{
    /// <summary>
    /// Payment instrument. Type is canonicalised (case-insensitive) and credit
    /// card data is validated before the value object is created.
    /// </summary>
    public sealed record PaymentMethod
    {
        public const int MaxProviderLength = 100;

        private static readonly string[] AllowedTypes = ["CreditCard", "BankTransfer", "Cash", "Online"];

        public string Type { get; init; } = default!;
        public string? Provider { get; init; }
        public string? Last4Digits { get; init; }

        private PaymentMethod() { }

        private PaymentMethod(string type, string? provider, string? last4Digits)
        {
            Type = type;
            Provider = provider;
            Last4Digits = last4Digits;
        }

        public static Result<PaymentMethod> Create(
            string? type,
            string? provider = null,
            string? last4Digits = null)
        {
            var normalizedType = type?.Trim();

            if (string.IsNullOrWhiteSpace(normalizedType))
                return Result<PaymentMethod>.Failure(PaymentErrors.InvalidMethod);

            // Accept any casing but store the canonical name.
            var canonicalType = AllowedTypes.FirstOrDefault(allowed =>
                string.Equals(allowed, normalizedType, StringComparison.OrdinalIgnoreCase));

            if (canonicalType is null)
                return Result<PaymentMethod>.Failure(PaymentErrors.InvalidMethod);

            var normalizedProvider = provider?.Trim();

            if (normalizedProvider?.Length > MaxProviderLength)
                return Result<PaymentMethod>.Failure(PaymentErrors.InvalidMethod);

            if (canonicalType == "CreditCard")
            {
                if (string.IsNullOrWhiteSpace(normalizedProvider))
                    return Result<PaymentMethod>.Failure(PaymentErrors.ProviderRequired);

                var normalizedLast4 = last4Digits?.Trim();

                if (normalizedLast4 is null
                    || normalizedLast4.Length != 4
                    || !normalizedLast4.All(char.IsDigit))
                    return Result<PaymentMethod>.Failure(PaymentErrors.InvalidCard);

                return Result<PaymentMethod>.Success(
                    new PaymentMethod(canonicalType, normalizedProvider, normalizedLast4));
            }

            // Card-only data is meaningless for the other methods.
            return Result<PaymentMethod>.Success(
                new PaymentMethod(canonicalType, normalizedProvider, null));
        }

        // Convenience factory methods
        public static Result<PaymentMethod> Cash() => Create("Cash");

        public static Result<PaymentMethod> BankTransfer() => Create("BankTransfer");

        public static Result<PaymentMethod> CreditCard(string provider, string last4Digits)
            => Create("CreditCard", provider, last4Digits);
    }
}
