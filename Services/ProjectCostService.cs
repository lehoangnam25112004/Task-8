using System.ComponentModel.DataAnnotations;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class ProjectCostService(ApplicationDbContext db, IProjectDocumentService documents,
    TimeProvider clock, ILogger<ProjectCostService> logger)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    internal static bool Valid(object value) => Validator.TryValidateObject(value,
        new ValidationContext(value), new List<ValidationResult>(), true);
    internal static bool HasReason(string? value) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 1000;

    public Task<Task12Access?> AccessAsync(string userId, CancellationToken ct = default) => Task12Access.LoadAsync(db, userId, ct);

    public async Task<(ExpenseReadViewModel? Data, string? Error)> GetExpenseAsync(int id, string userId, CancellationToken ct = default)
    {
        var access = await AccessAsync(userId, ct);
        var expense = await db.ProjectExpenses.AsNoTracking().Include(x => x.History).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (access is null || expense is null || !access.CanViewExpense(expense))
        {
            logger.LogWarning("Từ chối đọc chi phí {Id}, actor {ActorId}.", id, userId);
            return (null, "Không có quyền xem chi phí này.");
        }
        var project = await db.Projects.AsNoTracking().Where(x => x.Id == expense.ProjectId)
            .Select(x => new { x.ProjectCode, x.Name }).SingleOrDefaultAsync(ct);
        var canEdit = access.CanWrite(expense.ProjectId) && expense.RecordedById == userId &&
            expense.Status is ExpenseStatus.Draft or ExpenseStatus.Rejected &&
            expense.Discipline.HasValue && expense.CategoryType.HasValue &&
            access.CanRecord(expense.Discipline.Value, expense.CategoryType.Value);
        return (new ExpenseReadViewModel
        {
            Id = expense.Id, ProjectId = expense.ProjectId, ExpenseCode = expense.ExpenseCode,
            ProjectCode = project?.ProjectCode, ProjectName = project?.Name,
            Category = expense.Category, CategoryType = expense.CategoryType, Discipline = expense.Discipline,
            Description = expense.Description, Status = expense.Status,
            ExpenseDate = Task12Rules.ExpenseLocalDate(expense), CurrencyCode = expense.CurrencyCode,
            Amount = access.CanSeeMoney ? expense.Amount : null, WorkItemId = expense.WorkItemId, TaskId = expense.TaskId,
            CorrectionOfExpenseId = expense.CorrectionOfExpenseId, CorrectionDirection = expense.CorrectionDirection,
            RecordedById = expense.RecordedById, RowVersion = expense.RowVersion,
            CanEdit = canEdit, CanSubmit = canEdit && expense.Status == ExpenseStatus.Draft,
            CanConfirm = access.CanConfirmExpense(expense),
            CanCreateCorrection = access.CanWrite(expense.ProjectId) && access.CanCreateCorrection &&
                expense.Status == ExpenseStatus.Confirmed && expense.CorrectionOfExpenseId is null,
            History = expense.History.OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Select(x =>
                new ExpenseHistoryReadViewModel(x.ActionType, x.FromStatus, x.ToStatus, x.ActorNameSnapshot,
                    x.CreatedAt, x.Reason, access.CanSeeMoney ? x.AmountSnapshot : null)).ToList()
        }, null);
    }

    public async Task<(BudgetReadViewModel? Data, string? Error)> GetBudgetAsync(int id, string userId, CancellationToken ct = default)
    {
        var access = await AccessAsync(userId, ct);
        var budget = await db.ProjectBudgetVersions.AsNoTracking().Include(x => x.Allocations).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (access is null || budget is null || !access.CanViewProject(budget.ProjectId) ||
            !(access.CanSeeMoney || access.CanProposeBudget || access.CanApproveBudget))
        {
            logger.LogWarning("Từ chối đọc dự toán {Id}, actor {ActorId}.", id, userId);
            return (null, "Không có quyền xem dự toán này.");
        }
        var project = await db.Projects.AsNoTracking().Where(x => x.Id == budget.ProjectId)
            .Select(x => new { x.ProjectCode, x.Name }).SingleOrDefaultAsync(ct);
        return (new BudgetReadViewModel
        {
            Id = budget.Id, ProjectId = budget.ProjectId, VersionNo = budget.VersionNo,
            ProjectCode = project?.ProjectCode, ProjectName = project?.Name,
            CurrencyCode = budget.CurrencyCode, TotalBudgetAmount = access.CanSeeMoney ? budget.TotalBudgetAmount : null,
            EffectiveDate = Task12Rules.LocalDate(budget.EffectiveDate), Status = budget.Status,
            ChangeReason = budget.ChangeReason, CreatedById = budget.CreatedById,
            ApprovedById = budget.ApprovedById, ApprovedAt = budget.ApprovedAt, RowVersion = budget.RowVersion,
            CanEdit = access.CanWrite(budget.ProjectId) && access.CanProposeBudget &&
                budget.CreatedById == userId && budget.Status == BudgetVersionStatus.Draft,
            CanApprove = access.CanWrite(budget.ProjectId) && access.CanApproveBudget &&
                budget.CreatedById != userId && budget.Status == BudgetVersionStatus.Draft,
            Allocations = budget.Allocations.Select(x => new BudgetAllocationReadViewModel(x.WorkItemId,
                x.CategoryType, x.Notes, access.CanSeeMoney ? x.AllocatedAmount : null)).ToList()
        }, null);
    }

    public async Task<(bool Succeeded, string? Error)> SetCurrencyAsync(int projectId, string currency,
        string? reason, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await AccessAsync(userId, ct);
            if (access is null || !access.IsManager || !access.CanWrite(projectId) || access.IsAdmin && !HasReason(reason))
                return (false, "Không có quyền thiết lập tiền tệ hoặc thiếu lý do ngoại lệ.");
            if (string.IsNullOrWhiteSpace(currency) || currency.Trim().Length > 10 ||
                !currency.Trim().All(char.IsAsciiLetter))
                return (false, "Mã tiền tệ phải gồm chữ cái, tối đa 10 ký tự.");
            var project = await db.Projects.SingleAsync(x => x.Id == projectId, ct);
            if (project.Budget != 0 || await db.ProjectExpenses.AnyAsync(x => x.ProjectId == projectId, ct) ||
                await db.ProjectBudgetVersions.AnyAsync(x => x.ProjectId == projectId, ct))
                return (false, "Tiền tệ đã khóa vì dự án đã có dữ liệu ngân sách/chi phí.");
            project.CurrencyCode = currency.Trim().ToUpperInvariant();
            project.UpdatedAt = Now;
            AddAudit(projectId, null, access, "CurrencySet", reason);
            logger.LogInformation("Thiết lập tiền tệ dự án {ProjectId}, actor {ActorId}, lý do {Reason}.", projectId, userId, reason);
            return (true, null);
        }, ct);

    public async Task<(bool Succeeded, string? Error)> SaveExpenseAsync(
        ExpenseFormViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await AccessAsync(userId, ct);
            if (access is null || !access.CanWrite(model.ProjectId) ||
                !Enum.IsDefined(model.CategoryType) || !Enum.IsDefined(model.Discipline) ||
                !access.CanRecord(model.Discipline, model.CategoryType))
                return (false, "Không có quyền ghi chi phí trong phạm vi/chuyên môn này.");
            if (!Valid(model) || model.DocumentVersionIds.Count > 30 ||
                model.DocumentVersionIds.Distinct().Count() != model.DocumentVersionIds.Count)
                return (false, "Dữ liệu chi phí/chứng từ không hợp lệ.");
            var existing = model.Id.HasValue ? await db.ProjectExpenses.Include(x => x.Documents)
                .SingleOrDefaultAsync(x => x.Id == model.Id && !x.IsDeleted, ct) : null;
            if (model.Id.HasValue && (existing is null || existing.ProjectId != model.ProjectId ||
                existing.RecordedById != userId || existing.Status is not (ExpenseStatus.Draft or ExpenseStatus.Rejected) ||
                existing.RowVersion != model.RowVersion || !access.CanViewExpense(existing)))
                return (false, "Không có quyền sửa nháp của người khác, bản legacy hoặc dữ liệu đã thay đổi.");
            if (existing is not null && existing.CorrectionOfExpenseId != model.CorrectionOfExpenseId)
                return (false, "Không được thay đổi liên kết điều chỉnh của bản nháp.");
            var amount = model.Amount ?? existing?.Amount;
            if (!amount.HasValue || !Task12Rules.ValidAmount(amount.Value))
                return (false, "Số tiền phải lớn hơn 0, tối đa decimal(18,2), không quá hai số lẻ.");
            var project = await db.Projects.SingleAsync(x => x.Id == model.ProjectId, ct);
            if (!string.Equals(project.CurrencyCode, model.CurrencyCode?.Trim(), StringComparison.OrdinalIgnoreCase))
                return (false, "Tiền tệ phải trùng tiền tệ của dự án.");
            if (model.ExpenseDate == default || model.ExpenseDate.Date > Task12Rules.LocalDate(Now) &&
                (!access.IsAdmin || !HasReason(model.Reason)))
                return (false, "Ngày tương lai chỉ được ghi bằng ngoại lệ của quản trị viên có lý do.");
            if (access.IsAdmin && !HasReason(model.Reason) || model.CorrectionOfExpenseId.HasValue && !HasReason(model.Reason))
                return (false, "Ngoại lệ hoặc điều chỉnh phải có lý do.");
            var scopeError = await ValidateWorkAsync(model.ProjectId, model.WorkItemId, model.TaskId, ct);
            if (scopeError is not null) return (false, scopeError);
            if (model.CorrectionOfExpenseId.HasValue)
            {
                var original = await db.ProjectExpenses.AsNoTracking().SingleOrDefaultAsync(x =>
                    x.Id == model.CorrectionOfExpenseId && x.ProjectId == model.ProjectId &&
                    x.Status == ExpenseStatus.Confirmed && x.CorrectionOfExpenseId == null, ct);
                if (!access.CanCreateCorrection || original is null || !model.CorrectionDirection.HasValue ||
                    !Enum.IsDefined(model.CorrectionDirection.Value) || original.CurrencyCode != project.CurrencyCode)
                    return (false, "Chỉ quản lý dự án hoặc quản trị viên xử lý ngoại lệ được tạo điều chỉnh của chi phí gốc đã xác nhận.");
            }
            else if (model.CorrectionDirection.HasValue) return (false, "Hướng điều chỉnh chỉ dùng cho bản Correction.");
            var baseline = await BaselineAsync(model.ProjectId, Now, ct);
            var confirmed = await ConfirmedAsync(model.ProjectId, ct);
            var delta = model.CorrectionDirection == CorrectionDirection.Decrease ? -amount.Value : amount.Value;
            if (baseline is not null && confirmed + delta > baseline.TotalBudgetAmount && !HasReason(model.Reason))
                return (false, "Chi phí vượt dự toán: cần giải trình; không cần tăng ngân sách để ghi nhận.");
            var entry = existing ?? new ProjectExpense
            {
                ProjectId = model.ProjectId, RecordedById = userId,
                Category = model.CategoryType.ToString(),
                Description = model.Description.Trim(), Status = ExpenseStatus.Draft
            };
            var previous = existing?.Status;
            entry.CategoryType = model.CategoryType;
            entry.Discipline = model.Discipline;
            entry.Category = model.CategoryType.ToString();
            entry.Description = model.Description.Trim();
            entry.Amount = amount.Value;
            entry.CurrencyCode = project.CurrencyCode;
            entry.WorkItemId = model.WorkItemId;
            entry.TaskId = model.TaskId;
            entry.ExpenseDate = Task12Rules.DateToUtc(model.ExpenseDate);
            entry.CorrectionOfExpenseId = model.CorrectionOfExpenseId;
            entry.CorrectionDirection = model.CorrectionDirection;
            entry.Status = ExpenseStatus.Draft;
            entry.RejectionReason = null;
            entry.UpdatedById = userId;
            entry.UpdatedAt = Now;
            entry.RowVersion = Guid.NewGuid();
            if (existing is null) db.ProjectExpenses.Add(entry);
            foreach (var versionId in model.DocumentVersionIds)
            {
                if (entry.Documents.Any(x => x.DocumentVersionId == versionId))
                    return (false, "Chứng từ đã được liên kết; liên kết cũ là bất biến.");
                var version = await VisibleVersionAsync(versionId, model.ProjectId, access, ct);
                if (version is null) return (false, "Chứng từ phải là phiên bản đã phê duyệt cùng dự án và có quyền xem.");
                entry.Documents.Add(new ExpenseDocumentLink
                {
                    ProjectDocumentId = version.DocumentId, DocumentVersionId = version.Id,
                    LinkedById = userId, LinkedAt = Now
                });
            }
            AddHistory(entry, access, existing is null ? "Created" : "Updated", previous, model.Reason);
            if (existing is null)
            {
                await db.SaveChangesAsync(ct);
                var baseCode = $"CP-{entry.Id:D6}";
                var code = baseCode;
                var suffix = 1;
                while (await db.ProjectExpenses.AnyAsync(x => x.ProjectId == entry.ProjectId && x.ExpenseCode == code, ct))
                    code = $"{baseCode}-{suffix++}";
                entry.ExpenseCode = code;
            }
            return (true, null);
        }, ct);

    public async Task<(bool Succeeded, string? Error)> TransitionExpenseAsync(int id, string action,
        Task12ActionViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await AccessAsync(userId, ct);
            var entry = await db.ProjectExpenses.SingleOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct);
            if (access is null || entry is null || !access.CanWrite(entry.ProjectId) || !access.CanViewExpense(entry))
                return (false, "Không có quyền xử lý chi phí này.");
            if (!Valid(model) || entry.RowVersion != model.RowVersion) return (false, Task12Rules.Conflict);
            if (entry.Status is null || entry.Status == ExpenseStatus.Confirmed)
                return (false, "Bản legacy/đã xác nhận chỉ đọc; hãy tạo Correction nếu cần.");
            var project = await db.Projects.AsNoTracking().SingleAsync(x => x.Id == entry.ProjectId, ct);
            if (!Task12Rules.ValidAmount(entry.Amount) || entry.CurrencyCode != project.CurrencyCode ||
                !entry.CategoryType.HasValue || !Enum.IsDefined(entry.CategoryType.Value) ||
                !entry.Discipline.HasValue || !Enum.IsDefined(entry.Discipline.Value))
                return (false, "Chi phí không còn hợp lệ về số tiền, tiền tệ hoặc danh mục/chuyên môn.");
            var workError = await ValidateWorkAsync(entry.ProjectId, entry.WorkItemId, entry.TaskId, ct);
            if (workError is not null) return (false, workError);
            if (action is "Submit" or "Confirm")
                foreach (var link in await db.ExpenseDocumentLinks.AsNoTracking().Where(x => x.ProjectExpenseId == id).ToListAsync(ct))
                {
                    var version = await VisibleVersionAsync(link.DocumentVersionId, entry.ProjectId, access, ct);
                    if (version is null || version.DocumentId != link.ProjectDocumentId)
                        return (false, "Chứng từ không còn được phê duyệt hoặc không có quyền xem tại thời điểm xử lý.");
                }
            if (access.IsAdmin && !HasReason(model.Reason)) return (false, "Quản trị viên phải ghi lý do ngoại lệ.");
            var previous = entry.Status;
            if (action is "Submit" or "Delete")
            {
                if (entry.Status != ExpenseStatus.Draft || entry.RecordedById != userId ||
                    !entry.Discipline.HasValue || !entry.CategoryType.HasValue ||
                    !access.CanRecord(entry.Discipline.Value, entry.CategoryType.Value))
                    return (false, "Chỉ người tạo được trình/xóa bản nháp hợp lệ của mình.");
                if (action == "Delete") entry.IsDeleted = true;
                else entry.Status = ExpenseStatus.Submitted;
                entry.SubmittedAt = action == "Submit" ? Now : entry.SubmittedAt;
            }
            else if (action is "Confirm" or "Reject")
            {
                if (!access.CanConfirmExpense(entry)) return (false, "Không có quyền xác nhận độc lập; người tạo không tự duyệt.");
                if (action == "Reject")
                {
                    if (!HasReason(model.Reason)) return (false, "Từ chối phải có lý do.");
                    entry.Status = ExpenseStatus.Rejected;
                    entry.RejectionReason = model.Reason!.Trim();
                }
                else
                {
                    if (entry.CorrectionOfExpenseId.HasValue)
                    {
                        var original = await db.ProjectExpenses.AsNoTracking().SingleOrDefaultAsync(x =>
                            x.Id == entry.CorrectionOfExpenseId && x.ProjectId == entry.ProjectId &&
                            x.Status == ExpenseStatus.Confirmed && x.CorrectionOfExpenseId == null, ct);
                        if (original is null) return (false, "Chi phí gốc không còn hợp lệ.");
                        var corrections = await db.ProjectExpenses.AsNoTracking().Where(x =>
                            x.CorrectionOfExpenseId == original.Id && x.Status == ExpenseStatus.Confirmed).ToListAsync(ct);
                        if (original.Amount + corrections.Sum(Task12Rules.SignedAmount) + Task12Rules.SignedAmount(entry) < 0)
                            return (false, "Điều chỉnh không được làm chi phí gốc có tổng hiệu lực âm.");
                    }
                    var baseline = await BaselineAsync(entry.ProjectId, Now, ct);
                    if (baseline is not null && await ConfirmedAsync(entry.ProjectId, ct) + Task12Rules.SignedAmount(entry) >
                        baseline.TotalBudgetAmount && !HasReason(model.Reason))
                        return (false, "Vượt dự toán: cần giải trình trước khi xác nhận, không chặn khi có giải trình.");
                    entry.Status = ExpenseStatus.Confirmed;
                    entry.ConfirmedById = userId;
                    entry.ConfirmedAt = Now;
                }
            }
            else return (false, "Thao tác chi phí không hợp lệ.");
            entry.UpdatedById = userId;
            entry.UpdatedAt = Now;
            AddHistory(entry, access, action, previous, model.Reason);
            return (true, null);
        }, ct);

    public async Task<(bool Succeeded, string? Error)> SaveBudgetAsync(
        BudgetFormViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await AccessAsync(userId, ct);
            if (access is null || !access.CanProposeBudget || !access.CanWrite(model.ProjectId))
                return (false, "Chỉ quản lý dự án hoặc quản trị viên xử lý ngoại lệ được đề xuất dự toán trong phạm vi được phép.");
            var existing = model.Id.HasValue ? await db.ProjectBudgetVersions.Include(x => x.Allocations)
                .SingleOrDefaultAsync(x => x.Id == model.Id, ct) : null;
            if (model.Id.HasValue && (existing is null || existing.ProjectId != model.ProjectId ||
                existing.CreatedById != userId || existing.Status != BudgetVersionStatus.Draft))
                return (false, "Chỉ được sửa dự toán nháp của mình, không ghi đè phiên bản đã phê duyệt.");
            if (existing is not null && existing.RowVersion != model.RowVersion) return (false, Task12Rules.Conflict);
            var amount = model.TotalBudgetAmount ?? existing?.TotalBudgetAmount;
            var oldAllocations = existing?.Allocations.ToDictionary(x => (x.WorkItemId, x.CategoryType))
                ?? new Dictionary<(int, ExpenseCategory), ProjectBudgetAllocation>();
            var allocations = model.Allocations.Select(x => new
            {
                Input = x,
                Amount = x.AllocatedAmount ?? (oldAllocations.TryGetValue((x.WorkItemId, x.CategoryType), out var old)
                    ? old.AllocatedAmount : (decimal?)null)
            }).ToList();
            if (!Valid(model) || !amount.HasValue || !Task12Rules.ValidAmount(amount.Value, true) ||
                model.EffectiveDate == default || model.Allocations.Count > 200)
                return (false, "Thông tin dự toán không hợp lệ hoặc có quá 200 dòng phân bổ.");
            if (allocations.Any(x => !Valid(x.Input) || !Enum.IsDefined(x.Input.CategoryType) ||
                    !x.Amount.HasValue || !Task12Rules.ValidAmount(x.Amount.Value, true)))
                return (false, "Dòng phân bổ không hợp lệ hoặc thiếu số tiền cho dòng mới.");
            if (model.Allocations.Select(x => (x.WorkItemId, x.CategoryType)).Distinct().Count() != model.Allocations.Count)
                return (false, "Không được phân bổ trùng hạng mục và danh mục.");
            if (allocations.Sum(x => x.Amount!.Value) > amount.Value)
                return (false, "Tổng phân bổ vượt tổng dự toán.");
            var project = await db.Projects.SingleAsync(x => x.Id == model.ProjectId, ct);
            if (!string.Equals(model.CurrencyCode?.Trim(), project.CurrencyCode, StringComparison.OrdinalIgnoreCase))
                return (false, "Tiền tệ dự toán phải trùng dự án.");
            foreach (var row in model.Allocations)
                if (!await db.WorkItems.AnyAsync(x => x.Id == row.WorkItemId && x.ProjectId == model.ProjectId &&
                    !x.IsArchived && !x.Children.Any(), ct))
                    return (false, "Chỉ phân bổ cho WBS lá còn hoạt động thuộc cùng dự án.");
            var entry = existing ?? new ProjectBudgetVersion
            {
                ProjectId = model.ProjectId, CreatedById = userId, CreatedAt = Now,
                VersionNo = (await db.ProjectBudgetVersions.Where(x => x.ProjectId == model.ProjectId)
                    .MaxAsync(x => (int?)x.VersionNo, ct) ?? 0) + 1
            };
            entry.TotalBudgetAmount = amount.Value;
            entry.CurrencyCode = project.CurrencyCode;
            entry.EffectiveDate = Task12Rules.DateToUtc(model.EffectiveDate);
            entry.ChangeReason = model.ChangeReason.Trim();
            entry.RowVersion = Guid.NewGuid();
            var keys = model.Allocations.Select(x => (x.WorkItemId, x.CategoryType)).ToHashSet();
            db.ProjectBudgetAllocations.RemoveRange(entry.Allocations.Where(x => !keys.Contains((x.WorkItemId, x.CategoryType))));
            foreach (var row in allocations)
            {
                if (!oldAllocations.TryGetValue((row.Input.WorkItemId, row.Input.CategoryType), out var allocation))
                {
                    allocation = new ProjectBudgetAllocation { WorkItemId = row.Input.WorkItemId, CategoryType = row.Input.CategoryType };
                    entry.Allocations.Add(allocation);
                }
                allocation.AllocatedAmount = row.Amount!.Value;
                allocation.Notes = row.Input.Notes?.Trim();
            }
            if (existing is null) db.ProjectBudgetVersions.Add(entry);
            AddAudit(model.ProjectId, entry, access, existing is null ? "BudgetProposed" : "BudgetUpdated", model.ChangeReason);
            logger.LogInformation("Đề xuất dự toán {Version} dự án {ProjectId}, actor {ActorId}, lý do {Reason}.",
                entry.VersionNo, entry.ProjectId, userId, entry.ChangeReason);
            return (true, null);
        }, ct);

    public async Task<(bool Succeeded, string? Error)> ApproveBudgetAsync(int id,
        Task12ActionViewModel model, string userId, CancellationToken ct = default) =>
        await Task12Transaction.RunAsync(db, logger, async () =>
        {
            var access = await AccessAsync(userId, ct);
            var entry = await db.ProjectBudgetVersions.SingleOrDefaultAsync(x => x.Id == id, ct);
            if (access is null || entry is null || !access.CanApproveBudget || !access.CanWrite(entry.ProjectId) ||
                entry.CreatedById == userId || entry.Status != BudgetVersionStatus.Draft ||
                access.IsAdmin && !HasReason(model.Reason))
                return (false, "Chỉ giám đốc dự án hoặc quản trị viên xử lý ngoại lệ được phê duyệt độc lập dự toán hợp lệ.");
            if (!Valid(model) || entry.RowVersion != model.RowVersion) return (false, Task12Rules.Conflict);
            var project = await db.Projects.AsNoTracking().SingleAsync(x => x.Id == entry.ProjectId, ct);
            var allocations = await db.ProjectBudgetAllocations.AsNoTracking().Where(x => x.BudgetVersionId == id).ToListAsync(ct);
            if (entry.CurrencyCode != project.CurrencyCode || !Task12Rules.ValidAmount(entry.TotalBudgetAmount, true) ||
                allocations.Sum(x => x.AllocatedAmount) > entry.TotalBudgetAmount)
                return (false, "Dự toán không còn hợp lệ về tiền tệ/số tiền/phân bổ.");
            foreach (var allocation in allocations)
                if (!await db.WorkItems.AnyAsync(x => x.Id == allocation.WorkItemId && x.ProjectId == entry.ProjectId &&
                    !x.IsArchived && !x.Children.Any(), ct))
                    return (false, "Phân bổ không còn thuộc WBS lá hoạt động trong dự án.");
            var prior = await db.ProjectBudgetVersions.Where(x => x.ProjectId == entry.ProjectId &&
                x.Status == BudgetVersionStatus.Approved && x.EffectiveDate <= entry.EffectiveDate).ToListAsync(ct);
            foreach (var old in prior) old.Status = BudgetVersionStatus.Superseded;
            entry.Status = BudgetVersionStatus.Approved;
            entry.ApprovedById = userId;
            entry.ApprovedAt = Now;
            AddAudit(entry.ProjectId, entry, access, "BudgetApproved", HasReason(model.Reason) ? model.Reason : entry.ChangeReason);
            logger.LogInformation("Phê duyệt dự toán {Id}, actor {ActorId}, lý do {Reason}.", id, userId, model.Reason);
            return (true, null);
        }, ct);

    internal Task<ProjectBudgetVersion?> BaselineAsync(int projectId, DateTime cutoffUtc, CancellationToken ct = default) =>
        db.ProjectBudgetVersions.AsNoTracking().Include(x => x.Allocations)
            .Where(x => x.ProjectId == projectId && x.ApprovedAt != null && x.Status != BudgetVersionStatus.Draft &&
                x.EffectiveDate <= cutoffUtc).OrderByDescending(x => x.EffectiveDate).ThenByDescending(x => x.VersionNo)
            .FirstOrDefaultAsync(ct);

    private async Task<decimal> ConfirmedAsync(int projectId, CancellationToken ct)
    {
        var values = await db.ProjectExpenses.AsNoTracking().Where(x =>
            x.ProjectId == projectId && !x.IsDeleted && x.Status == ExpenseStatus.Confirmed).ToListAsync(ct);
        return values.Sum(Task12Rules.SignedAmount);
    }

    internal async Task<DocumentVersion?> VisibleVersionAsync(int id, int projectId, Task12Access access, CancellationToken ct)
    {
        var version = await db.Set<DocumentVersion>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (version is null || version.ApprovalStatus != DocumentApprovalStatus.Approved) return null;
        var document = await documents.GetByIdAsync(version.DocumentId, access.UserId, access.IsAdmin, ct);
        return document?.ProjectId == projectId ? version : null;
    }

    internal async Task<string?> ValidateWorkAsync(int projectId, int? workItemId, int? taskId, CancellationToken ct)
    {
        if (workItemId.HasValue && !await db.WorkItems.AnyAsync(x => x.Id == workItemId &&
            x.ProjectId == projectId && !x.IsArchived, ct)) return "Hạng mục không thuộc dự án hoặc đã lưu trữ.";
        if (taskId.HasValue && !await db.Tasks.AnyAsync(x => x.Id == taskId && x.ProjectId == projectId &&
            (!workItemId.HasValue || x.WorkItemId == workItemId), ct)) return "Công việc không thuộc dự án/hạng mục đã chọn.";
        return null;
    }

    private void AddHistory(ProjectExpense entry, Task12Access access, string action, ExpenseStatus? previous, string? reason) =>
        entry.History.Add(new ExpenseHistory
        {
            ActionType = action, FromStatus = previous?.ToString(), ToStatus = entry.Status?.ToString(),
            AmountSnapshot = entry.Amount, Reason = reason?.Trim(), ActorId = access.UserId,
            ActorNameSnapshot = access.Name, CreatedAt = Now
        });

    private void AddAudit(int projectId, ProjectBudgetVersion? budget, Task12Access actor, string action, string? reason) =>
        db.Set<Task12AuditLog>().Add(new Task12AuditLog
        {
            ProjectId = projectId, BudgetVersion = budget, Action = action, ActorId = actor.UserId,
            ActorNameSnapshot = actor.Name, Reason = reason?.Trim(), CreatedAt = Now
        });
}
