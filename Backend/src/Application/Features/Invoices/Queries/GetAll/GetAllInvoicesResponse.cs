namespace Application.Features.Invoices.Queries.GetAll
{
    /// <summary>Lightweight invoice projection for list screens.</summary>
    public sealed record InvoiceSummaryResponse(
        Guid Id,
        string Status,
        decimal TotalPrice,
        int ItemCount,
        Guid? ShipmentId = null);
}
