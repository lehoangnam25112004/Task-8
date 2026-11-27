using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Services;

public sealed class EquipmentService(ApplicationDbContext db) : IEquipmentService
{
    private static readonly string[] AssignRoles =
        ["Admin", "Project Director", "Project Manager", "Site Manager", "Materials Staff"];
    private static readonly string[] MaintenanceRoles =
        ["Admin", "Project Director", "Project Manager", "Site Manager", "Supervising Engineer", "Materials Staff"];

    private async Task<EquipmentActorContext> RefreshAsync(EquipmentActorContext actor, CancellationToken ct) =>
        await EquipmentActorContext.LoadAsync(db, actor.UserId, ct)
        ?? throw new UnauthorizedAccessException("Tài khoản không có quyền truy cập thiết bị.");

    private static bool CatalogManager(EquipmentActorContext actor) =>
        actor.HasRole("Admin", "Project Director", "Materials Staff");

    private static bool WorkerOnly(EquipmentActorContext actor) =>
        actor.Roles.Contains("Worker") && !actor.HasRole(
            "Admin", "Project Director", "Project Manager", "Site Manager", "Supervising Engineer", "Materials Staff",
            "Client Representative");

    private static bool ClientOnly(EquipmentActorContext actor) =>
        actor.Roles.Contains("Client Representative") && !actor.HasRole(
            "Admin", "Project Director", "Project Manager", "Site Manager", "Supervising Engineer", "Materials Staff", "Worker");

    private async Task<bool> InEquipmentScopeAsync(int equipmentId, EquipmentActorContext actor, CancellationToken ct)
    {
        if (actor.HasGlobalScope) return true;
        var ids = actor.AccessibleProjectIds.ToArray();
        return await db.EquipmentAssignments.AnyAsync(a => a.EquipmentId == equipmentId && ids.Contains(a.ProjectId), ct);
    }

    public async Task<EquipmentIndexViewModel> GetIndexAsync(EquipmentActorContext actor, CancellationToken cancellationToken = default)
    {
        actor = await RefreshAsync(actor, cancellationToken);
        var ids = actor.AccessibleProjectIds.ToArray();
        var assignments = db.EquipmentAssignments.AsNoTracking().Include(a => a.Equipment)
            .Include(a => a.Project).Include(a => a.AssignedTo).AsQueryable();
        if (!actor.HasGlobalScope) assignments = assignments.Where(a => ids.Contains(a.ProjectId));
        if (WorkerOnly(actor)) assignments = assignments.Where(a => a.AssignedToId == actor.UserId);
        var visibleAssignments = await assignments.OrderByDescending(a => a.HandedOverAt).ToListAsync(cancellationToken);

        var query = db.Equipment.AsNoTracking().AsQueryable();
        if (!actor.HasGlobalScope)
        {
            var client = actor.Roles.Contains("Client Representative");
            if (WorkerOnly(actor))
                query = query.Where(e => e.Assignments.Any(a => a.AssignedToId == actor.UserId && ids.Contains(a.ProjectId)));
            else if (ClientOnly(actor) || client)
                query = query.Where(e => e.Assignments.Any(a => ids.Contains(a.ProjectId)));
            else if (actor.HasRole("Materials Staff"))
            {
                // Materials Staff manages the shared equipment catalog, while project operations remain scoped.
            }
            else
                query = query.Where(e => e.Assignments.Any(a => ids.Contains(a.ProjectId)) ||
                    ids.Length > 0 && e.IsActive && e.Status == EquipmentStatus.Available);
        }
        var equipment = await query.OrderBy(e => e.EquipmentCode).ToListAsync(cancellationToken);
        var scopeEquipmentIds = visibleAssignments.Select(a => a.EquipmentId).ToHashSet();
        var editable = equipment.Where(e => actor.HasGlobalScope ||
            CatalogManager(actor) && !actor.Roles.Contains("Client Representative") ||
            actor.HasRole("Project Manager", "Site Manager") && scopeEquipmentIds.Contains(e.Id))
            .Select(e => e.Id).ToHashSet();
        var maintenance = equipment.Where(e => actor.HasRole(MaintenanceRoles) &&
            (actor.HasGlobalScope || scopeEquipmentIds.Contains(e.Id))).Select(e => e.Id).ToHashSet();
        return new EquipmentIndexViewModel
        {
            Equipment = equipment,
            Assignments = visibleAssignments.Where(a => a.ReturnedAt == null).ToList(),
            CanCreate = CatalogManager(actor) && !actor.Roles.Contains("Client Representative"),
            CanAssign = actor.HasRole(AssignRoles) && (actor.HasGlobalScope || ids.Length > 0),
            CanManageCatalog = CatalogManager(actor) && !actor.Roles.Contains("Client Representative"),
            EditableEquipmentIds = editable,
            MaintenanceEquipmentIds = maintenance,
            ReturnAssignmentIds = actor.HasRole(AssignRoles)
                ? visibleAssignments.Where(a => a.ReturnedAt == null).Select(a => a.Id).ToHashSet() : []
        };
    }

