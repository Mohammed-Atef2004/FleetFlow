using API.Errors;
using Application.Features.Users.Commands.Profile;
using Application.Features.Users.Commands.Profile.ChangeEmail;
using Application.Features.Users.Commands.Profile.ChangePassword;
using Application.Features.Users.Commands.Profile.SetPhoneNumber;
using Application.Features.Users.Queries.GetUserById;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using API.Security;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly IMediator _mediator;

    public ProfileController(IMediator mediator)
    {
        _mediator = mediator;
    }

    // Read "domain_user_id" from the token instead of sub
    // because sub holds the IdentityId (string), not the domain Guid
    private Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue("domain_user_id")
        ?? throw new UnauthorizedAccessException("User ID not found in claims"));

    [HttpPut("change-name")]
    public async Task<IActionResult> ChangeName(
        [FromBody] ChangeNameRequest request,
        CancellationToken cancellationToken)
    {
        var command = new ChangeNameCommand(
            CurrentUserId,
            request.FirstName,
            request.LastName);

        var result = await _mediator.Send(command, cancellationToken);

        return result.IsSuccess ? Ok() : this.ToProblemResult(result.Error);
    }

    [HttpPost("change-email")]
    [EnableRateLimiting(RateLimitPolicies.EmailChange)]
    public async Task<IActionResult> ChangeEmail(
        [FromBody] ChangeEmailRequest request,
        CancellationToken cancellationToken)
    {
        var command = new ChangeEmailCommand(
            CurrentUserId,
            request.NewEmail,
            request.CurrentPassword,
            request.TwoFactorCode);

        var result = await _mediator.Send(command, cancellationToken);

        if (result.IsSuccess)
            return Ok("A confirmation link has been sent to your new email.");

        return this.ToProblemResult(result.Error);
    }

    [HttpPut("change-password")]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        var command = new ChangePasswordCommand(
            CurrentUserId,
            request.CurrentPassword,
            request.NewPassword,
            request.TwoFactorCode);

        var result = await _mediator.Send(command, cancellationToken);

        return result.IsSuccess ? Ok() : this.ToProblemResult(result.Error);
    }

    [HttpPut("set-phone-number")]
    public async Task<IActionResult> SetPhoneNumber(
        [FromBody] SetPhoneNumberRequest request,
        CancellationToken cancellationToken)
    {
        var command = new SetPhoneNumberCommand(
            CurrentUserId,
            request.NewPhoneNumber,
            request.CurrentPassword,
            request.TwoFactorCode);

        var result = await _mediator.Send(command, cancellationToken);

        return result.IsSuccess ? Ok() : this.ToProblemResult(result.Error);
    }

    [HttpGet]
    public async Task<IActionResult> GetProfileData(CancellationToken ct)
    {
        var query = new GetUserByIdQuery(CurrentUserId);
        var result = await _mediator.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : this.ToProblemResult(result.Error);
    }
}

public sealed record ChangeNameRequest(
    string FirstName,
    string LastName);

public sealed record ChangeEmailRequest(
    string NewEmail,
    string CurrentPassword,
    string? TwoFactorCode);

public sealed record ChangePasswordRequest(
    string CurrentPassword,
    string NewPassword,
    string? TwoFactorCode);

public sealed record SetPhoneNumberRequest(
    string NewPhoneNumber,
    string CurrentPassword,
    string? TwoFactorCode);
