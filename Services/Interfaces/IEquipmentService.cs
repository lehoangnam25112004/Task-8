using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;

namespace ConstructionProjectManagement.Services.Interfaces;

public interface IEquipmentService
{
    Task<EquipmentIndexViewModel> GetIndexAsync(EquipmentActorContext actor, CancellationToken cancellationToken = default);
    Task<EquipmentEditViewModel?> GetEditAsync(int id, EquipmentActorContext actor, CancellationToken cancellationToken = default);
    Task<EquipmentHistoryViewModel?> GetHistoryAsync(int id, EquipmentActorContext actor, CancellationToken cancellationToken = default);
    Task<EquipmentOptions> GetOptionsAsync(EquipmentActorContext actor, CancellationToken cancellationToken = default);
    Task<HrResult<int>> SaveAsync(EquipmentEditViewModel model, EquipmentActorContext actor, CancellationToken cancellationToken = default);
    Task<HrResult<int>> AssignAsync(EquipmentAssignmentViewModel model, EquipmentActorContext actor, CancellationToken cancellationToken = default);
    Task<HrResult<int>> ReturnAsync(EquipmentReturnViewModel model, EquipmentActorContext actor, CancellationToken cancellationToken = default);
    Task<HrResult<int>> LogMaintenanceAsync(EquipmentMaintenanceViewModel model, EquipmentActorContext actor, CancellationToken cancellationToken = default);
}

public sealed record EquipmentOptions(
    IReadOnlyCollection<Equipment> Equipment,
    IReadOnlyCollection<Project> Projects,
    IReadOnlyCollection<Models.Task> Tasks,
    IReadOnlyCollection<ApplicationUser> Users);