    public async Task<EquipmentEditViewModel?> GetEditAsync(int id, EquipmentActorContext actor, CancellationToken cancellationToken = default)
    {
        actor = await RefreshAsync(actor, cancellationToken);
        var equipment = await db.Equipment.AsNoTracking().SingleOrDefaultAsync(e => e.Id == id, cancellationToken);
        if (equipment is null) return null;
        var catalog = CatalogManager(actor) && !actor.Roles.Contains("Client Representative");
        var scoped = await InEquipmentScopeAsync(id, actor, cancellationToken);
        if (!catalog && (!actor.HasRole("Project Manager", "Site Manager") || !scoped))
            throw new UnauthorizedAccessException("Bạn không có quyền sửa thiết bị này.");
        return new EquipmentEditViewModel
        {
            Id = id, EquipmentCode = equipment.EquipmentCode, Name = equipment.Name, Category = equipment.Category,
            BrandModel = equipment.BrandModel, SerialNumber = equipment.SerialNumber, PurchaseDate = equipment.PurchaseDate,
            Status = equipment.Status, Notes = equipment.Notes, IsActive = equipment.IsActive,
            ConcurrencyStamp = equipment.ConcurrencyStamp, NotesOnly = !catalog
        };
    }

    public async Task<EquipmentHistoryViewModel?> GetHistoryAsync(int id, EquipmentActorContext actor, CancellationToken cancellationToken = default)
    {
        actor = await RefreshAsync(actor, cancellationToken);
        var index = await GetIndexAsync(actor, cancellationToken);
        var equipment = index.Equipment.FirstOrDefault(e => e.Id == id);
        if (equipment is null) throw new UnauthorizedAccessException("Bạn không có quyền xem thiết bị này.");
        var ids = actor.AccessibleProjectIds.ToArray();
        var assignments = db.EquipmentAssignments.AsNoTracking().Include(a => a.Project).Include(a => a.AssignedTo)
            .Where(a => a.EquipmentId == id);
        var maintenance = db.EquipmentMaintenanceLogs.AsNoTracking().Where(a => a.EquipmentId == id);
        var audit = db.EquipmentAuditLogs.AsNoTracking().Where(a => a.EquipmentId == id);
        if (!actor.HasGlobalScope)
        {
            assignments = assignments.Where(a => ids.Contains(a.ProjectId));
            maintenance = maintenance.Where(a => a.ProjectId != null && ids.Contains(a.ProjectId.Value));
            audit = audit.Where(a => a.ProjectId != null && ids.Contains(a.ProjectId.Value));
        }
        if (WorkerOnly(actor))
        {
            assignments = assignments.Where(a => a.AssignedToId == actor.UserId);
            maintenance = maintenance.Where(_ => false);
            audit = audit.Where(_ => false);
        }
        if (ClientOnly(actor))
        {
            maintenance = maintenance.Where(_ => false);
            audit = audit.Where(_ => false);
        }
        return new EquipmentHistoryViewModel
        {
            Equipment = equipment,
            Assignments = await assignments.OrderByDescending(a => a.HandedOverAt).ToListAsync(cancellationToken),
            MaintenanceLogs = await maintenance.OrderByDescending(a => a.PerformedAt).ToListAsync(cancellationToken),
            AuditLogs = await audit.OrderByDescending(a => a.OccurredAt).ToListAsync(cancellationToken)
        };
    }

