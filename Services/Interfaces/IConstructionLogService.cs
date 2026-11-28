using System.Security.Claims;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;

namespace ConstructionProjectManagement.Services.Interfaces;

public interface IConstructionLogService
{
    Task<(bool Succeeded, string? Error)> SaveAsync(
        ConstructionLogEditViewModel model, string userId,
        CancellationToken cancellationToken = default);

    Task<ConstructionLogPageViewModel> GetPagedLogsAsync(
        ClaimsPrincipal user, ConstructionLogFilterViewModel filter,
        CancellationToken cancellationToken = default);
    Task<ConstructionLog?> GetLogDetailsAsync(
        ClaimsPrincipal user, int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<ConstructionLogSelectOption>> GetAvailableProjectDocumentsAsync(
        ClaimsPrincipal user, CancellationToken cancellationToken = default);
    Task<ConstructionLogSaveResult> SaveDraftAsync(
        ClaimsPrincipal user, ConstructionLogEditViewModel model,
        CancellationToken cancellationToken = default);
    Task<ConstructionLogSaveResult> TransitionStatusAsync(
        ClaimsPrincipal user, int logId, LogWorkflowAction action, string? reason,
        CancellationToken cancellationToken = default);
    Task<ConstructionLogFileResult?> GetAttachmentFileAsync(
        ClaimsPrincipal user, int logId, int? attachmentId, bool download,
        CancellationToken cancellationToken = default);
}
