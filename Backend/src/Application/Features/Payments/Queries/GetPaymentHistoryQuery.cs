using Domain.Invoices.ValueObjects;
using Domain.Payments;
using Domain.Payments.Enums;
using Domain.Payments.Errors;
using Microsoft.EntityFrameworkCore;

namespace Application.Features.Payments.Queries;

public record GetPaymentHistoryQuery(
    Guid? InvoiceId = null,
    string? Status = null,
    int PageNumber = 1,
    int PageSize = 20,
    Guid? CustomerId = null
) : IRequest<Result<PagedResult<PaymentListItemDto>>>;

public sealed class GetPaymentHistoryHandler
    : IRequestHandler<GetPaymentHistoryQuery, Result<PagedResult<PaymentListItemDto>>>
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly Domain.Invoices.IInvoiceRepository _invoiceRepository;

    public GetPaymentHistoryHandler(IPaymentRepository paymentRepository, Domain.Invoices.IInvoiceRepository invoiceRepository)
    {
        _paymentRepository = paymentRepository;
        _invoiceRepository = invoiceRepository;
    }

    public async Task<Result<PagedResult<PaymentListItemDto>>> Handle(
        GetPaymentHistoryQuery query,
        CancellationToken cancellationToken)
    {
        PaymentStatus? statusFilter = null;

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            // Enum.TryParse alone accepts numeric strings such as "99".
            if (!Enum.TryParse<PaymentStatus>(query.Status, ignoreCase: true, out var parsed)
                || !Enum.IsDefined(parsed))
                return Result<PagedResult<PaymentListItemDto>>.Failure(
                    PaymentErrors.InvalidStatus);

            statusFilter = parsed;
        }

        var page = PaginationRequest.Create(query.PageNumber, query.PageSize);

        var payments = _paymentRepository.Query;

        if (query.CustomerId.HasValue)
        {
            var customerId = query.CustomerId.Value;
            payments = payments.Where(payment => _invoiceRepository.EntityQuery.Any(invoice =>
                invoice.Id == payment.InvoiceId && invoice.CustomerId == customerId));
        }

        if (query.InvoiceId.HasValue)
        {
            // Compare through the value object: EF cannot translate member
            // access on a converted property (p.InvoiceId.Id), but it can
            // translate equality against a converted parameter.
            var invoiceId = new InvoiceId(query.InvoiceId.Value);
            payments = payments.Where(p => p.InvoiceId == invoiceId);
        }

        if (statusFilter.HasValue)
            payments = payments.Where(p => p.Status == statusFilter.Value);

        payments = payments.OrderByDescending(p => p.Transaction!.ProcessedAt);

        var totalCount = await payments.CountAsync(cancellationToken);

        var result = await payments
            .Skip(page.Skip)
            .Take(page.PageSize)
            .ToListAsync(cancellationToken);

        var response = result
            .Select(p => new PaymentListItemDto(
                Id: p.Id.Value,
                InvoiceId: p.InvoiceId.Id,
                Amount: p.Amount,
                Status: p.Status.ToString(),
                PaymentMethodType: p.Method.Type,
                ProcessedAt: p.Transaction?.ProcessedAt))
            .ToList();

        return Result<PagedResult<PaymentListItemDto>>.Success(
            new PagedResult<PaymentListItemDto>(
                response,
                page.PageNumber,
                page.PageSize,
                totalCount));
    }
}
