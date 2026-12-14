using Domain.Invoices.ValueObjects;
using Domain.Payments;
using Domain.Payments.Enums;
using Domain.Payments.ValueObjects;
using Infrastructure.Persistence.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence.Repositories;

public class PaymentRepository : IPaymentRepository
{
    private readonly AppDbContext _context;

    public PaymentRepository(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>Read-side query root. Tracking is opt-in via <see cref="GetByIdAsync"/>.</summary>
    public IQueryable<Payment> Query => _context.Payments.AsNoTracking();

    /// <summary>Tracked lookup for write flows (refund).</summary>
    public async Task<Payment?> GetByIdAsync(
        PaymentId id,
        CancellationToken cancellationToken = default)
    {
        return await _context.Payments
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
    }

    public async Task<Payment?> GetByInvoiceIdAsync(
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        // Equality against the converted value object translates; reading
        // p.InvoiceId.Id in a query does not.
        var id = new InvoiceId(invoiceId);

        return await _context.Payments
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.InvoiceId == id, cancellationToken);
    }

    public Task<Payment?> GetPendingByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        var id = new InvoiceId(invoiceId);
        return _context.Payments.FirstOrDefaultAsync(
            p => p.InvoiceId == id && p.Status == PaymentStatus.Pending,
            cancellationToken);
    }

    public async Task<List<Payment>> GetByStatusAsync(
        PaymentStatus status,
        CancellationToken cancellationToken = default)
    {
        return await _context.Payments
            .AsNoTracking()
            .Where(p => p.Status == status)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        Payment payment,
        CancellationToken cancellationToken = default)
    {
        await _context.Payments.AddAsync(payment, cancellationToken);
    }

    public void Update(Payment payment)
    {
        _context.Payments.Update(payment);
    }

    public void Delete(Payment payment)
    {
        _context.Payments.Remove(payment);
    }
}
