using System.Security.Claims;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class ProjectResourceService(
    ApplicationDbContext db, IEquipmentService equipmentService, IConstructionLogAccessService logAccess)
{
    public async Task<(IReadOnlyCollection<ProjectMaterialRow>? Materials, IReadOnlyCollection<ProjectEquipmentRow> Equipment,
        bool CanSeeQuantities)?> GetAsync(int projectId, ClaimsPrincipal principal, CancellationToken ct = default)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return null;
        var actor = await EquipmentActorContext.LoadAsync(db, userId, ct);
        if (actor is null || !actor.CanViewProject(projectId)) return null;

        var workerOnly = actor.Roles.Contains(RoleNames.Worker) && !actor.HasRole(
            RoleNames.Admin, RoleNames.ProjectDirector, RoleNames.ProjectManager, RoleNames.SiteManager,
            RoleNames.SupervisingEngineer, RoleNames.MaterialsStaff, RoleNames.ClientRepresentative);
        var restrictedWorker = actor.Roles.Contains(RoleNames.Worker) && !actor.HasRole(
            RoleNames.Admin, RoleNames.ProjectDirector, RoleNames.ProjectManager, RoleNames.SiteManager,
            RoleNames.SupervisingEngineer, RoleNames.MaterialsStaff);
        var clientOnly = actor.Roles.Contains(RoleNames.ClientRepresentative) && !actor.Roles.Any(role =>
            role != RoleNames.ClientRepresentative && RoleNames.All.Contains(role));
        var logs = await db.ConstructionLogs.AsNoTracking().Where(log => log.ProjectId == projectId &&
            (log.Status == ConstructionLogStatus.Confirmed || log.Status == ConstructionLogStatus.Locked))
            .ToListAsync(ct);
        var visibleIds = new List<int>();
        foreach (var log in logs)
            if (await logAccess.CanViewLogAsync(principal, log, ct)) visibleIds.Add(log.Id);

        var index = await equipmentService.GetIndexAsync(actor, ct);
        var assignments = db.EquipmentAssignments.AsNoTracking().Include(item => item.Equipment)
            .Include(item => item.AssignedTo).Include(item => item.Project)
            .Where(item => item.ProjectId == projectId);
        if (workerOnly) assignments = assignments.Where(item => item.AssignedToId == userId);
        var assignmentRows = await assignments.OrderByDescending(item => item.HandedOverAt).ToListAsync(ct);
        var assignmentIds = assignmentRows.Select(item => item.Id).ToHashSet();
        var hours = await db.ConstructionLogEquipments.AsNoTracking()
            .Where(item => visibleIds.Contains(item.ConstructionLogId) && item.EquipmentAssignmentId != null &&
                assignmentIds.Contains(item.EquipmentAssignmentId.Value))
            .Select(item => new { item.EquipmentAssignmentId, item.EquipmentId, item.OperatingHours, item.DowntimeHours })
            .ToListAsync(ct);
        var equipment = assignmentRows.Select(item => new ProjectEquipmentRow(item,
            hours.Where(row => row.EquipmentAssignmentId == item.Id && row.EquipmentId == item.EquipmentId).Sum(row => row.OperatingHours),
            hours.Where(row => row.EquipmentAssignmentId == item.Id && row.EquipmentId == item.EquipmentId).Sum(row => row.DowntimeHours),
            index.ReturnAssignmentIds.Contains(item.Id))).ToArray();

        if (clientOnly) return (null, equipment, false);
        var access = await MaterialAccess.LoadAsync(db, userId, ct);
        if (!access.CanReadCatalog || !access.CanViewProject(projectId)) return (null, equipment, false);
        var canSeeQuantities = access.CanSeeStock;
        var transactions = canSeeQuantities
            ? await db.MaterialTransactions.AsNoTracking().Include(item => item.Material)
                .Where(item => item.ProjectId == projectId && item.Type == MaterialTransactionType.Issue).ToListAsync(ct)
            : [];
        var usageQuery = db.ConstructionLogMaterials.AsNoTracking().Include(row => row.Material)
            .Where(row => visibleIds.Contains(row.ConstructionLogId) &&
                (row.UsageType == "Tiêu thụ thi công" || row.UsageType == "Hao hụt / Không đạt"));
        if (restrictedWorker)
            usageQuery = usageQuery.Where(row => row.MaterialTransaction != null &&
                row.MaterialTransaction.ProjectId == projectId && row.MaterialId == row.MaterialTransaction.MaterialId &&
                row.MaterialTransaction.Task != null && row.MaterialTransaction.Task.ProjectId == projectId &&
                row.MaterialTransaction.Task.Assignments.Any(assignment => assignment.UserId == userId));
        var usage = await usageQuery.ToListAsync(ct);
        static string UnitKey(string value) => value.Trim().Normalize().ToUpperInvariant();
        var results = new List<ProjectMaterialRow>();
        var ids = transactions.Select(item => item.MaterialId)
            .Concat(usage.Where(item => item.MaterialId.HasValue).Select(item => item.MaterialId!.Value)).Distinct();
        foreach (var id in ids)
        {
            var material = transactions.FirstOrDefault(item => item.MaterialId == id)?.Material ??
                usage.First(item => item.MaterialId == id).Material!;
            var issued = transactions.Where(item => item.MaterialId == id).Sum(item => Math.Abs(item.Quantity));
            var lines = usage.Where(item => item.MaterialId == id).ToArray();
            var unit = UnitKey(material.Unit);
            var used = lines.Where(item => UnitKey(item.Unit) == unit).Sum(item => item.QuantityUsed);
            var mismatch = lines.Any(item => UnitKey(item.Unit) != unit);
            results.Add(new(material.MaterialCode, material.Name, material.Unit, material.Category,
                canSeeQuantities ? issued : null, canSeeQuantities ? used : null,
                canSeeQuantities && !mismatch ? issued - used : null, mismatch, false));
            foreach (var group in lines.Where(item => UnitKey(item.Unit) != unit).GroupBy(item => UnitKey(item.Unit)))
                results.Add(new(material.MaterialCode, material.Name, group.First().Unit, material.Category,
                    null, canSeeQuantities ? group.Sum(item => item.QuantityUsed) : null, null, true, false));
        }
        foreach (var group in usage.Where(item => !item.MaterialId.HasValue)
                     .GroupBy(item => (Name: HrText.NormalizeName(item.MaterialNameSnapshot), Unit: UnitKey(item.Unit))))
        {
            var first = group.First();
            var used = group.Sum(item => item.QuantityUsed);
            results.Add(new(null, first.MaterialNameSnapshot, first.Unit, null, canSeeQuantities ? 0 : null,
                canSeeQuantities ? used : null, canSeeQuantities ? -used : null, false, true));
        }
        return (results.OrderBy(row => row.Code ?? row.Name).ThenBy(row => row.Unit).ToArray(), equipment, canSeeQuantities);
    }
}
