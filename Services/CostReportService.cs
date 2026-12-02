using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class CostReportService(ApplicationDbContext db, TimeProvider clock, ILogger<CostReportService> logger)
{
    public async Task<(CostReportViewModel? Data, string? Error)> GetAsync(
        CostReportFilter filter, string userId, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null)
            return await GetCoreAsync(filter, userId, false, ct);

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await GetCoreAsync(filter, userId, false, ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    internal Task<(CostReportViewModel? Data, string? Error)> GetForSnapshotAsync(
        CostReportFilter filter, string userId, CancellationToken ct) => GetCoreAsync(filter, userId, true, ct);

    private async Task<(CostReportViewModel? Data, string? Error)> GetCoreAsync(
        CostReportFilter filter, string userId, bool snapshot, CancellationToken ct)
    {
        var access = await Task12Access.LoadAsync(db, userId, ct);
        if (access is null || !(access.CanSeeMoney || snapshot && access.CanGenerateSnapshot &&
                access.CanWrite(filter.ProjectId)) || !access.CanViewProject(filter.ProjectId))
            return (null, "Không có quyền xem báo cáo chi phí trong dự án này.");
        if (filter.StartDate == default || filter.EndDate == default ||
            filter.StartDate.Date > filter.EndDate.Date ||
            filter.StartDate.Date == DateTime.MinValue.Date || filter.EndDate.Date == DateTime.MaxValue.Date)
            return (null, "Kỳ báo cáo không hợp lệ.");
        var start = filter.StartDate.Date;
        var endExclusive = filter.EndDate.Date.AddDays(1);
        var cutoff = Task12Rules.DateToUtc(endExclusive);
        var project = await db.Projects.AsNoTracking().SingleAsync(x => x.Id == filter.ProjectId, ct);
        var baseline = await db.ProjectBudgetVersions.AsNoTracking().Include(x => x.Allocations)
            .Where(x => x.ProjectId == project.Id && x.ApprovedAt != null &&
                x.Status != BudgetVersionStatus.Draft && x.EffectiveDate < cutoff)
            .OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.VersionNo).FirstOrDefaultAsync(ct);
        var items = await db.WorkItems.AsNoTracking().Where(x => x.ProjectId == project.Id)
            .Select(x => new { x.Id, x.ParentWorkItemId, x.WbsCode, x.Name }).ToListAsync(ct);
        var itemIds = items.Select(x => x.Id).ToHashSet();
        if (items.Any(x => x.ParentWorkItemId.HasValue && !itemIds.Contains(x.ParentWorkItemId.Value)) ||
            baseline is not null && (baseline.Allocations.Any(x => !itemIds.Contains(x.WorkItemId)) ||
                !string.Equals(baseline.CurrencyCode, project.CurrencyCode, StringComparison.OrdinalIgnoreCase)))
        {
            logger.LogError("Dự án {ProjectId} có WBS, phân bổ hoặc tiền tệ dự toán không hợp lệ.", project.Id);
            return (null, "Dữ liệu WBS/dự toán không hợp lệ; cần kiểm tra dữ liệu dự án.");
        }
        var expenses = await db.ProjectExpenses.AsNoTracking()
            .Where(x => x.ProjectId == project.Id && !x.IsDeleted && x.Status != ExpenseStatus.Rejected)
            .Select(x => new
            {
                Expense = x,
                TaskProjectId = x.Task != null ? (int?)x.Task.ProjectId : null,
                TaskWorkItemId = x.Task != null ? x.Task.WorkItemId : null
            }).ToListAsync(ct);
        if (expenses.Any(x => x.Expense.TaskId.HasValue && x.TaskProjectId != project.Id ||
            (x.Expense.WorkItemId ?? x.TaskWorkItemId) is int itemId && !itemIds.Contains(itemId) ||
            !string.Equals(x.Expense.CurrencyCode, project.CurrencyCode, StringComparison.OrdinalIgnoreCase)))
        {
            logger.LogError("Chi phí dự án {ProjectId} có tham chiếu hoặc tiền tệ không hợp lệ.", project.Id);
            return (null, "Dữ liệu chi phí có tham chiếu hoặc tiền tệ không hợp lệ.");
        }
        var inPeriod = expenses.Where(x =>
            Task12Rules.ExpenseLocalDate(x.Expense) >= start && Task12Rules.ExpenseLocalDate(x.Expense) < endExclusive).ToArray();
        var cumulative = expenses.Where(x => x.Expense.Status == ExpenseStatus.Confirmed &&
            Task12Rules.ExpenseLocalDate(x.Expense) < endExclusive).ToArray();
        var maintenance = await db.EquipmentMaintenanceLogs.AsNoTracking()
            .Where(x => x.ProjectId == project.Id && x.Cost.HasValue &&
                x.PerformedAt >= start && x.PerformedAt < endExclusive)
            .OrderBy(x => x.PerformedAt).ThenBy(x => x.Id)
            .Select(x => new CostReportMaintenance(x.Id, x.Equipment.EquipmentCode, x.Equipment.Name,
                x.MaintenanceType, x.PerformedAt, x.Cost!.Value)).ToArrayAsync(ct);
        var parentById = items.ToDictionary(x => x.Id, x => x.ParentWorkItemId);
        var recorded = items.ToDictionary(x => x.Id, _ => 0m);
        var confirmed = items.ToDictionary(x => x.Id, _ => 0m);
        var budget = items.ToDictionary(x => x.Id, _ => 0m);
        var subtreeRecorded = items.ToDictionary(x => x.Id, _ => 0m);
        var subtreeConfirmed = items.ToDictionary(x => x.Id, _ => 0m);
        var subtreeBudget = items.ToDictionary(x => x.Id, _ => 0m);
        var unallocatedRecorded = 0m;
        var unallocatedConfirmed = 0m;
        foreach (var row in inPeriod)
        {
            var value = Task12Rules.SignedAmount(row.Expense);
            var id = row.Expense.WorkItemId ?? row.TaskWorkItemId;
            if (id.HasValue) recorded[id.Value] += value;
            else unallocatedRecorded += value;
        }
        foreach (var row in cumulative)
        {
            var value = Task12Rules.SignedAmount(row.Expense);
            var id = row.Expense.WorkItemId ?? row.TaskWorkItemId;
            if (id.HasValue) confirmed[id.Value] += value;
            else unallocatedConfirmed += value;
        }
        if (baseline is not null)
            foreach (var allocation in baseline.Allocations) budget[allocation.WorkItemId] += allocation.AllocatedAmount;
        foreach (var item in items)
        {
            int? ancestor = item.Id;
            var seen = new HashSet<int>();
            while (ancestor.HasValue)
            {
                if (!seen.Add(ancestor.Value))
                {
                    logger.LogError("Dự án {ProjectId} có chu trình WBS tại {WorkItemId}.", project.Id, ancestor.Value);
                    return (null, "Cây WBS có chu trình; cần kiểm tra dữ liệu dự án.");
                }
                subtreeRecorded[ancestor.Value] += recorded[item.Id];
                subtreeConfirmed[ancestor.Value] += confirmed[item.Id];
                subtreeBudget[ancestor.Value] += budget[item.Id];
                ancestor = parentById[ancestor.Value];
            }
        }
        return (new CostReportViewModel
        {
            ProjectId = project.Id, ProjectCode = project.ProjectCode, CurrencyCode = project.CurrencyCode,
            StartDate = start, EndDate = filter.EndDate.Date, RetrievedAtUtc = clock.GetUtcNow().UtcDateTime,
            Baseline = baseline?.TotalBudgetAmount, BaselineVersion = baseline?.VersionNo,
            RecordedInPeriod = inPeriod.Sum(x => Task12Rules.SignedAmount(x.Expense)),
            ConfirmedInPeriod = inPeriod.Where(x => x.Expense.Status == ExpenseStatus.Confirmed)
                .Sum(x => Task12Rules.SignedAmount(x.Expense)),
            ConfirmedToCutoff = cumulative.Sum(x => Task12Rules.SignedAmount(x.Expense)),
            UnallocatedRecorded = unallocatedRecorded, UnallocatedConfirmed = unallocatedConfirmed,
            Maintenance = maintenance,
            Categories = inPeriod.GroupBy(x => x.Expense.Category).OrderBy(x => x.Key)
                .Select(x => new CostReportCategory(x.Key, x.Sum(row => Task12Rules.SignedAmount(row.Expense)),
                    x.Where(row => row.Expense.Status == ExpenseStatus.Confirmed)
                        .Sum(row => Task12Rules.SignedAmount(row.Expense)))).ToArray(),
            WorkItems = items.OrderBy(x => x.WbsCode).Select(x => new CostReportWorkItem(x.Id, x.ParentWorkItemId,
                x.WbsCode, x.Name, recorded[x.Id], subtreeRecorded[x.Id], confirmed[x.Id],
                subtreeConfirmed[x.Id], subtreeBudget[x.Id])).ToArray(),
            Expenses = inPeriod.OrderBy(x => Task12Rules.ExpenseLocalDate(x.Expense)).ThenBy(x => x.Expense.Id)
                .Select(x => new CostReportRow(x.Expense.Id, x.Expense.Category, x.Expense.Description,
                    Task12Rules.ExpenseLocalDate(x.Expense), x.Expense.Status, Task12Rules.SignedAmount(x.Expense),
                    x.Expense.WorkItemId ?? x.TaskWorkItemId, x.Expense.TaskId)).ToArray()
        }, null);
    }
}
