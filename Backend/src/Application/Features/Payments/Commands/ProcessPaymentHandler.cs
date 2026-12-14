using Domain.Invoices;
using Domain.Invoices.Enums;
using Domain.Invoices.ValueObjects;
using Domain.Payments;
using Domain.Payments.Enums;
using Domain.Payments.Errors;

namespace Application.Payments.Commands.ProcessPayment;

public sealed class ProcessPaymentHandler
    : IRequestHandler<ProcessPaymentCommand, Result<Guid>>
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IPaymentGateway _paymentGateway;
    private readonly IUnitOfWork _unitOfWork;

    public ProcessPaymentHandler(
        IPaymentRepository paymentRepository,
        IInvoiceRepository invoiceRepository,
        IPaymentGateway paymentGateway,
        IUnitOfWork unitOfWork)
    {
        _paymentRepository = paymentRepository;
        _invoiceRepository = invoiceRepository;
        _paymentGateway = paymentGateway;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<Guid>> Handle(
        ProcessPaymentCommand command,
        CancellationToken cancellationToken)
    {
        if (command.InvoiceId == Guid.Empty)
            return Result<Guid>.Failure(InvoiceErrors.InvalidId);

        var invoice = await _invoiceRepository.GetByIdAsync(
            new InvoiceId(command.InvoiceId),
            cancellationToken);

        if (invoice is null)
            return Result<Guid>.Failure(InvoiceErrors.NotFound);

        // Only an issued invoice can be paid. Rejecting here avoids charging a
        // draft/cancelled invoice and keeps the payment aggregate consistent.
        if (invoice.Status == InvoiceStatus.Paid)
            return Result<Guid>.Failure(InvoiceErrors.Paid);

        if (invoice.Status != InvoiceStatus.Issued)
            return Result<Guid>.Failure(InvoiceErrors.NotIssued);

        var methodResult = PaymentMethod.Create(
            command.PaymentMethodType,
            command.Provider,
            command.Last4Digits);

        if (methodResult.IsFailure)
            return Result<Guid>.Failure(methodResult.Error);

        if (command.Amount != invoice.TotalPrice)
            return Result<Guid>.Failure(PaymentErrors.AmountDoesNotMatchInvoice);

        var paymentResult = Payment.Create(invoice.Id, command.Amount, methodResult.Value);

        if (paymentResult.IsFailure)
            return Result<Guid>.Failure(paymentResult.Error);

        var payment = paymentResult.Value;

        var gatewayResult = await _paymentGateway.ProcessAsync(payment, cancellationToken);

        if (gatewayResult.IsSuccess)
        {
            var processResult = payment.Process(gatewayResult.TransactionReference);
            if (processResult.IsFailure)
                return Result<Guid>.Failure(processResult.Error);
        }
        else
        {
            var failResult = payment.Fail(
                gatewayResult.TransactionReference,
                gatewayResult.FailureReason ?? "Unknown error");

            if (failResult.IsFailure)
                return Result<Guid>.Failure(failResult.Error);
        }

        // Persist both successful and failed attempts so the history is complete.
        await _paymentRepository.AddAsync(payment, cancellationToken);
        await _unitOfWork.CompleteAsync(cancellationToken);

        return payment.Status == PaymentStatus.Failed
            ? Result<Guid>.Failure(new Error(
                PaymentErrors.Failed.Code,
                gatewayResult.FailureReason ?? PaymentErrors.Failed.Message))
            : Result<Guid>.Success(payment.Id.Value);
    }
}
