using Application.Features.Dashboard.Queries.GetSummary;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Read-only aggregates for the control-tower dashboard. Kept separate from
/// the resource controllers because the payload spans several bounded contexts.
/// </summary>
[ApiController]
[Authorize(Roles = "Dispatcher,Admin,SuperAdmin")]
[Route("api/dashboard")]
public sealed class DashboardController : ApiController
{
    public DashboardController(ISender sender) : base(sender)
    {
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(DashboardSummaryResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new GetDashboardSummaryQuery(), cancellationToken);

        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }
}
