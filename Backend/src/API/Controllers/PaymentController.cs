using Application.Features.Payments;
using Application.Features.Payments.Queries;
using Application.Payments.Commands.ProcessPayment;
using Application.Payments.Commands.RefundPayment;
using Application.Features.Users;
using Application.Features.Users.Services;
using Domain.SharedKernel;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace API.Controllers;

[ApiController]
[Authorize(Roles = "Customer,Admin,SuperAdmin")]
[Route("api/payments")]
public sealed class PaymentsController : ApiController
{
    private readonly IAuditService _audit;
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue("domain_user_id")!);
    public PaymentsController(ISender sender, IAuditService audit) : base(sender)
    {
        _audit = audit;
    }

    // =========================================================
    // PROCESS PAYMENT
    // =========================================================
    [HttpPost("process")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> ProcessPayment(
        [FromBody] ProcessPaymentCommand command,
        CancellationToken ct)
    {
        var result = await _sender.Send(command, ct);

        if (result.IsFailure)
            return HandleFailure(result);

        await this.AuditSuccessAsync(_audit, result.Value, "Payment", AuditActions.PaymentProcessed, ct);

        return Created($"/api/payments/{result.Value}", new { id = result.Value });
    }

    // =========================================================
    // REFUND PAYMENT
    // =========================================================
    [HttpPut("{id:guid}/refund")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> RefundPayment(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new RefundPaymentCommand(id), ct);
        if (result.IsSuccess)
            await this.AuditSuccessAsync(_audit, id, "Payment", AuditActions.PaymentRefunded, ct);
        return result.IsSuccess ? NoContent() : HandleFailure(result);
    }

    // =========================================================
    // GET PAYMENT DETAILS
    // =========================================================
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(PaymentDetailsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaymentDetails(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new GetPaymentDetailsQuery(id, User.IsInRole("Customer") ? CurrentUserId : null), ct);
        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }

    // =========================================================
    // PAYMENT HISTORY
    // =========================================================
    [HttpGet("history")]
    [ProducesResponseType(typeof(PagedResult<PaymentListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPaymentHistory(
        [FromQuery] Guid? invoiceId,
        [FromQuery] string? status,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _sender.Send(
            new GetPaymentHistoryQuery(invoiceId, status, pageNumber, pageSize, User.IsInRole("Customer") ? CurrentUserId : null), ct);

        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }
}