    public async Task<EquipmentOptions> GetOptionsAsync(EquipmentActorContext actor, CancellationToken cancellationToken = default)
    {
        actor = await RefreshAsync(actor, cancellationToken);
        if (!actor.HasRole(AssignRoles)) throw new UnauthorizedAccessException("Bạn không có quyền bàn giao thiết bị.");
        var ids = actor.AccessibleProjectIds.ToArray();
        var projects = db.Projects.AsNoTracking().Where(p => !p.IsArchived &&
            p.Status != ProjectStatus.Completed && p.Status != ProjectStatus.Cancelled);
        if (!actor.HasGlobalScope) projects = projects.Where(p => ids.Contains(p.Id));
        var projectList = await projects.OrderBy(p => p.ProjectCode).ToListAsync(cancellationToken);
        var projectIds = projectList.Select(p => p.Id).ToArray();
        var equipment = db.Equipment.AsNoTracking().Where(e => e.IsActive && e.Status == EquipmentStatus.Available &&
            !e.Assignments.Any(a => a.ReturnedAt == null));
        if (actor.Roles.Contains("Client Representative"))
            equipment = equipment.Where(e => e.Assignments.Any(a => ids.Contains(a.ProjectId)));
        return new EquipmentOptions(
            await equipment.OrderBy(e => e.EquipmentCode).ToListAsync(cancellationToken),
            projectList,
            await db.Tasks.AsNoTracking().Where(t => projectIds.Contains(t.ProjectId) && t.Status != TaskStatus.Cancelled)
                .OrderBy(t => t.Title).ToListAsync(cancellationToken),
            await db.Users.AsNoTracking().Where(u => u.IsActive &&
                !db.Employees.Any(e => e.UserId == u.Id && !e.IsActive))
                .OrderBy(u => u.FullName).ToListAsync(cancellationToken));
    }

    public async Task<HrResult<int>> SaveAsync(EquipmentEditViewModel model, EquipmentActorContext actor, CancellationToken cancellationToken = default)
    {
        actor = await RefreshAsync(actor, cancellationToken);
        var catalog = CatalogManager(actor) && !actor.Roles.Contains("Client Representative");
        if (!catalog && !actor.HasRole("Project Manager", "Site Manager")) return HrResult<int>.Denied();
        if (model.Id == 0 && !catalog) return HrResult<int>.Denied();
        var validation = HrSupport.Validate(model);
        if (validation is not null) return HrResult<int>.Fail(validation);
        if (!Enum.IsDefined(model.Status)) return HrResult<int>.Fail("Trạng thái thiết bị không hợp lệ.");
        var code = model.EquipmentCode.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(model.Name))
            return HrResult<int>.Fail("Mã và tên thiết bị không được để trống.");
        if ((await db.Equipment.AsNoTracking().Where(e => e.Id != model.Id)
            .Select(e => e.EquipmentCode).ToListAsync(cancellationToken))
            .Any(existing => existing.Trim().ToUpperInvariant() == code))
            return HrResult<int>.Fail("Mã thiết bị đã tồn tại.");

        Equipment equipment;
        if (model.Id == 0)
        {
            if (model.Status == EquipmentStatus.InUse)
                return HrResult<int>.Fail("Không thể tạo thiết bị đang sử dụng khi chưa có phiếu bàn giao.");
            equipment = new Equipment { EquipmentCode = code, Name = model.Name.Trim(), CreatedAt = DateTime.UtcNow };
            db.Equipment.Add(equipment);
        }
        else
        {
            equipment = await db.Equipment.SingleOrDefaultAsync(e => e.Id == model.Id, cancellationToken)
                ?? throw new KeyNotFoundException("Không tìm thấy thiết bị.");
            if (!catalog && !await InEquipmentScopeAsync(equipment.Id, actor, cancellationToken)) return HrResult<int>.Denied();
            if (equipment.ConcurrencyStamp != model.ConcurrencyStamp)
                return HrResult<int>.Fail("Thiết bị đã được cập nhật bởi người khác. Vui lòng tải lại.");
            if (!catalog)
            {
                equipment.Notes = model.Notes?.Trim();
                Touch(equipment);
                Audit(equipment, actor, "Updated", reason: "Cập nhật ghi chú.");
                return await SaveResultAsync(equipment, cancellationToken);
            }
            var open = await db.EquipmentAssignments.AnyAsync(a => a.EquipmentId == equipment.Id && a.ReturnedAt == null, cancellationToken);
            if ((open || equipment.Status == EquipmentStatus.InUse) &&
                (equipment.Status != model.Status || !model.IsActive))
                return HrResult<int>.Fail("Thiết bị đang bàn giao; phải thu hồi trước khi đổi trạng thái hoặc ngừng kích hoạt.");
            if (equipment.Status == EquipmentStatus.Decommissioned && model.Status != EquipmentStatus.Decommissioned)
                return HrResult<int>.Fail("Thiết bị đã thanh lý không thể trở lại sử dụng.");
            if (model.Status == EquipmentStatus.InUse && equipment.Status != EquipmentStatus.InUse)
                return HrResult<int>.Fail("Chỉ có thể chuyển sang đang sử dụng bằng cách bàn giao.");
        }

