using System.Security.Claims;

namespace CampusPulse.Api.Services;

public interface ICourseAccessService
{
    Task<bool> CanAccessCourseAsync(
        Guid courseId,
        ClaimsPrincipal user,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<Guid>> GetAccessibleCourseIdsAsync(
        ClaimsPrincipal user,
        CancellationToken cancellationToken);

    Task<Guid?> GetCourseIdForAlertAsync(Guid alertId, CancellationToken cancellationToken);
    Task<Guid?> GetCourseIdForSupportCaseAsync(Guid supportCaseId, CancellationToken cancellationToken);
    Task<bool> AssignStaffAsync(Guid courseId, string staffSubject, CancellationToken cancellationToken);
    Task<bool> RemoveStaffAsync(Guid courseId, string staffSubject, CancellationToken cancellationToken);
}
