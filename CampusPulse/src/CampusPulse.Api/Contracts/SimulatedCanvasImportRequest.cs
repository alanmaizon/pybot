using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Contracts;

public sealed class SimulatedCanvasImportRequest
{
    [Required]
    [MinLength(1)]
    [MaxLength(500)]
    public List<SimulatedCanvasActivityRequest> Events { get; init; } = [];
}

public sealed class SimulatedCanvasActivityRequest
{
    [Required]
    [NotEmptyGuid]
    public Guid? StudentId { get; init; }

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string ExternalEventId { get; init; } = string.Empty;

    [Required]
    [StringLength(80, MinimumLength = 1)]
    public string ActivityType { get; init; } = string.Empty;

    [StringLength(200)]
    public string? ResourceTitle { get; init; }

    [Required]
    public DateTimeOffset? OccurredAtUtc { get; init; }
}
