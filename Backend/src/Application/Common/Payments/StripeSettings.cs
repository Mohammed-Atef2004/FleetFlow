namespace Application.Common.Payments;

public sealed class StripeSettings
{
    public const string SectionName = "Stripe";
    public string SecretKey { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;
    public string Currency { get; set; } = "usd";
    public string SuccessUrl { get; set; } = string.Empty;
    public string CancelUrl { get; set; } = string.Empty;
    public bool IsConfigured => SecretKey.StartsWith("sk_", StringComparison.Ordinal)
        && WebhookSecret.StartsWith("whsec_", StringComparison.Ordinal)
        && string.Equals(Currency, "usd", StringComparison.OrdinalIgnoreCase)
        && Uri.TryCreate(SuccessUrl, UriKind.Absolute, out var success) && success.Scheme == Uri.UriSchemeHttps
        && Uri.TryCreate(CancelUrl, UriKind.Absolute, out var cancel) && cancel.Scheme == Uri.UriSchemeHttps;
}
