using System.ComponentModel.DataAnnotations;

namespace CampusPulse.Api.Contracts;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter)]
public sealed class NotEmptyGuidAttribute : ValidationAttribute
{
    public override bool IsValid(object? value) =>
        value is null || value is Guid guid && guid != Guid.Empty;
}
