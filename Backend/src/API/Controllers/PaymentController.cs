using Application.Features.Payments;
using Application.Features.Payments.Queries;
using Application.Payments.Commands.ProcessPayment;
using Application.Payments.Commands.RefundPayment;
using Application.Features.Users;
using Application.Features.Users.Services;
using Application.Features.Payments.Commands.StartCheckout;
using Application.Common.Payments;
using Domain.SharedKernel;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Json;

namespace API.Controllers;

[ApiController]
[Authorize(Roles = "Customer,Admin,SuperAdmin")]
[Route("api/payments")]
public sealed class PaymentsController : ApiController
{
    private readonly IAuditService _audit;
    private readonly IWebHostEnvironment _environment;
    private readonly StripeSettings _stripeSettings;
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue("domain_user_id")!);
    public PaymentsController(ISender sender, IAuditService audit, IWebHostEnvironment environment,
        IOptions<StripeSettings> stripeSettings) : base(sender)
    {
        _audit = audit;
        _environment = environment;
        _stripeSettings = stripeSettings.Value;
    }

    [HttpGet("capabilities")]
    public IActionResult GetCapabilities() => Ok(new
    {
        stripeCheckoutAvailable = _stripeSettings.IsConfigured,
        demoSimulatorAvailable = _environment.IsDevelopment() || _environment.IsEnvironment("Demo")
    });

    // =========================================================
    // PROCESS PAYMENT
    // =========================================================
    [HttpPost("process")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> ProcessPayment(
        [FromBody] ProcessPaymentCommand command,
        CancellationToken ct)
    {
        if (!_environment.IsDevelopment() && !_environment.IsEnvironment("Demo"))
            return Conflict(new { error = "Manual payment simulation is available only in Demo or Development." });

        var result = await _sender.Send(command, ct);

        if (result.IsFailure)
            return HandleFailure(result);

        await this.AuditSuccessAsync(_audit, result.Value, "Payment", AuditActions.PaymentProcessed, ct);

        return Created($"/api/payments/{result.Value}", new { id = result.Value });
    }

    [HttpPost("invoices/{invoiceId:guid}/checkout")]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> StartInvoiceCheckout(Guid invoiceId, CancellationToken ct)
    {
        var result = await _sender.Send(new StartInvoiceCheckoutCommand(invoiceId, CurrentUserId), ct);
        if (result.IsFailure) return HandleFailure(result);
        await this.AuditSuccessAsync(_audit, result.Value.PaymentId, "Payment", "Payment.CheckoutStarted", ct);
        return Ok(result.Value);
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

[ApiController]
[AllowAnonymous]
[Route("api/webhooks/stripe")]
public sealed class StripeWebhookController : ControllerBase
{
    private readonly IStripePaymentService _stripe;
    public StripeWebhookController(IStripePaymentService stripe) => _stripe = stripe;

    [HttpPost]
    [RequestSizeLimit(1024 * 1024)]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        if (!Request.Headers.TryGetValue("Stripe-Signature", out var signature))
            return BadRequest(new { error = "Missing Stripe signature." });
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(cancellationToken);
        try
        {
            return await _stripe.HandleWebhookAsync(payload, signature.ToString(), cancellationToken)
                ? Ok()
                : BadRequest(new { error = "Invalid or unmatched Stripe event." });
        }
        catch (InvalidOperationException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "Payment webhook is not configured." });
        }
        catch (JsonException)
        {
            return BadRequest(new { error = "Invalid Stripe event payload." });
        }
    }
}
