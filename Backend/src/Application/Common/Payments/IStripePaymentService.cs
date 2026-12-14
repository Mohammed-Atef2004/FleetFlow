using Domain.Payments;

namespace Application.Common.Payments;

public interface IStripePaymentService
{
    Task<StripeCheckoutSession> CreateCheckoutSessionAsync(Payment payment, string invoiceDescription, CancellationToken cancellationToken);
    Task<bool> HandleWebhookAsync(string payload, string signature, CancellationToken cancellationToken);
}

public sealed record StripeCheckoutSession(string Id, string Url);
