using System.Security.Claims;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class ResourceReportService(ApplicationDbContext db, IConstructionLogAccessService logAccess, TimeProvider clock)
{
    public async Task<(ResourceReportViewModel? Data, string? Error)> GetAsync(
        ResourceReportFilter filter, string userId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null) return await GetCoreAsync(filter, userId, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(filter, userId, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    private async Task<(ResourceReportViewModel? Data, string? Error)> GetCoreAsync(
        ResourceReportFilter filter, string userId, CancellationToken ct)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !ProgressReportService.CanViewLive(access) || !access.CanViewProject(filter.ProjectId))
            return (null, "Không có quyền xem báo cáo nguồn lực trong dự án này.");
        if (filter.StartDate == default || filter.EndDate == default || filter.StartDate.Date == DateTime.MinValue.Date ||
            filter.StartDate.Date > filter.EndDate.Date || filter.EndDate.Date == DateTime.MaxValue.Date)
            return (null, "Kỳ báo cáo không hợp lệ.");

        var start = filter.StartDate.Date;
        var end = filter.EndDate.Date.AddDays(1);
        var startUtc = Task12Rules.DateToUtc(start);
        var endUtc = Task12Rules.DateToUtc(end);
        var project = await db.Projects.AsNoTracking().SingleAsync(x => x.Id == filter.ProjectId, ct);
        var full = access.IsManager || access.Has(RoleNames.SiteManager) || access.Has(RoleNames.SupervisingEngineer);
        var materials = access.Has(RoleNames.MaterialsStaff);
        var worker = access.Has(RoleNames.Worker);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)]));
        var logs = await db.ConstructionLogs.AsNoTracking()
            .Where(x => x.ProjectId == project.Id && x.LogDate >= start && x.LogDate < end &&
                (x.Status == ConstructionLogStatus.Confirmed || x.Status == ConstructionLogStatus.Locked))
            .OrderBy(x => x.LogDate).ThenBy(x => x.Id).ToArrayAsync(ct);
        var visibleLogIds = new List<int>();
        foreach (var log in logs)
            if (await logAccess.CanViewLogAsync(principal, log, ct)) visibleLogIds.Add(log.Id);
        var rows = new List<ResourceQuantityRow>();

        if (full)
        {
            var workforce = await db.ConstructionLogWorkforces.AsNoTracking()
                .Where(x => visibleLogIds.Contains(x.ConstructionLogId))
                .Select(x => new { x.Id, x.ConstructionLogId, x.ConstructionLog.RowVersion, x.RoleOrTrade, x.Headcount, x.ConstructionLog.LogDate }).ToArrayAsync(ct);
            rows.AddRange(workforce.Select(x => new ResourceQuantityRow("Nhật ký nhân lực", x.RoleOrTrade,
                "lượt người theo nhật ký", x.Headcount, x.LogDate, ResourceSourceKind.Workforce, x.Id, x.ConstructionLogId, x.RowVersion)));
        }

        var activities = db.ConstructionLogActivities.AsNoTracking()
            .Where(x => visibleLogIds.Contains(x.ConstructionLogId) && x.ActualQuantity.HasValue);
        if (!full)
            activities = activities.Where(x => worker && x.Task != null && x.Task.ProjectId == project.Id &&
                x.Task.Assignments.Any(a => a.UserId == userId));
        var activityRows = await activities.Select(x => new
        {
            x.Id, x.ConstructionLogId, x.ConstructionLog.RowVersion, x.TaskId, x.ActivityDescription, x.Unit, x.ActualQuantity, x.ConstructionLog.LogDate
        }).ToArrayAsync(ct);
        rows.AddRange(activityRows.Select(x => new ResourceQuantityRow("Nhật ký khối lượng", x.ActivityDescription,
            x.Unit ?? "(không có đơn vị)", x.ActualQuantity!.Value, x.LogDate, ResourceSourceKind.Activity, x.Id, x.ConstructionLogId, x.RowVersion, x.TaskId)));

        var logMaterials = db.ConstructionLogMaterials.AsNoTracking()
            .Where(x => visibleLogIds.Contains(x.ConstructionLogId));
        if (!full && !materials)
            logMaterials = logMaterials.Where(x => worker && x.MaterialTransaction != null &&
                x.MaterialTransaction.ProjectId == project.Id && x.MaterialTransaction.Task != null &&
                x.MaterialId == x.MaterialTransaction.MaterialId &&
                x.MaterialTransaction.Task.ProjectId == project.Id &&
                x.MaterialTransaction.Task.Assignments.Any(a => a.UserId == userId));
        var materialRows = await logMaterials.Select(x => new
        {
            x.Id, x.ConstructionLogId, x.ConstructionLog.RowVersion, x.MaterialTransactionId,
            TaskId = x.MaterialTransaction != null ? x.MaterialTransaction.TaskId : null,
            x.MaterialNameSnapshot, x.Unit, x.QuantityUsed, x.ConstructionLog.LogDate
        }).ToArrayAsync(ct);
        rows.AddRange(materialRows.Select(x => new ResourceQuantityRow("Nhật ký vật tư", x.MaterialNameSnapshot,
            x.Unit, x.QuantityUsed, x.LogDate, ResourceSourceKind.MaterialLog, x.Id, x.ConstructionLogId, x.RowVersion, x.TaskId, x.MaterialTransactionId)));

        var logEquipment = db.ConstructionLogEquipments.AsNoTracking()
            .Where(x => visibleLogIds.Contains(x.ConstructionLogId));
        if (!full)
            logEquipment = logEquipment.Where(x => worker && x.EquipmentAssignment != null &&
                x.EquipmentAssignment.ProjectId == project.Id && x.EquipmentAssignment.AssignedToId == userId &&
                x.EquipmentAssignment.EquipmentId == x.EquipmentId &&
                x.EquipmentAssignment.Task != null && x.EquipmentAssignment.Task.ProjectId == project.Id &&
                x.EquipmentAssignment.Task.Assignments.Any(a => a.UserId == userId));
        var equipmentRows = await logEquipment.Select(x => new
        {
            x.Id, x.ConstructionLogId, x.ConstructionLog.RowVersion, x.EquipmentAssignmentId,
            TaskId = x.EquipmentAssignment != null ? x.EquipmentAssignment.TaskId : null,
            Name = x.EquipmentNameSnapshot ?? x.Equipment.Name, x.OperatingHours, x.ConstructionLog.LogDate
        }).ToArrayAsync(ct);
        rows.AddRange(equipmentRows.Select(x => new ResourceQuantityRow("Nhật ký giờ máy", x.Name,
            "giờ", x.OperatingHours, x.LogDate, ResourceSourceKind.EquipmentLog, x.Id, x.ConstructionLogId, x.RowVersion, x.TaskId, x.EquipmentAssignmentId)));

        var stockAccess = await MaterialAccess.LoadAsync(db, userId, ct);
        if (stockAccess.CanReadHistory && stockAccess.CanViewProject(project.Id))
        {
            var transactions = await db.MaterialTransactions.AsNoTracking()
                .Where(x => x.ProjectId == project.Id && x.CreatedAt >= startUtc && x.CreatedAt < endUtc)
                .Select(x => new { x.Id, x.Material.Name, x.Material.Unit, x.Quantity, x.Type, x.CreatedAt }).ToArrayAsync(ct);
            rows.AddRange(transactions.Select(x => new ResourceQuantityRow($"Phiếu kho ({x.Type})", x.Name,
                x.Unit, x.Quantity, x.CreatedAt.AddHours(7), ResourceSourceKind.StockTransaction, x.Id)));
        }

        var assignments = db.EquipmentAssignments.AsNoTracking()
            .Where(x => x.ProjectId == project.Id && x.HandedOverAt < endUtc &&
                (!x.ReturnedAt.HasValue || x.ReturnedAt.Value >= startUtc));
        if (!full)
            assignments = assignments.Where(x => worker && x.AssignedToId == userId && x.Task != null &&
                x.Task.ProjectId == project.Id && x.Task.Assignments.Any(a => a.UserId == userId));
        var equipmentAssignments = await assignments.OrderBy(x => x.HandedOverAt).ThenBy(x => x.Id)
            .Select(x => new ResourceEquipmentAssignmentRow(x.Equipment.Name, x.HandedOverAt, x.ReturnedAt, x.Id, x.TaskId))
            .ToArrayAsync(ct);
        return (new ResourceReportViewModel
        {
            ProjectCode = project.ProjectCode,
            RetrievedAtUtc = clock.GetUtcNow().UtcDateTime,
            Rows = rows,
            Totals = rows.GroupBy(x => (x.Source, x.Name, x.Unit))
                .Select(x => new ResourceQuantityTotal(x.Key.Source, x.Key.Name, x.Key.Unit, x.Sum(row => row.Quantity)))
                .OrderBy(x => x.Source).ThenBy(x => x.Name).ThenBy(x => x.Unit).ToArray(),
            EquipmentAssignments = equipmentAssignments
        }, null);
    }
}
