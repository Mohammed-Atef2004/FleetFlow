using Domain.Invoices;
using Domain.Invoices.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Persistence.Configurations
{
    public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
    {
        public void Configure(EntityTypeBuilder<Invoice> builder)
        {
            builder.HasKey(i => i.Id);
            builder.ToTable("Invoices");
            builder.Property(i => i.Id)
                .HasConversion(
                    id => id.Id,
                    value => new InvoiceId(value));
            builder.Property(i => i.Status)
                .HasConversion<string>()
                .IsRequired();
            builder.HasIndex(i => i.ShipmentId);
            builder.HasIndex(i => i.CustomerId);

            builder.OwnsMany(i => i.Items, item =>
            {
                item.WithOwner().HasForeignKey("InvoiceId");
                item.Property<int>("Id");
                item.HasKey("Id");

                item.Property(i => i.Description)
                    .IsRequired()
                    .HasMaxLength(InvoiceItem.MaxDescriptionLength);
                item.Property(i => i.Price)
                    .IsRequired()
                    .HasPrecision(18, 2);
                item.Property(i => i.Quantity)
                    .IsRequired();

                // Computed from Price x Quantity; never a stored column.
                item.Ignore(i => i.LineTotal);
            });

            // Derived from the line totals; never a stored column.
            builder.Ignore(i => i.TotalPrice);
        }
    }
}
