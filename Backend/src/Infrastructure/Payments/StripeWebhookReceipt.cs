namespace Infrastructure.Payments;

public sealed class StripeWebhookReceipt
{
    public string EventId { get; set; } = default!;
    public DateTime ReceivedAtUtc { get; set; }
    public Guid? PaymentId { get; set; }
}
