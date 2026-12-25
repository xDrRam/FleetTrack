using System.ComponentModel.DataAnnotations;
using FleetTrack.Api.Domain;

namespace FleetTrack.Api.Endpoints;

public record CreateMachineRequest(
    [Required, StringLength(40)] string SerialNumber,
    [Required, StringLength(80)] string Name,
    [EnumDataType(typeof(MachineType))] MachineType Type,
    [Range(0, 100_000)] decimal EngineHours,
    [Range(0, 100_000)] decimal LastServiceHours,
    [Range(1, 10_000)] int ServiceIntervalHours) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (LastServiceHours > EngineHours)
            yield return new ValidationResult(
                "Last service hours cannot be greater than engine hours.", [nameof(LastServiceHours)]);
    }
}

public record CreateReadingRequest(
    [Range(0, 100_000)] decimal EngineHours,
    [Range(0, 100)] decimal FuelPercent,
    [Range(-50, 200)] decimal CoolantTempC);

public record CreateServiceRequest([Required, StringLength(500)] string Notes);
