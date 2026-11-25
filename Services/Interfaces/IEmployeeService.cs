using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;

namespace ConstructionProjectManagement.Services.Interfaces;

public interface IEmployeeService
{
    Task<HrResult<EmployeeListViewModel>> SearchAsync(string actorUserId, string? keyword = null,
        int? departmentId = null, bool? isActive = null, int page = 1, int pageSize = 20,
        CancellationToken cancellationToken = default);
    Task<HrResult<EmployeeEditViewModel>> GetEditAsync(int id, string actorUserId,
        CancellationToken cancellationToken = default);
    Task<HrResult<EmployeeFormOptions>> GetOptionsAsync(int? id, string actorUserId,
        CancellationToken cancellationToken = default);
    Task<HrResult<EmployeeSaveWarning>> SaveAsync(Employee employee, string actorUserId,
        CancellationToken cancellationToken = default);
}
