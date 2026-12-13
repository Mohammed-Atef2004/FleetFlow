using Domain.Invoices.Enums;
using Domain.Invoices.Events;
using Domain.Invoices.ValueObjects;
using Domain.SharedKernel;

namespace Domain.Invoices;

/// <summary>
/// Invoice aggregate root with a small lifecycle:
/// <code>
/// Draft --Issue--> Issued --Pay--> Paid
///   |                 |
///   +--Cancel---------+--> Cancelled
/// </code>
/// Items can only be added while the invoice is a draft. The total is always
/// derived from the line totals (price x quantity), never stored separately.
/// </summary>
public sealed class Invoice : AggregateRoot<InvoiceId>
{
    private readonly List<InvoiceItem> _items = new();

    public IReadOnlyCollection<InvoiceItem> Items => _items.AsReadOnly();
    public Guid? ShipmentId { get; private set; }
    public Guid? CustomerId { get; private set; }

    public decimal TotalPrice => _items.Sum(item => item.LineTotal);

    public InvoiceStatus Status { get; private set; }

    private Invoice() { } // EF Core

    private Invoice(InvoiceId id, Guid? shipmentId = null, Guid? customerId = null) : base(id)
    {
        ShipmentId = shipmentId;
        CustomerId = customerId;
        Status = InvoiceStatus.Draft;
        CreatedAt = DateTime.UtcNow;
    }

    public static Result<Invoice> Create(Guid? shipmentId = null, Guid? customerId = null)
    {
        var invoice = new Invoice(InvoiceId.New(), shipmentId, customerId);

        invoice.AddDomainEvent(new InvoiceCreatedEvent(invoice.Id, invoice.TotalPrice));

        return Result<Invoice>.Success(invoice);
    }

    // ──────────────────────────── Behaviour ────────────────────────────

    public Result AddItem(string description, decimal price, int quantity)
    {
        if (Status != InvoiceStatus.Draft)
            return Result.Failure(InvoiceErrors.NotDraft);

        var itemResult = InvoiceItem.Create(description, price, quantity);
        if (itemResult.IsFailure)
            return Result.Failure(itemResult.Error);

        _items.Add(itemResult.Value);
        Touch();

        return Result.Success();
    }

    public Result Issue()
    {
        if (Status != InvoiceStatus.Draft)
            return Result.Failure(Status == InvoiceStatus.Paid
                ? InvoiceErrors.Paid
                : InvoiceErrors.NotDraft);

        if (_items.Count == 0)
            return Result.Failure(InvoiceErrors.Empty);

        Status = InvoiceStatus.Issued;
        Touch();

        AddDomainEvent(new InvoiceIssuedEvent(Id, TotalPrice));

        return Result.Success();
    }

    public Result Pay()
    {
        if (Status == InvoiceStatus.Paid)
            return Result.Failure(InvoiceErrors.Paid);

        if (Status != InvoiceStatus.Issued)
            return Result.Failure(InvoiceErrors.NotIssued);

        Status = InvoiceStatus.Paid;
        Touch();

        AddDomainEvent(new InvoicePaidEvent(Id));

        return Result.Success();
    }

    public Result Cancel()
    {
        if (Status == InvoiceStatus.Paid)
            return Result.Failure(InvoiceErrors.Paid);

        if (Status == InvoiceStatus.Cancelled)
            return Result.Failure(InvoiceErrors.AlreadyCancelled);

        Status = InvoiceStatus.Cancelled;
        Touch();

        AddDomainEvent(new InvoiceCancelledEvent(Id));

        return Result.Success();
    }

    // ──────────────────────────── Helpers ─────────────────────────────

    private void Touch() => UpdatedAt = DateTime.UtcNow;
}
