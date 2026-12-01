using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Contracts;

public sealed class CreateSupportCaseRequest
{
    [Required]
    [StringLength(500, MinimumLength = 1)]
    public string Summary { get; init; } = string.Empty;
}
