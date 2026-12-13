namespace Application.Features.Invoices.Queries.GetAll
{
    public sealed record GetAllInvoicesQuery(int PageNumber = 1, int PageSize = 20, Guid? CustomerId = null)
        : IRequest<Result<PagedResult<InvoiceSummaryResponse>>>;
}
