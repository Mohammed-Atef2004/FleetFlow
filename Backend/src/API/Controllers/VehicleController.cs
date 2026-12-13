using Application.Features.Vehicle.Commands.CompleteMaintenance;
using Application.Features.Vehicle.Commands.RecordFuelConsumption;
using Application.Features.Vehicle.Commands.RegisterNewVehicle;
using Application.Features.Vehicle.Commands.RescheduleMaintenance;
using Application.Features.Vehicle.Commands.RetireVehicle;
using Application.Features.Vehicle.Commands.ScheduleMaintenance;
using Application.Features.Vehicle.Commands.UpdateVehicleStatus;
using Application.Features.Vehicle.Queries.GetAll;
using Application.Features.Vehicle.Queries.GetById;
using Domain.SharedKernel;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

[Authorize(Roles = "Dispatcher,Admin,SuperAdmin")]
public class VehiclesController : ApiController
{
    public VehiclesController(ISender sender) : base(sender)
    {
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
    {
        var query = new GetAllVehiclesQuery(pageNumber, pageSize, status);
        var result = await _sender.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetVehicleDetails(Guid id, CancellationToken ct)
    {
        var query = new GetVehicleDetailsQuery(id);
        var result = await _sender.Send(query, ct);

        return result.IsSuccess ? Ok(result.Value) : HandleFailure(result);
    }

    [HttpPost]
    public async Task<IActionResult> Register([FromBody] RegisterNewVehicleCommand command, CancellationToken ct)
    {
        var result = await _sender.Send(command, ct);

        if (result.IsFailure)
            return HandleFailure(result);

        return Ok(result.Value);
    }

    [HttpPost("{id:guid}/maintenance")]
    public async Task<IActionResult> ScheduleMaintenance(Guid id, [FromBody] ScheduleMaintenanceRequest request, CancellationToken ct)
    {
        var command = new ScheduleMaintenanceCommand(id, request.ScheduledDate, request.Description);
        var result = await _sender.Send(command, ct);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }

    /// <summary>Move a not-yet-performed maintenance schedule to a new date.</summary>
    [HttpPatch("{id:guid}/maintenance/{scheduleId:guid}")]
    public async Task<IActionResult> RescheduleMaintenance(
        Guid id,
        Guid scheduleId,
        [FromBody] RescheduleMaintenanceRequest request,
        CancellationToken ct)
    {
        var command = new RescheduleMaintenanceCommand(id, scheduleId, request.NewDate);
        var result = await _sender.Send(command, ct);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }

    /// <summary>Marks a maintenance schedule as performed and returns the vehicle to service.</summary>
    [HttpPost("{id:guid}/maintenance/{scheduleId:guid}/complete")]
    public async Task<IActionResult> CompleteMaintenance(
        Guid id,
        Guid scheduleId,
        [FromBody] CompleteMaintenanceRequest? request,
        CancellationToken ct)
    {
        var command = new CompleteMaintenanceCommand(id, scheduleId, request?.Remarks);
        var result = await _sender.Send(command, ct);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }

    [HttpPost("{id:guid}/fuel")]
    public async Task<IActionResult> RecordFuel(Guid id, [FromBody] RecordFuelConsumptionRequest request, CancellationToken ct)
    {
        var command = new RecordFuelConsumptionCommand(id, request.Liters, request.OdometerReading);
        var result = await _sender.Send(command, ct);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateStatusRequest request, CancellationToken ct)
    {
        var command = new UpdateVehicleStatusCommand(id, request.NewStatus);
        var result = await _sender.Send(command, ct);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }

    [HttpPost("{id:guid}/retire")]
    public async Task<IActionResult> Retire(Guid id, CancellationToken ct)
    {
        var command = new RetireVehicleCommand(id);
        var result = await _sender.Send(command, ct);

        return result.IsSuccess ? Ok() : HandleFailure(result);
    }
}

#region Requests DTOs

public record ScheduleMaintenanceRequest(DateTime ScheduledDate, string Description);
public record RescheduleMaintenanceRequest(DateTime NewDate);
public record CompleteMaintenanceRequest(string? Remarks);
public record RecordFuelConsumptionRequest(decimal Liters, decimal OdometerReading);
public record UpdateStatusRequest(Domain.Vehicles.Enums.VehicleStatus NewStatus);

#endregion
