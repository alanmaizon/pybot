using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Services;

public sealed class EngagementRuleOptions
{
    [Range(1, 365)]
    public int AttendanceLookbackDays { get; set; } = 30;

    [Range(1, 100)]
    public int MinimumAttendanceSessions { get; set; } = 3;

    [Range(0.01, 1.0)]
    public double MinimumAttendanceRate { get; set; } = 0.75;

    [Range(1, 365)]
    public int LearningInactivityDays { get; set; } = 14;
}
