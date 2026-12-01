using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Contracts;

public sealed class AddSupportActionRequest
{
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string Note { get; init; } = string.Empty;
}
