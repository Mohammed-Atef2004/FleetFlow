using Domain.Invoices;
using Domain.Invoices.ValueObjects;
using Domain.Shipments;
using Domain.Shipments.ValueObjects;

namespace Application.Features.Invoices.Commands.Create
{
    public sealed class CreateInvoiceCommandHandler:IRequestHandler<CreateInvoiceCommand, Result<InvoiceId>>
    {
        private readonly IUnitOfWork _unitOfWork;
        private readonly IInvoiceRepository _invoiceRepository;
        private readonly IShipmentRepository? _shipmentRepository;

        public CreateInvoiceCommandHandler(IUnitOfWork unitOfWork, IInvoiceRepository invoiceRepository, IShipmentRepository? shipmentRepository = null)
        {
            _unitOfWork = unitOfWork;
            _invoiceRepository = invoiceRepository;
            _shipmentRepository = shipmentRepository;
        }

        public async Task<Result<InvoiceId>> Handle(CreateInvoiceCommand request, CancellationToken cancellationToken)
        {
            Guid? customerId = null;
            if (request.ShipmentId.HasValue)
            {
                if (_shipmentRepository is null)
                    return Result<InvoiceId>.Failure(InvoiceErrors.NotFound);
                var shipment = await _shipmentRepository.GetByIdAsync(new ShipmentId(request.ShipmentId.Value), cancellationToken);
                if (shipment is null)
                    return Result<InvoiceId>.Failure(InvoiceErrors.NotFound);
                customerId = shipment.OwnerUserId;
            }
            var invoiceResult = Invoice.Create(request.ShipmentId, customerId);
            if (invoiceResult.IsFailure)
                return Result<InvoiceId>.Failure(invoiceResult.Error);
            var invoice = invoiceResult.Value;
            await _invoiceRepository.AddAsync(invoice);
            await _unitOfWork.CompleteAsync(cancellationToken);
            return Result<InvoiceId>.Success(invoice.Id);
        }
    }
}
