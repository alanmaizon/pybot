using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Contracts;

public sealed class CreateStudentRequest
{
    [Required]
    [StringLength(20, MinimumLength = 1)]
    public string StudentNumber { get; init; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string FirstName { get; init; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string LastName { get; init; } = string.Empty;
}
