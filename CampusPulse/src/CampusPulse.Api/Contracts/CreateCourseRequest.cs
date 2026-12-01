using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Contracts;

public sealed class CreateCourseRequest
{
    [Required]
    [StringLength(20, MinimumLength = 1)]
    public string Code { get; init; } = string.Empty;

    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Title { get; init; } = string.Empty;
}