        var oldStatus = equipment.Status;
        var oldActive = equipment.IsActive;
        equipment.EquipmentCode = code;
        equipment.Name = model.Name.Trim();
        equipment.Category = model.Category?.Trim();
        equipment.BrandModel = model.BrandModel?.Trim();
        equipment.SerialNumber = model.SerialNumber?.Trim();
        equipment.PurchaseDate = model.PurchaseDate;
        equipment.Status = model.Status;
        equipment.Notes = model.Notes?.Trim();
        equipment.IsActive = model.IsActive;
        Touch(equipment);
        Audit(equipment, actor, model.Id == 0 ? "Created" : "Updated");
        if (model.Id != 0 && oldStatus != equipment.Status)
            Audit(equipment, actor, "StatusChanged", oldValue: oldStatus.ToString(), newValue: equipment.Status.ToString());
        if (model.Id != 0 && oldActive && !equipment.IsActive) Audit(equipment, actor, "Deactivated");
        return await SaveResultAsync(equipment, cancellationToken);
    }

    public async Task<HrResult<int>> AssignAsync(EquipmentAssignmentViewModel model, EquipmentActorContext actor, CancellationToken cancellationToken = default)
    {
        actor = await RefreshAsync(actor, cancellationToken);
        if (!actor.HasRole(AssignRoles) || !actor.CanViewProject(model.ProjectId)) return HrResult<int>.Denied();
        var validation = HrSupport.Validate(model);
        if (validation is not null) return HrResult<int>.Fail(validation);
        if (model.HandoverCondition is null || !Enum.IsDefined(model.HandoverCondition.Value))
            return HrResult<int>.Fail("Tình trạng bàn giao không hợp lệ.");
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            actor = await RefreshAsync(actor, cancellationToken);
            if (!actor.HasRole(AssignRoles) || !actor.CanViewProject(model.ProjectId)) return HrResult<int>.Denied();
            if (!await db.Projects.AnyAsync(p => p.Id == model.ProjectId && !p.IsArchived &&
                p.Status != ProjectStatus.Completed && p.Status != ProjectStatus.Cancelled, cancellationToken))
                return HrResult<int>.Fail("Dự án không tồn tại hoặc đã đóng.");
            if (model.TaskId.HasValue && !await db.Tasks.AnyAsync(t => t.Id == model.TaskId &&
                t.ProjectId == model.ProjectId && t.Status != TaskStatus.Cancelled, cancellationToken))
                return HrResult<int>.Fail("Công việc không thuộc dự án hoặc đã bị hủy.");
            if (!await db.Users.AnyAsync(u => u.Id == model.AssignedToId && u.IsActive, cancellationToken) ||
                await db.Employees.AnyAsync(e => e.UserId == model.AssignedToId && !e.IsActive, cancellationToken))
                return HrResult<int>.Fail("Người nhận không tồn tại hoặc đã ngừng hoạt động.");
            if (actor.Roles.Contains("Client Representative") &&
                !await InEquipmentScopeAsync(model.EquipmentId, actor, cancellationToken)) return HrResult<int>.Denied();
            var equipment = await db.Equipment.SingleOrDefaultAsync(e => e.Id == model.EquipmentId, cancellationToken);
            if (equipment is null || !equipment.IsActive || equipment.Status != EquipmentStatus.Available ||
                await db.EquipmentAssignments.AnyAsync(a => a.EquipmentId == model.EquipmentId && a.ReturnedAt == null, cancellationToken))
                return HrResult<int>.Fail("Thiết bị không tồn tại hoặc chưa sẵn sàng.");
            equipment.Status = EquipmentStatus.InUse;
            Touch(equipment);
            var assignment = new EquipmentAssignment
            {
                EquipmentId = equipment.Id, ProjectId = model.ProjectId, TaskId = model.TaskId,
                AssignedToId = model.AssignedToId, HandedOverById = actor.UserId,
                HandoverCondition = model.HandoverCondition, Notes = model.Notes?.Trim()
            };
            db.EquipmentAssignments.Add(assignment);
            Audit(equipment, actor, "Assigned", model.ProjectId, "Available", "InUse", model.Notes);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return HrResult<int>.Ok(assignment.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            return HrResult<int>.Fail("Thiết bị vừa được cập nhật bởi người khác; vui lòng tải lại.");
        }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            return HrResult<int>.Fail("Không thể bàn giao: thiết bị đã được giao hoặc dữ liệu liên quan không hợp lệ.");
        }
        catch (SqliteException e) when (e.SqliteErrorCode is 5 or 6)
        {
            return HrResult<int>.Fail("Thiết bị đang được xử lý bởi yêu cầu khác; vui lòng thử lại.");
        }
    }

    public async Task<HrResult<int>> ReturnAsync(EquipmentReturnViewModel model, EquipmentActorContext actor, CancellationToken cancellationToken = default)
    {
        actor = await RefreshAsync(actor, cancellationToken);
        if (!actor.HasRole(AssignRoles)) return HrResult<int>.Denied();
        var validation = HrSupport.Validate(model);
        if (validation is not null) return HrResult<int>.Fail(validation);
        if (model.ReturnCondition is null || !Enum.IsDefined(model.ReturnCondition.Value))
            return HrResult<int>.Fail("Tình trạng thu hồi không hợp lệ.");
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
            actor = await RefreshAsync(actor, cancellationToken);
            if (!actor.HasRole(AssignRoles)) return HrResult<int>.Denied();
            var assignment = await db.EquipmentAssignments.Include(a => a.Equipment)
                .SingleOrDefaultAsync(a => a.Id == model.AssignmentId, cancellationToken);
            if (assignment is null) return HrResult<int>.Fail("Không tìm thấy phiếu bàn giao.");
            if (!actor.CanViewProject(assignment.ProjectId)) return HrResult<int>.Denied();
            if (assignment.ReturnedAt.HasValue) return HrResult<int>.Fail("Phiếu đã được thu hồi.");
            assignment.ReturnedAt = DateTime.UtcNow;
            assignment.ReturnedById = actor.UserId;
            assignment.ReturnCondition = model.ReturnCondition;
            assignment.ReturnNotes = model.ReturnNotes?.Trim();
            var equipment = assignment.Equipment;
            equipment.Status = model.SendToMaintenance ? EquipmentStatus.Maintenance : model.ReturnCondition switch
            {
                EquipmentCondition.Good => EquipmentStatus.Available,
                EquipmentCondition.NeedsMaintenance => EquipmentStatus.Maintenance,
                _ => EquipmentStatus.Damaged
            };
            Touch(equipment);
            Audit(equipment, actor, "Returned", assignment.ProjectId, "InUse", equipment.Status.ToString(), model.ReturnNotes);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return HrResult<int>.Ok(assignment.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            return HrResult<int>.Fail("Phiếu hoặc thiết bị vừa được cập nhật; vui lòng tải lại.");
        }
        catch (SqliteException e) when (e.SqliteErrorCode is 5 or 6)
        {
            return HrResult<int>.Fail("Thiết bị đang được xử lý bởi yêu cầu khác; vui lòng thử lại.");
        }
    }

    public async Task<HrResult<int>> LogMaintenanceAsync(EquipmentMaintenanceViewModel model, EquipmentActorContext actor, CancellationToken cancellationToken = default)
    {
        actor = await RefreshAsync(actor, cancellationToken);
        if (!actor.HasRole(MaintenanceRoles)) return HrResult<int>.Denied();
        if (!actor.HasGlobalScope && (!model.ProjectId.HasValue || !actor.CanViewProject(model.ProjectId.Value)))
            return HrResult<int>.Denied();
        if (model.ProjectId.HasValue && (!actor.CanViewProject(model.ProjectId.Value) ||
            !await db.EquipmentAssignments.AnyAsync(a => a.EquipmentId == model.EquipmentId && a.ProjectId == model.ProjectId, cancellationToken)))
            return HrResult<int>.Denied();
        var validation = HrSupport.Validate(model);
        if (validation is not null) return HrResult<int>.Fail(validation);
        if (model.MaintenanceType is not ("Periodic" or "Repair" or "Inspection") ||
            model.PerformedAt == default || model.CompletedAt < model.PerformedAt ||
            model.Cost < 0 || !Enum.IsDefined(model.StatusAfter))
            return HrResult<int>.Fail("Thông tin bảo trì không hợp lệ.");
        var equipment = await db.Equipment.SingleOrDefaultAsync(e => e.Id == model.EquipmentId, cancellationToken);
        if (equipment is null) return HrResult<int>.Fail("Không tìm thấy thiết bị.");
        if (equipment.Status is EquipmentStatus.InUse or EquipmentStatus.Decommissioned ||
            await db.EquipmentAssignments.AnyAsync(a => a.EquipmentId == equipment.Id && a.ReturnedAt == null, cancellationToken))
            return HrResult<int>.Fail("Thiết bị đang bàn giao hoặc đã thanh lý không thể bảo trì.");
        if (model.StatusAfter is not (EquipmentStatus.Available or EquipmentStatus.Maintenance or EquipmentStatus.Damaged) ||
            model.CompletedAt is null && model.StatusAfter != EquipmentStatus.Maintenance)
            return HrResult<int>.Fail("Trạng thái sau bảo trì không hợp lệ.");
        if (!actor.HasRole("Admin", "Project Director", "Project Manager", "Site Manager", "Materials Staff") &&
            model.StatusAfter != equipment.Status)
            return HrResult<int>.Denied();
        var oldStatus = equipment.Status;
        equipment.Status = model.StatusAfter;
        Touch(equipment);
        var log = new EquipmentMaintenanceLog
        {
            EquipmentId = equipment.Id, ProjectId = model.ProjectId, MaintenanceType = model.MaintenanceType,
            PerformedAt = model.PerformedAt, CompletedAt = model.CompletedAt, Cost = model.Cost,
            VendorOrAssignee = model.VendorOrAssignee?.Trim(), Notes = model.Notes?.Trim(), CreatedByUserId = actor.UserId
        };
        db.EquipmentMaintenanceLogs.Add(log);
        Audit(equipment, actor, "MaintenanceLogged", model.ProjectId, oldStatus.ToString(), equipment.Status.ToString(), model.Notes);
        if (oldStatus != equipment.Status)
            Audit(equipment, actor, "StatusChanged", model.ProjectId, oldStatus.ToString(), equipment.Status.ToString(), model.Notes);
        var result = await SaveResultAsync(equipment, cancellationToken);
        return result.Succeeded ? HrResult<int>.Ok(log.Id) : result;
    }

    private static void Touch(Equipment equipment)
    {
        equipment.UpdatedAt = DateTime.UtcNow;
        equipment.ConcurrencyStamp = Guid.NewGuid();
    }

    private void Audit(Equipment equipment, EquipmentActorContext actor, string action, int? projectId = null,
        string? oldValue = null, string? newValue = null, string? reason = null)
    {
        db.EquipmentAuditLogs.Add(new EquipmentAuditLog
        {
            Equipment = equipment, Action = action, ActorUserId = actor.UserId,
            ActorRole = actor.Roles.OrderBy(role => role, StringComparer.Ordinal).FirstOrDefault(),
            ProjectId = projectId, OldValue = oldValue, NewValue = newValue, ReasonOrNotes = reason?.Trim()
        });
    }

    private async Task<HrResult<int>> SaveResultAsync(Equipment equipment, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return HrResult<int>.Ok(equipment.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            return HrResult<int>.Fail("Thiết bị vừa được cập nhật bởi người khác; vui lòng tải lại.");
        }
        catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            return HrResult<int>.Fail("Không thể lưu thiết bị do mã trùng hoặc quan hệ dữ liệu không hợp lệ.");
        }
    }
}
