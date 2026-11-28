using System.Security.Claims;
using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.Services.Interfaces;

public interface IConstructionLogAccessService
{
    Task<IReadOnlySet<int>> GetAccessibleProjectIdsAsync(
        ClaimsPrincipal user, CancellationToken cancellationToken = default);
    Task<IReadOnlySet<string>> GetRolesAsync(
        ClaimsPrincipal user, CancellationToken cancellationToken = default);
    Task<bool> IsActiveUserAsync(
        ClaimsPrincipal user, CancellationToken cancellationToken = default);
    Task<bool> CanViewLogAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default);
    Task<bool> CanCreateLogAsync(
        ClaimsPrincipal user, int projectId, CancellationToken cancellationToken = default);
    Task<bool> CanEditLogAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default);
    Task<bool> CanSubmitLogAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default);
    Task<bool> CanReviewOrConfirmAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default);
    Task<bool> CanApproveAndLockAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default);
    Task<bool> CanReopenAsync(
        ClaimsPrincipal user, ConstructionLog log, CancellationToken cancellationToken = default);
}
