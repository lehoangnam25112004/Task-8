using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;

namespace ConstructionProjectManagement.Services.Interfaces;

public interface IDepartmentService
{
    Task<HrResult<IReadOnlyList<Department>>> GetAllAsync(string actorUserId, bool includeInactive = false,
        CancellationToken cancellationToken = default);
    Task<HrResult<DepartmentFormViewModel>> GetByIdAsync(int id, string actorUserId,
        CancellationToken cancellationToken = default);
    Task<HrResult<int>> SaveAsync(DepartmentFormViewModel model, string actorUserId,
        CancellationToken cancellationToken = default);
    Task<HrResult<int>> ToggleStatusAsync(int id, string actorUserId,
        CancellationToken cancellationToken = default);
}
