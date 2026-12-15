using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;

namespace ConstructionProjectManagement.Services.Interfaces;

public interface IMaterialService
{
    Task<bool> CanReadCatalogAsync(string actorUserId, CancellationToken cancellationToken = default);
    Task<MaterialIndexViewModel> GetIndexAsync(string actorUserId, CancellationToken cancellationToken = default);
    Task<MaterialEditViewModel?> GetMaterialAsync(int id, string actorUserId, CancellationToken cancellationToken = default);
    Task<MaterialOptionsViewModel> GetOptionsAsync(string actorUserId, CancellationToken cancellationToken = default);
    Task<MaterialRequestDetailsViewModel?> GetRequestAsync(int id, string actorUserId, CancellationToken cancellationToken = default);
    Task<MaterialHistoryViewModel> GetHistoryAsync(string actorUserId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> SaveMaterialAsync(MaterialEditViewModel model,
        string actorUserId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> AdjustStockAsync(MaterialAdjustmentViewModel model,
        string actorUserId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> CreateRequestAsync(MaterialRequestCreateViewModel model,
        string actorUserId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> UpdateRequestAsync(MaterialRequestCreateViewModel model,
        string actorUserId, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> SetRequestStatusAsync(int requestId, MaterialRequestStatus status,
        string actorUserId, string concurrencyStamp, string? rejectionReason = null,
        CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> IssueRequestAsync(int requestId,
        string actorUserId, MaterialIssueViewModel model, CancellationToken cancellationToken = default);
}
