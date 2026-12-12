using Application.Features.Claims.Commands.ApproveClaim;
using Application.Features.Claims.Commands.ProcessClaimPayment;
using Application.Features.Claims.Commands.RejectClaim;
using Application.Features.Claims.Commands.StartClaimReview;
using Application.Features.Claims.Commands.SubmitClaim;
using Application.Features.Claims.DTOs;
using Application.Features.Claims.Queries.GetClaimDetails;
using Application.Features.Claims.Queries.GetClaimsByStatus;
using Application.Features.Claims.Queries.GetPendingClaims;
using Application.Features.Users;
using Application.Features.Users.Services;
using Domain.Claims.Enums;
using Domain.Shipments;
using Domain.Shipments.ValueObjects;
using Domain.SharedKernel;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace API.Controllers;

[ApiController]
[Authorize(Roles = "Customer,Dispatcher,Admin,SuperAdmin")]
[Route("api/claims")]
public sealed class ClaimsController : ApiController
{
    private readonly IShipmentRepository _shipments;
    private readonly IAuditService _audit;
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue("domain_user_id")!);

    public ClaimsController(ISender sender, IShipmentRepository shipments, IAuditService audit) : base(sender)
    {
        _shipments = shipments;
        _audit = audit;
    }

    // =========================================================
    // SUBMIT CLAIM
    // =========================================================
    [HttpPost("submit")]
    public async Task<IActionResult> SubmitClaim(
        [FromBody] SubmitClaimCommand command,
        CancellationToken ct)
    {
        if (User.IsInRole("Customer"))
        {
            var shipment = await _shipments.GetByIdAsync(new ShipmentId(command.ShipmentId), ct);
            if (shipment is null || shipment.OwnerUserId != CurrentUserId)
                return NotFound();

            command = command with { CustomerId = CurrentUserId };
        }

        var result = await _sender.Send(command, ct);

        if (result.IsFailure)
            return HandleFailure(result);

        await this.AuditSuccessAsync(_audit, result.Value, "InsuranceClaim", AuditActions.ClaimSubmitted, ct);

        return Created($"/api/claims/{result.Value}", new { id = result.Value });
    }

    // =========================================================
    // START REVIEW
    // =========================================================
    [HttpPut("{id:guid}/start-review")]
    [Authorize(Roles = "Dispatcher,Admin,SuperAdmin")]
    public async Task<IActionResult> StartReview(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new StartClaimReviewCommand(id), ct);
        if (result.IsSuccess)
            await this.AuditSuccessAsync(_audit, id, "InsuranceClaim", AuditActions.ClaimReviewStarted, ct);
        return result.IsSuccess ? NoContent() : HandleFailure(result);
    }

    // =========================================================
    // APPROVE CLAIM
    // =========================================================
    [HttpPut("{id:guid}/approve")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> Approve(
        Guid id,
        [FromBody] ApproveClaimRequest request,
        CancellationToken ct)
    {
        var result = await _sender.Send(
            new ApproveClaimCommand(id, request.ApprovedAmount, request.Currency),
            ct);

        if (result.IsSuccess)
            await this.AuditSuccessAsync(_audit, id, "InsuranceClaim", AuditActions.ClaimApproved, ct);

        return result.IsSuccess ? NoContent() : HandleFailure(result);
    }

    // =========================================================
    // REJECT CLAIM
    // =========================================================
    [HttpPut("{id:guid}/reject")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> Reject(
        Guid id,
        [FromBody] RejectClaimRequest request,
        CancellationToken ct)
    {
        var result = await _sender.Send(
            new RejectClaimCommand(id, request.Reason),
            ct);

        if (result.IsSuccess)
            await this.AuditSuccessAsync(_audit, id, "InsuranceClaim", AuditActions.ClaimRejected, ct);

        return result.IsSuccess ? NoContent() : HandleFailure(result);
    }

    // =========================================================
    // PROCESS PAYMENT
    // =========================================================
    [HttpPut("{id:guid}/process-payment")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> ProcessPayment(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(new ProcessClaimPaymentCommand(id), ct);
        if (result.IsSuccess)
            await this.AuditSuccessAsync(_audit, id, "InsuranceClaim", AuditActions.ClaimPaymentProcessed, ct);
        return result.IsSuccess ? NoContent() : HandleFailure(result);
    }

    // =========================================================
    // GET CLAIM DETAILS
    // =========================================================
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ClaimDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var result = await _sender.Send(
            new GetClaimDetailsQuery(id, User.IsInRole("Customer") ? CurrentUserId : null), ct);
        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }

    // =========================================================
    // GET PENDING CLAIMS
    // =========================================================
    [HttpGet("pending")]
    [Authorize(Roles = "Dispatcher,Admin,SuperAdmin")]
    [ProducesResponseType(typeof(PagedResult<ClaimSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetPending(
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _sender.Send(
            new GetPendingClaimsQuery(pageNumber, pageSize), ct);
        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }

    // =========================================================
    // GET BY STATUS
    // =========================================================
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<ClaimSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetByStatus(
        [FromQuery] ClaimStatus status,
        CancellationToken ct,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _sender.Send(
            new GetClaimsByStatusQuery(
                status,
                pageNumber,
                pageSize,
                User.IsInRole("Customer") ? CurrentUserId : null), ct);
        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }
}

// =========================================================
// Request DTOs
// =========================================================

public sealed record ApproveClaimRequest(
    decimal ApprovedAmount,
    string Currency);

public sealed record RejectClaimRequest(
    string Reason);
