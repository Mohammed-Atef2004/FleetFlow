using Application.Features.Invoices.Commands.AddItem;
using Application.Features.Invoices.Commands.Cancel;
using Application.Features.Invoices.Commands.Create;
using Application.Features.Invoices.Commands.Issue;
using Application.Features.Invoices.Commands.Pay;
using Application.Features.Invoices.Queries.GetAll;
using Application.Features.Invoices.Queries.GetById;
using Application.Features.Users;
using Application.Features.Users.Services;
using Domain.Invoices.ValueObjects;
using Domain.SharedKernel;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace API.Controllers;

/// <summary>
/// Invoice endpoints. The invoice id always comes from the route and is
/// converted to <see cref="InvoiceId"/> explicitly - binding it straight from
/// the route would be treated as a body parameter and produce 415 for a GET.
/// </summary>
[ApiController]
[Authorize(Roles = "Customer,Dispatcher,Admin,SuperAdmin")]
[Route("api/invoices")]
public sealed class InvoiceController : ApiController
{
    private readonly IAuditService _audit;
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue("domain_user_id")!);
    public InvoiceController(ISender sender, IAuditService audit) : base(sender)
    {
        _audit = audit;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<InvoiceSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        CancellationToken cancellationToken,
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await _sender.Send(
            new GetAllInvoicesQuery(pageNumber, pageSize, User.IsInRole("Customer") ? CurrentUserId : null), cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }

    [HttpGet("{invoiceId:guid}")]
    [ProducesResponseType(typeof(GetInvoiceByIdResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetById(Guid invoiceId, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new GetInvoiceByIdQuery(InvoiceId.From(invoiceId), User.IsInRole("Customer") ? CurrentUserId : null),
            cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }

    [HttpPost]
    [Authorize(Roles = "Dispatcher,Admin,SuperAdmin")]
    [ProducesResponseType(typeof(InvoiceId), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create([FromBody] CreateInvoiceRequest? request, CancellationToken cancellationToken)
    {
        if (request?.ShipmentId is null)
            return BadRequest(new { error = "A shipment is required to create an invoice." });
        var result = await _sender.Send(new CreateInvoiceCommand(request?.ShipmentId), cancellationToken);

        if (result.IsFailure)
            return HandleFailure(result);

        await this.AuditSuccessAsync(_audit, result.Value.Id, "Invoice", AuditActions.InvoiceCreated, cancellationToken);

        return CreatedAtAction(
            nameof(GetById),
            new { invoiceId = result.Value.Id },
            result.Value);
    }

    [HttpPost("{invoiceId:guid}/add-item")]
    [Authorize(Roles = "Dispatcher,Admin,SuperAdmin")]
    public async Task<IActionResult> AddItem(
        Guid invoiceId,
        [FromBody] AddInvoiceItemRequest request,
        CancellationToken cancellationToken)
    {
        var command = new AddInvoiceItemCommand(
            InvoiceId.From(invoiceId),
            request.Description,
            request.Price,
            request.Quantity);

        var result = await _sender.Send(command, cancellationToken);

        if (result.IsSuccess)
            await this.AuditSuccessAsync(_audit, invoiceId, "Invoice", AuditActions.InvoiceItemAdded, cancellationToken);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }

    [HttpPost("{invoiceId:guid}/issue")]
    [Authorize(Roles = "Dispatcher,Admin,SuperAdmin")]
    public async Task<IActionResult> Issue(Guid invoiceId, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new IssueInvoiceCommand(InvoiceId.From(invoiceId)),
            cancellationToken);

        if (result.IsSuccess)
            await this.AuditSuccessAsync(_audit, invoiceId, "Invoice", AuditActions.InvoiceIssued, cancellationToken);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }

    [HttpPost("{invoiceId:guid}/pay")]
    [Authorize(Roles = "Admin,SuperAdmin")]
    public async Task<IActionResult> Pay(Guid invoiceId, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new PayInvoiceCommand(InvoiceId.From(invoiceId)),
            cancellationToken);

        if (result.IsSuccess)
            await this.AuditSuccessAsync(_audit, invoiceId, "Invoice", AuditActions.InvoicePaid, cancellationToken);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }

    [HttpPost("{invoiceId:guid}/cancel")]
    [Authorize(Roles = "Dispatcher,Admin,SuperAdmin")]
    public async Task<IActionResult> Cancel(Guid invoiceId, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new CancelInvoiceCommand(InvoiceId.From(invoiceId)),
            cancellationToken);

        if (result.IsSuccess)
            await this.AuditSuccessAsync(_audit, invoiceId, "Invoice", AuditActions.InvoiceCancelled, cancellationToken);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }
}

public sealed class AddInvoiceItemRequest
{
    public string Description { get; set; } = default!;
    public decimal Price { get; set; }
    public int Quantity { get; set; }
}

public sealed record CreateInvoiceRequest(Guid? ShipmentId);
