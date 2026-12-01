using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Contracts;

public sealed class UpdateSupportCaseStatusRequest
{
    [Required]
    [RegularExpression(
        "^(?i:open|inprogress|closed)$",
        ErrorMessage = "Status must be Open, InProgress, or Closed.")]
    public string Status { get; init; } = string.Empty;
}
