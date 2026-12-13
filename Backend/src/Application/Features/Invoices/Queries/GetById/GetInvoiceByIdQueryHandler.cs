using Domain.Invoices;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Invoices.Queries.GetById
{
    public sealed class GetInvoiceByIdQueryHandler
        : IRequestHandler<GetInvoiceByIdQuery, Result<GetInvoiceByIdResponse>>
    {
        private readonly IInvoiceRepository _invoiceRepository;

        public GetInvoiceByIdQueryHandler(IInvoiceRepository invoiceRepository)
            => _invoiceRepository = invoiceRepository;

        public async Task<Result<GetInvoiceByIdResponse>> Handle(
            GetInvoiceByIdQuery request,
            CancellationToken cancellationToken)
        {
            // Owned invoice items are loaded with the aggregate automatically.
            var invoice = await _invoiceRepository.EntityQuery
                .FirstOrDefaultAsync(x => x.Id == request.InvoiceId &&
                    (!request.CustomerId.HasValue || (x.CustomerId == request.CustomerId.Value && x.Status != Domain.Invoices.Enums.InvoiceStatus.Draft)), cancellationToken);

            if (invoice is null)
                return Result<GetInvoiceByIdResponse>.Failure(InvoiceErrors.NotFound);

            var response = new GetInvoiceByIdResponse(
                invoice.Id.Id,
                invoice.Status.ToString(),
                invoice.TotalPrice,
                invoice.ShipmentId,
                invoice.Items
                    .Select(item => new InvoiceItemResponse(
                        item.Description,
                        item.Price,
                        item.Quantity,
                        item.LineTotal))
                    .ToList());

            return Result<GetInvoiceByIdResponse>.Success(response);
        }
    }
}
