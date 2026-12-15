using ConstructionProjectManagement.Models;

namespace ConstructionProjectManagement.Services.Interfaces;

public enum ContractValueRange { Below500Million, From500MillionTo2Billion, Above2Billion }

public interface IContractService
{
    Task<(IReadOnlyCollection<Contract> Items, int Total, int Page)> GetVisiblePageAsync(
        string userId, bool isAdmin, bool includeArchived, string? keyword, ContractStatus? status,
        ContractType? contractType, int page, int pageSize, CancellationToken cancellationToken = default,
        int? projectId = null, ContractValueRange? valueRange = null, int? effectiveYear = null);

    Task<IReadOnlyCollection<int>> GetVisibleEffectiveYearsAsync(
        string userId, bool isAdmin, CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Contract>> GetVisibleAsync(
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default,
        bool includeArchived = false);

    Task<Contract?> GetByIdAsync(
        int id,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error, Contract? Contract)> CreateAsync(
        Contract contract,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error)> UpdateAsync(
        Contract contract,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error)> ApproveAmendmentAsync(
        int amendmentId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error)> SubmitAmendmentAsync(
        int amendmentId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error)> ReviewAmendmentAsync(
        int amendmentId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error)> SubmitAsync(
        int contractId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error)> ReviewAsync(
        int contractId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error)> ApproveAsync(
        int contractId,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error)> RejectAsync(
        int contractId,
        string reason,
        string userId,
        bool isAdmin,
        CancellationToken cancellationToken = default);

    Task<(bool Succeeded, string? Error)> ArchiveAsync(int contractId, string reason, string userId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> RestoreAsync(int contractId, string userId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error, ContractAmendment? Amendment)> CreateAmendmentAsync(ContractAmendment amendment, string userId, bool isAdmin, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> RejectAmendmentAsync(int amendmentId, string reason, string userId, bool isAdmin, CancellationToken cancellationToken = default);
}
