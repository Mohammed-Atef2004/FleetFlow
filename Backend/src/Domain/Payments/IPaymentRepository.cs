using Domain.Payments.Enums;
using Domain.Payments.ValueObjects;

namespace Domain.Payments;

/// <summary>
/// Repository contract for the Payment aggregate.
/// Owned by the Domain (classic DDD); implemented by Infrastructure.
/// </summary>
public interface IPaymentRepository
{
    /// <summary>Deferred query root for read-side composition (no tracking).</summary>
    IQueryable<Payment> Query { get; }

    /// <summary>Tracked lookup for write flows such as refunds.</summary>
    Task<Payment?> GetByIdAsync(PaymentId id, CancellationToken cancellationToken = default);

    Task<Payment?> GetByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);

    Task<Payment?> GetPendingByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default);

    Task<List<Payment>> GetByStatusAsync(PaymentStatus status, CancellationToken cancellationToken = default);

    Task AddAsync(Payment payment, CancellationToken cancellationToken = default);

    void Update(Payment payment);

    void Delete(Payment payment);
}
