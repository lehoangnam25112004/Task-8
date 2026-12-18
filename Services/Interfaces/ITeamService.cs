using ConstructionProjectManagement.ViewModels;

namespace ConstructionProjectManagement.Services.Interfaces;

public interface ITeamService
{
    Task<HrResult<TeamProjectIndexViewModel>> GetProjectsForUserAsync(string actorUserId, string? keyword = null,
        int? projectId = null, bool? isActive = null, int page = 1, CancellationToken cancellationToken = default);
    Task<HrResult<TeamProjectDetailViewModel>> GetProjectTeamsForUserAsync(string actorUserId, int? projectId,
        string? keyword = null, bool? isActive = null, int page = 1, CancellationToken cancellationToken = default);
    Task<HrResult<TeamIndexViewModel>> GetTeamsForUserAsync(string actorUserId, string? keyword = null,
        int? projectId = null, bool? isActive = null, int page = 1, CancellationToken cancellationToken = default);
    Task<HrResult<TeamFormData>> GetFormAsync(int? id, string actorUserId,
        CancellationToken cancellationToken = default);
    Task<HrResult<int>> SaveTeamAsync(TeamEditViewModel model, string actorUserId,
        CancellationToken cancellationToken = default);
    Task<HrResult<int>> AddMemberAsync(TeamMemberAddViewModel model, string actorUserId,
        CancellationToken cancellationToken = default);
    Task<HrResult<int>> RemoveMemberAsync(int teamMemberId, string actorUserId,
        CancellationToken cancellationToken = default);
}
