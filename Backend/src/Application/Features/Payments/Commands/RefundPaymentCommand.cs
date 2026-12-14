using Domain.Payments;
using Domain.Payments.Errors;
using Domain.Payments.ValueObjects;

namespace Application.Payments.Commands.RefundPayment;

// =====================
// Command
// =====================
public record RefundPaymentCommand(Guid PaymentId) : IRequest<Result>;

// =====================
// Validator
// =====================
public class RefundPaymentValidator : AbstractValidator<RefundPaymentCommand>
{
    public RefundPaymentValidator()
    {
        RuleFor(x => x.PaymentId)
            .NotEmpty()
            .WithMessage("Payment Id is required");
    }
}

// =====================
// Handler
// =====================
public sealed class RefundPaymentCommandHandler
    : IRequestHandler<RefundPaymentCommand, Result>
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IUnitOfWork _unitOfWork;

    public RefundPaymentCommandHandler(
        IPaymentRepository paymentRepository,
        IUnitOfWork unitOfWork)
    {
        _paymentRepository = paymentRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(
        RefundPaymentCommand command,
        CancellationToken cancellationToken)
    {
        // Tracked read: Query is AsNoTracking, so a refund through it would be lost.
        var payment = await _paymentRepository.GetByIdAsync(
            new PaymentId(command.PaymentId),
            cancellationToken);

        if (payment is null)
            return Result.Failure(PaymentErrors.NotFound);

        if (string.Equals(payment.Method.Provider, "Stripe", StringComparison.OrdinalIgnoreCase))
            return Result.Failure(PaymentErrors.ProviderRefundUnavailable);

        var result = payment.Refund();
        if (result.IsFailure)
            return result;

        _paymentRepository.Update(payment);
        await _unitOfWork.CompleteAsync(cancellationToken);

        return Result.Success();
    }
}
