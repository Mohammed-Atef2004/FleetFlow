using Infrastructure.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations;

internal sealed class StripeWebhookReceiptConfiguration : IEntityTypeConfiguration<StripeWebhookReceipt>
{
    public void Configure(EntityTypeBuilder<StripeWebhookReceipt> builder)
    {
        builder.ToTable("StripeWebhookReceipts");
        builder.HasKey(receipt => receipt.EventId);
        builder.Property(receipt => receipt.EventId).HasMaxLength(255);
        builder.Property(receipt => receipt.ReceivedAtUtc).IsRequired();
        builder.HasIndex(receipt => receipt.ReceivedAtUtc);
        builder.HasIndex(receipt => receipt.PaymentId);
    }
}
