using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Services;

public sealed class EngagementEvaluationScheduleOptions
{
    [Range(1, 1440)]
    public int IntervalMinutes { get; set; } = 60;
}
