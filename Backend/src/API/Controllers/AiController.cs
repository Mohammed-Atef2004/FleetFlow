using Application.Features.Ai.Queries.AskFleetAssistant;
using Application.Features.Claims.Commands.ExtractClaimDocument;
using Application.Features.Claims.Queries.ClaimRisk;
using Application.Features.Inventory.Queries.DemandForecast;
using Application.Features.Shipment.Queries.PredictEta;
using Application.Features.Vehicle.Queries.FuelAnomalies;
using Application.Features.Vehicle.Queries.MaintenanceForecast;
using Application.Common.Ai;
using API.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace API.Controllers;

/// <summary>
/// AI-enhanced analytical endpoints. Every feature computes a deterministic
/// baseline first; the OpenAI call is optional enrichment, so the endpoints
/// keep working (with <c>aiUsed = false</c>) when the provider is disabled.
/// </summary>
[ApiController]
[Authorize(Roles = "Dispatcher,Admin,SuperAdmin")]
[EnableRateLimiting(RateLimitPolicies.Ai)]
[Route("api/ai")]
public sealed class AiController : ApiController
{
    private readonly IAiService _aiService;

    public AiController(ISender sender, IAiService aiService) : base(sender)
    {
        _aiService = aiService;
    }

    [HttpGet("status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetStatus() => Ok(new
    {
        baselineAnalyticsAvailable = true,
        optionalAiNarrativeAvailable = _aiService.IsConfigured
    });

    [HttpGet("maintenance-forecast")]
    [ProducesResponseType(typeof(MaintenanceForecastDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMaintenanceForecast(
        [FromQuery] Guid? vehicleId,
        CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new GetMaintenanceForecastQuery(vehicleId),
            cancellationToken);

        return result.IsFailure ? HandleFailure(result) : Ok(result.Value);
    }

    [HttpGet("fuel-anomalies")]
    [ProducesResponseType(typeof(FuelAnomalyReportDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFuelAnomalies(
        [FromQuery] Guid? vehicleId,
        [FromQuery] int lookbackDays = 90,
        CancellationToken cancellationToken = default)
    {
        var result = await _sender.Send(
            new DetectFuelAnomaliesQuery(vehicleId, lookbackDays),
            cancellationToken);

        return result.IsFailure ? HandleFailure(result) : Ok(result.Value);
    }

    [HttpGet("inventory/demand-forecast")]
    [ProducesResponseType(typeof(InventoryDemandForecastDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDemandForecast(
        [FromQuery] Guid? inventoryItemId,
        [FromQuery] int lookbackDays = 90,
        [FromQuery] int horizonDays = 30,
        CancellationToken cancellationToken = default)
    {
        var result = await _sender.Send(
            new ForecastInventoryDemandQuery(inventoryItemId, lookbackDays, horizonDays),
            cancellationToken);

        return result.IsFailure ? HandleFailure(result) : Ok(result.Value);
    }

    [HttpGet("shipments/{id:guid}/eta")]
    [ProducesResponseType(typeof(ShipmentEtaPredictionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PredictEta(Guid id, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new PredictShipmentEtaQuery(id),
            cancellationToken);

        return result.IsFailure ? HandleFailure(result) : Ok(result.Value);
    }

    [HttpGet("claims/{id:guid}/risk")]
    [ProducesResponseType(typeof(ClaimRiskAssessmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetClaimRisk(Guid id, CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new GetClaimRiskQuery(id),
            cancellationToken);

        return result.IsFailure ? HandleFailure(result) : Ok(result.Value);
    }

    [HttpPost("claims/extract-document")]
    [ProducesResponseType(typeof(ExtractedClaimDocumentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<IActionResult> ExtractClaimDocument(
        [FromBody] ExtractClaimDocumentRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new ExtractClaimDocumentCommand(
                request.FileName,
                request.ContentType,
                request.ContentBase64,
                request.ClaimId),
            cancellationToken);

        return result.IsFailure ? HandleFailure(result) : Ok(result.Value);
    }

    [HttpPost("assistant")]
    [ProducesResponseType(typeof(FleetAssistantAnswerDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> AskAssistant(
        [FromBody] AskFleetAssistantRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _sender.Send(
            new AskFleetAssistantQuery(request.Question),
            cancellationToken);

        return result.IsFailure ? HandleFailure(result) : Ok(result.Value);
    }
}

public sealed record AskFleetAssistantRequest(string Question);

public sealed record ExtractClaimDocumentRequest(
    string FileName,
    string ContentType,
    string ContentBase64,
    Guid? ClaimId = null);
