using Domain.Invoices.ValueObjects;

namespace Application.Features.Invoices.Queries.GetById
{
    public sealed record GetInvoiceByIdQuery(InvoiceId InvoiceId, Guid? CustomerId = null)
        : IRequest<Result<GetInvoiceByIdResponse>>;
}
