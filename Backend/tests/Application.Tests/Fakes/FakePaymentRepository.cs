using Domain.Payments;
using Domain.Payments.Enums;
using Domain.Payments.ValueObjects;

namespace Application.Tests.Fakes;

/// <summary>
/// In-memory <see cref="IPaymentRepository"/> for handler tests.
/// </summary>
public sealed class FakePaymentRepository : IPaymentRepository
{
    private readonly Dictionary<Guid, Payment> _payments = [];

    public List<Payment> Added { get; } = [];

    public List<Payment> Updated { get; } = [];

    public int TrackedLookups { get; private set; }

    public IQueryable<Payment> Query => _payments.Values.AsAsyncQueryable();

    public FakePaymentRepository(params Payment[] seed)
    {
        foreach (var payment in seed)
            _payments[payment.Id.Value] = payment;
    }

    public void Seed(Payment payment) => _payments[payment.Id.Value] = payment;

    public Task<Payment?> GetByIdAsync(
        PaymentId id,
        CancellationToken cancellationToken = default)
    {
        TrackedLookups++;
        return Task.FromResult(_payments.TryGetValue(id.Value, out var payment) ? payment : null);
    }

    public Task<Payment?> GetByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_payments.Values
            .FirstOrDefault(p => p.InvoiceId.Id == invoiceId));

    public Task<Payment?> GetPendingByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_payments.Values.FirstOrDefault(p =>
            p.InvoiceId.Id == invoiceId && p.Status == PaymentStatus.Pending));

    public Task<List<Payment>> GetByStatusAsync(
        PaymentStatus status,
        CancellationToken cancellationToken = default)
        => Task.FromResult(_payments.Values.Where(p => p.Status == status).ToList());

    public Task AddAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        _payments[payment.Id.Value] = payment;
        Added.Add(payment);
        return Task.CompletedTask;
    }

    public void Update(Payment payment)
    {
        _payments[payment.Id.Value] = payment;
        Updated.Add(payment);
    }

    public void Delete(Payment payment) => _payments.Remove(payment.Id.Value);
}
