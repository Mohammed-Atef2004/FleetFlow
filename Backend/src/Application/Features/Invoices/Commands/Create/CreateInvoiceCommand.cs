using Domain.Invoices.ValueObjects;

namespace Application.Features.Invoices.Commands.Create
{
    public record CreateInvoiceCommand(Guid? ShipmentId = null):IRequest<Result<InvoiceId>>;
}
