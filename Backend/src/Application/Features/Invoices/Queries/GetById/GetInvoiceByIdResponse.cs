namespace Application.Features.Invoices.Queries.GetById
{
    /// <summary>Invoice details, including every line and its computed total.</summary>
    public sealed record GetInvoiceByIdResponse(
        Guid Id,
        string Status,
        decimal TotalPrice,
        Guid? ShipmentId,
        IReadOnlyList<InvoiceItemResponse> Items);

    /// <summary>A single invoice line. <see cref="LineTotal"/> is price x quantity.</summary>
    public sealed record InvoiceItemResponse(
        string Description,
        decimal Price,
        int Quantity,
        decimal LineTotal);
}
