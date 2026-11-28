using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;

namespace ConstructionProjectManagement.Services.Interfaces;

public interface IQualityService
{
    Task<(bool Succeeded, string? Error)> CreateIncidentAsync(
        IncidentCreateViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> CreateRfiAsync(
        RfiCreateViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> RespondRfiAsync(
        int id, RfiRespondViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> CreateInspectionAsync(
        InspectionCreateViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> RecordInspectionAsync(
        int id, InspectionResultViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> UpdateIncidentAsync(
        int id, IncidentActionViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> UpdateRfiAsync(
        int id, RfiActionViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> LinkDocumentAsync(
        QualityDocumentLinkViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> AcceptInspectionAsync(
        int id, AcceptanceViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> SavePunchItemAsync(
        PunchListViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> AssignAcceptanceAsync(
        int id, InspectionAssignmentViewModel model, string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
}
