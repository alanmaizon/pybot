using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Contracts;

public sealed class CreateAttendanceRequest
{
    [Required]
    [NotEmptyGuid]
    public Guid? StudentId { get; init; }

    [Required]
    public DateOnly? SessionDate { get; init; }

    [Required]
    [RegularExpression(
        "^(?i:present|absent|late|excused)$",
        ErrorMessage = "Status must be Present, Absent, Late, or Excused.")]
    public string Status { get; init; } = string.Empty;
}
