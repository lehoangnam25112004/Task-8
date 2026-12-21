using System.Globalization;
using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class MaterialService(ApplicationDbContext db) : IMaterialService
{
    public async Task<bool> CanReadCatalogAsync(string actorUserId, CancellationToken cancellationToken = default)
    {
        try { return (await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken)).CanReadCatalog; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public async Task<MaterialIndexViewModel> GetIndexAsync(string actorUserId, CancellationToken cancellationToken = default)
    {
        var access = await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken);
        MaterialAccess.Require(access.CanReadCatalog);
        var stock = access.CanSeeStock;
        var materials = await db.Materials.AsNoTracking().OrderBy(item => item.MaterialCode)
            .Select(item => new MaterialCatalogRow(item.Id, item.MaterialCode, item.Name, item.Unit,
                item.IsActive, stock ? item.CurrentStock : null, item.Category)).ToListAsync(cancellationToken);
        var groups = await new MaterialCategoryService(db).ListAsync(actorUserId, cancellationToken);
        var requests = access.CanReadRequests
            ? await Requests().Where(request => access.ProjectIds.Contains(request.ProjectId))
                .OrderByDescending(request => request.RequestedAt).ToListAsync(cancellationToken)
            : [];
        return new MaterialIndexViewModel
        {
            Materials = materials, Requests = requests.Select(request => Row(request, access)).ToList(),
            CanManageCatalog = access.CanManageCatalog, CanCreateRequests = access.CanCreateRequests,
            CanReadRequests = access.CanReadRequests, CanReadHistory = access.CanReadHistory, CanSeeStock = stock,
            CanAdjustStock = access.CanAdjustStock, Categories = groups
        };
    }

    public async Task<MaterialEditViewModel?> GetMaterialAsync(int id, string actorUserId, CancellationToken cancellationToken = default)
    {
        var access = await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken);
        MaterialAccess.Require(access.CanManageCatalog);
        return await db.Materials.AsNoTracking().Where(item => item.Id == id).Select(item => new MaterialEditViewModel
        {
            Id = item.Id, MaterialCode = item.MaterialCode, Name = item.Name, Unit = item.Unit,
            Category = item.Category, CurrentStock = item.CurrentStock, IsActive = item.IsActive, ConcurrencyStamp = item.ConcurrencyStamp
        }).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<MaterialOptionsViewModel> GetOptionsAsync(string actorUserId, CancellationToken cancellationToken = default)
    {
        var access = await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken);
        MaterialAccess.Require(access.CanManageCatalog || access.CanCreateRequests);
        var ids = access.WritableProjectIds;
        return new MaterialOptionsViewModel
        {
            Projects = await db.Projects.AsNoTracking().Where(item => ids.Contains(item.Id))
                .OrderBy(item => item.ProjectCode).ToListAsync(cancellationToken),
            Tasks = await db.Tasks.AsNoTracking().Where(item => ids.Contains(item.ProjectId))
                .OrderBy(item => item.Title).ToListAsync(cancellationToken),
            Materials = await db.Materials.AsNoTracking().Where(item => item.IsActive)
                .OrderBy(item => item.MaterialCode).ToListAsync(cancellationToken)
        };
    }

    public async Task<MaterialRequestDetailsViewModel?> GetRequestAsync(int id, string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var access = await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken);
        MaterialAccess.Require(access.CanReadRequests);
        var request = await Requests().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (request is null) return null;
        MaterialAccess.Require(access.CanViewProject(request.ProjectId));
        return new MaterialRequestDetailsViewModel { Row = Row(request, access) };
    }

    public async Task<MaterialHistoryViewModel> GetHistoryAsync(string actorUserId, CancellationToken cancellationToken = default)
    {
        var access = await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken);
        MaterialAccess.Require(access.CanReadHistory);
        var ids = access.ProjectIds;
        var auditLogs = await db.MaterialAuditLogs.AsNoTracking()
            .Where(item => item.ProjectId != null && ids.Contains(item.ProjectId.Value) ||
                item.ProjectId == null && access.CanManageCatalog)
            .OrderByDescending(item => item.Id).ToListAsync(cancellationToken);
        var actorIds = auditLogs.Select(item => item.PerformedByUserId).Distinct().ToArray();
        var actors = await db.Users.AsNoTracking().Where(user => actorIds.Contains(user.Id))
            .Select(user => new { user.Id, user.FullName, user.UserName, user.Email })
            .ToListAsync(cancellationToken);
        var requestMaterials = auditLogs.Where(item => item.EntityType == "MaterialRequest")
            .ToDictionary(item => item.Id, item => MaterialAuditPresentation.ReferencedMaterialIds(item.Action, item.Detail));
        var materialIds = auditLogs.Where(item => item.EntityType == "Material").Select(item => item.EntityId)
            .Concat(requestMaterials.Values.SelectMany(item => item)).Distinct().ToArray();
        var auditMaterials = await db.Materials.AsNoTracking().Where(item => materialIds.Contains(item.Id))
            .Select(item => new { item.Id, item.MaterialCode, item.Name }).ToListAsync(cancellationToken);
        var materialNames = auditMaterials.ToDictionary(item => item.Id, item => $"{item.MaterialCode} — {item.Name}");
        return new MaterialHistoryViewModel
        {
            Transactions = await db.MaterialTransactions.AsNoTracking().Include(item => item.Material)
                .Include(item => item.Project).Include(item => item.PerformedBy)
                .Where(item => ids.Contains(item.ProjectId)).OrderByDescending(item => item.Id).ToListAsync(cancellationToken),
            AuditLogs = auditLogs,
            AuditActorNames = actors.ToDictionary(user => user.Id,
                user => MaterialAuditPresentation.ActorName(user.FullName, user.UserName, user.Email, user.Id)),
            AuditMaterialNames = materialNames,
            AuditRequestMaterialNames = requestMaterials.ToDictionary(item => item.Key,
                item => string.Join(", ", item.Value.Where(materialNames.ContainsKey).Select(id => materialNames[id])))
        };
    }

    public async Task<(bool Succeeded, string? Error)> SaveMaterialAsync(MaterialEditViewModel model,
        string actorUserId, CancellationToken cancellationToken = default)
    {
        return await WriteAsync(async () =>
        {
            var access = await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken);
            MaterialAccess.Require(access.CanManageCatalog);
            if (string.IsNullOrWhiteSpace(model.MaterialCode) || string.IsNullOrWhiteSpace(model.Name) ||
                string.IsNullOrWhiteSpace(model.Unit)) return (false, "Mã, tên và đơn vị tính không được để trống.");
            model.MaterialCode = model.MaterialCode.Trim().ToUpperInvariant();
            model.Name = model.Name.Trim();
            model.Unit = model.Unit.Trim();
            if (HrSupport.Validate(model) is { } validation) return (false, validation);
            if (!MaterialQuantity.IsValid(model.CurrentStock, true)) return (false, "Tồn kho phải không âm và tối đa 3 chữ số thập phân.");
            var code = model.MaterialCode.Trim().ToUpperInvariant();
            var name = model.Name.Trim();
            var normalized = HrText.NormalizeName(name);
            if (code.Length == 0 || name.Length == 0 || string.IsNullOrWhiteSpace(model.Unit))
                return (false, "Mã, tên và đơn vị tính không được để trống.");
            if (await db.Materials.AnyAsync(item => item.Id != model.Id &&
                    (item.MaterialCode == code || item.NormalizedName == normalized), cancellationToken))
                return (false, "Mã hoặc tên vật tư đã tồn tại.");
            var material = model.Id == 0
                ? new Material { MaterialCode = code, Name = name, Unit = model.Unit.Trim() }
                : await db.Materials.SingleOrDefaultAsync(item => item.Id == model.Id, cancellationToken);
            if (material is null) return (false, "Không tìm thấy vật tư.");
            if (model.Id != 0) await db.Entry(material).ReloadAsync(cancellationToken);
            if (model.Id != 0 && material.ConcurrencyStamp != model.ConcurrencyStamp)
                return (false, Conflict);
            if (model.Id != 0 && model.CurrentStock != material.CurrentStock)
                return (false, "Không được sửa tồn kho qua danh mục. Hãy tải lại dữ liệu và sử dụng giao dịch kho.");
            var categoryName = string.IsNullOrWhiteSpace(model.Category) ? null : MaterialCategoryService.Clean(model.Category);
            if (categoryName is not null)
            {
                var categoryKey = MaterialCategoryService.Normalize(categoryName);
                var group = await db.MaterialCategories.SingleOrDefaultAsync(item => item.NormalizedName == categoryKey, cancellationToken);
                if (group is null)
                {
                    group = new MaterialCategory { Name = categoryName, NormalizedName = categoryKey };
                    db.MaterialCategories.Add(group);
                }
                else if (!group.IsActive && (model.Id == 0 || material.Category is null ||
                             MaterialCategoryService.Normalize(material.Category) != categoryKey))
                    return (false, "Nhóm vật tư đã ngừng hoạt động.");
                categoryName = group.Name;
            }
            if (model.Id == 0 && model.CurrentStock > 0)
            {
                if (!model.OpeningProjectId.HasValue) return (false, "Vui lòng chọn dự án cho giao dịch tồn đầu.");
                MaterialAccess.Require(access.CanViewProject(model.OpeningProjectId.Value));
                if (!access.CanWriteProject(model.OpeningProjectId.Value)) return (false, ClosedProject);
            }
            var before = model.Id == 0 ? null : Snapshot(material);
            if (model.Id == 0) db.Materials.Add(material);
            material.MaterialCode = code;
            material.Name = name;
            material.Category = categoryName;
            material.Unit = model.Unit.Trim();
            material.IsActive = model.IsActive;
            if (model.Id == 0) material.CurrentStock = model.CurrentStock;
            await db.SaveChangesAsync(cancellationToken);
            Audit("Material", material.Id, model.Id == 0 ? "CreateMaterial" : "UpdateMaterial",
                actorUserId, null, before, Snapshot(material));
            if (before is not null && before.IsActive != material.IsActive)
                Audit("Material", material.Id, "ToggleMaterialActive", actorUserId, null, before, Snapshot(material));
            if (model.Id == 0 && material.CurrentStock > 0)
            {
                var receipt = new MaterialTransaction
                {
                    MaterialId = material.Id, ProjectId = model.OpeningProjectId!.Value,
                    Quantity = material.CurrentStock, QuantityBefore = 0, QuantityAfter = material.CurrentStock,
                    Type = MaterialTransactionType.Receipt, PerformedById = actorUserId, Notes = "Tồn khởi tạo."
                };
                db.MaterialTransactions.Add(receipt);
                Audit("Material", material.Id, "OpeningReceipt", actorUserId, receipt.ProjectId,
                    new { Stock = 0 }, new { Stock = material.CurrentStock });
            }
            return (true, null);
        }, cancellationToken);
    }

    public Task<(bool Succeeded, string? Error)> AdjustStockAsync(MaterialAdjustmentViewModel model,
        string actorUserId, CancellationToken cancellationToken = default) => WriteAsync(async () =>
    {
        var access = await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken);
        MaterialAccess.Require(access.CanManageCatalog && access.CanViewProject(model.ProjectId));
        if (!access.CanWriteProject(model.ProjectId)) return (false, ClosedProject);
        if (HrSupport.Validate(model) is { } validation) return (false, validation);
        if (!model.Kind.HasValue || !Enum.IsDefined(model.Kind.Value) ||
            !MaterialQuantity.IsValid(model.Quantity, false) || string.IsNullOrWhiteSpace(model.Reason))
            return (false, "Loại giao dịch, số lượng hoặc lý do không hợp lệ.");
        var material = await db.Materials.SingleOrDefaultAsync(item => item.Id == model.MaterialId, cancellationToken);
        if (material is null || !material.IsActive) return (false, "Vật tư không tồn tại hoặc đã ngừng hoạt động.");
        await db.Entry(material).ReloadAsync(cancellationToken);
        if (!material.IsActive) return (false, "Vật tư đã ngừng hoạt động.");
        if (material.ConcurrencyStamp != model.ConcurrencyStamp) return (false, Conflict);
        var before = material.CurrentStock;
        var quantity = model.Kind == MaterialAdjustmentKind.Decrease ? -model.Quantity : model.Quantity;
        var after = before + quantity;
        if (!MaterialQuantity.IsValid(after, true))
            return (false, "Tồn sau giao dịch không được âm hoặc vượt giới hạn cho phép.");
        material.CurrentStock = after;
        var reason = model.Reason.Trim();
        db.MaterialTransactions.Add(new MaterialTransaction
        {
            MaterialId = material.Id, ProjectId = model.ProjectId, Type = MaterialTransactionType.Adjustment,
            AdjustmentKind = model.Kind, Quantity = quantity, QuantityBefore = before, QuantityAfter = after,
            PerformedById = actorUserId, Notes = reason
        });
        Audit("Material", material.Id, "AdjustStock", actorUserId, model.ProjectId,
            new { Stock = before }, new { Stock = after, Quantity = quantity, Kind = model.Kind.ToString(), Reason = reason });
        return (true, null);
    }, cancellationToken);

    public Task<(bool Succeeded, string? Error)> CreateRequestAsync(MaterialRequestCreateViewModel model,
        string actorUserId, CancellationToken cancellationToken = default) =>
        SaveRequestAsync(model, actorUserId, false, cancellationToken);

    public Task<(bool Succeeded, string? Error)> UpdateRequestAsync(MaterialRequestCreateViewModel model,
        string actorUserId, CancellationToken cancellationToken = default) =>
        SaveRequestAsync(model, actorUserId, true, cancellationToken);

    private Task<(bool Succeeded, string? Error)> SaveRequestAsync(MaterialRequestCreateViewModel model,
        string actorUserId, bool editing, CancellationToken ct) => WriteAsync(async () =>
    {
        var access = await MaterialAccess.LoadAsync(db, actorUserId, ct);
        MaterialAccess.Require(access.CanReadRequests);
        MaterialRequest? request = null;
        if (editing)
        {
            request = await LoadRequestAsync(model.Id, ct);
            if (request is null) return (false, "Không tìm thấy phiếu.");
            MaterialAccess.Require(access.CanViewProject(request.ProjectId) &&
                (access.IsGlobal || request.RequestedById == actorUserId));
            if (request.Status != MaterialRequestStatus.Pending) return (false, "Chỉ được sửa phiếu chờ duyệt.");
            if (request.ProjectId != model.ProjectId) return (false, "Không được đổi dự án của phiếu.");
            if (request.ConcurrencyStamp != model.ConcurrencyStamp) return (false, Conflict);
        }
        else if (model.Id != 0) return (false, "Mã phiếu không hợp lệ khi tạo mới.");
        MaterialAccess.Require(access.CanViewProject(model.ProjectId));
        if (!access.CanWriteProject(model.ProjectId)) return (false, ClosedProject);
        if (HrSupport.Validate(model) is { } validation) return (false, validation);
        if (model.TaskId.HasValue && !await db.Tasks.AnyAsync(item =>
                item.Id == model.TaskId.Value && item.ProjectId == model.ProjectId, ct))
            return (false, "Công việc không thuộc dự án.");
        if (model.Items is null || model.Items.Count == 0) return (false, "Phiếu phải có ít nhất một vật tư.");
        if (model.Items.Any(item => HrSupport.Validate(item) != null || !MaterialQuantity.IsValid(item.QuantityRequested, false)))
            return (false, "Mỗi dòng phải chọn vật tư và số lượng lớn hơn 0, tối đa 3 chữ số thập phân.");
        var ids = model.Items.Select(item => item.MaterialId).ToArray();
        if (ids.Distinct().Count() != ids.Length) return (false, "Không được trùng vật tư trên cùng phiếu.");
        var oldItems = editing ? await db.MaterialRequestItems.Where(item => item.MaterialRequestId == model.Id).ToListAsync(ct) : [];
        foreach (var item in oldItems) await db.Entry(item).ReloadAsync(ct);
        var existingIds = oldItems.Select(item => item.MaterialId).ToArray();
        var validMaterials = await db.Materials.CountAsync(item => ids.Contains(item.Id) &&
            (item.IsActive || editing && existingIds.Contains(item.Id)), ct);
        if (validMaterials != ids.Length) return (false, "Vật tư không tồn tại hoặc đã ngừng hoạt động; không được thêm mới.");
        var before = request is null ? null : new { request.TaskId, request.Notes,
            Items = oldItems.Select(item => new { item.MaterialId, item.QuantityRequested }).ToArray() };
        if (request is null)
        {
            request = new MaterialRequest { ProjectId = model.ProjectId, RequestedById = actorUserId };
            db.MaterialRequests.Add(request);
        }
        request.TaskId = model.TaskId;
        request.Notes = model.Notes?.Trim();
        request.ConcurrencyStamp = Guid.NewGuid().ToString();
        foreach (var old in oldItems.Where(item => !ids.Contains(item.MaterialId))) db.MaterialRequestItems.Remove(old);
        foreach (var line in model.Items)
        {
            var item = oldItems.SingleOrDefault(item => item.MaterialId == line.MaterialId);
            if (item is null) request.Items.Add(new MaterialRequestItem { MaterialId = line.MaterialId, QuantityRequested = line.QuantityRequested });
            else item.QuantityRequested = line.QuantityRequested;
        }
        await db.SaveChangesAsync(ct);
        Audit("MaterialRequest", request.Id, editing ? "UpdateRequest" : "CreateRequest", actorUserId, request.ProjectId,
            before, new { request.TaskId, request.Notes, Items = model.Items });
        return (true, null);
    }, ct);

    public Task<(bool Succeeded, string? Error)> SetRequestStatusAsync(int requestId, MaterialRequestStatus status,
        string actorUserId, string concurrencyStamp, string? rejectionReason = null,
        CancellationToken cancellationToken = default) => WriteAsync(async () =>
    {
        var access = await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken);
        MaterialAccess.Require(access.CanReviewAnyProject);
        var request = await LoadRequestAsync(requestId, cancellationToken);
        if (request is null) return (false, "Không tìm thấy phiếu.");
        MaterialAccess.Require(access.HasReviewRole(request.ProjectId));
        if (!access.CanWriteProject(request.ProjectId)) return (false, ClosedProject);
        if (request.Status != MaterialRequestStatus.Pending || request.ConcurrencyStamp != concurrencyStamp)
            return (false, Conflict);
        if (request.RequestedById == actorUserId) return (false, "Không được tự duyệt hoặc tự từ chối phiếu do mình lập.");
        if (status is not (MaterialRequestStatus.Approved or MaterialRequestStatus.Rejected))
            return (false, "Trạng thái xử lý không hợp lệ.");
        if (status == MaterialRequestStatus.Rejected &&
            (string.IsNullOrWhiteSpace(rejectionReason) || rejectionReason.Trim().Length > 500))
            return (false, "Lý do từ chối là bắt buộc và tối đa 500 ký tự.");
        var before = request.Status;
        request.Status = status;
        if (status == MaterialRequestStatus.Approved)
        {
            request.ApprovedById = actorUserId;
            request.ApprovedAt = DateTime.UtcNow;
        }
        else
        {
            request.RejectedById = actorUserId;
            request.RejectedAt = DateTime.UtcNow;
            request.RejectionReason = rejectionReason!.Trim();
        }
        Audit("MaterialRequest", request.Id, status == MaterialRequestStatus.Approved ? "ApproveRequest" : "RejectRequest",
            actorUserId, request.ProjectId, new { Status = before },
            new { request.Status, request.RejectionReason });
        return (true, null);
    }, cancellationToken);

    public Task<(bool Succeeded, string? Error)> IssueRequestAsync(int requestId, string actorUserId,
        MaterialIssueViewModel model, CancellationToken cancellationToken = default) => WriteAsync(async () =>
    {
        var access = await MaterialAccess.LoadAsync(db, actorUserId, cancellationToken);
        MaterialAccess.Require(access.HasIssueRole);
        var request = await LoadRequestAsync(requestId, cancellationToken);
        if (request is null) return (false, "Không tìm thấy phiếu.");
        MaterialAccess.Require(access.CanViewProject(request.ProjectId));
        if (!access.CanWriteProject(request.ProjectId)) return (false, ClosedProject);
        if (request.Status != MaterialRequestStatus.Approved || request.ConcurrencyStamp != model.ConcurrencyStamp)
            return (false, "Chỉ phiếu đã duyệt và chưa bị thay đổi mới được xuất vật tư. " + Conflict);
        if (HrSupport.Validate(model) is { } validation) return (false, validation);
        var items = await db.MaterialRequestItems.Where(item => item.MaterialRequestId == requestId).ToListAsync(cancellationToken);
        if (items.Count == 0) return (false, "Phiếu không có dòng vật tư hợp lệ.");
        foreach (var item in items) await db.Entry(item).ReloadAsync(cancellationToken);
        var ids = items.Select(item => item.MaterialId).ToArray();
        var materials = await db.Materials.Where(item => ids.Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        foreach (var material in materials.Values) await db.Entry(material).ReloadAsync(cancellationToken);
        foreach (var item in items)
        {
            if (!MaterialQuantity.IsValid(item.QuantityRequested, false)) return (false, "Số lượng trên phiếu không hợp lệ.");
            if (!materials.TryGetValue(item.MaterialId, out var material)) return (false, "Không tìm thấy vật tư trên phiếu.");
            if (material.CurrentStock < item.QuantityRequested)
                return (false, $"Vật tư {material.MaterialCode} - {material.Name} thiếu {(item.QuantityRequested - material.CurrentStock).ToString("0.###", CultureInfo.InvariantCulture)} {material.Unit}.");
        }
        foreach (var item in items)
        {
            var material = materials[item.MaterialId];
            var before = material.CurrentStock;
            material.CurrentStock -= item.QuantityRequested;
            item.QuantityIssued = item.QuantityRequested;
            db.MaterialTransactions.Add(new MaterialTransaction
            {
                MaterialId = material.Id, MaterialRequestId = requestId, ProjectId = request.ProjectId,
                TaskId = request.TaskId, Quantity = -item.QuantityRequested,
                QuantityBefore = before, QuantityAfter = material.CurrentStock,
                Type = MaterialTransactionType.Issue, PerformedById = actorUserId,
                Notes = model.HandoverNote?.Trim()
            });
        }
        request.Status = MaterialRequestStatus.Issued;
        request.IssuedById = actorUserId;
        request.IssuedAt = DateTime.UtcNow;
        request.ReceiverName = model.ReceiverName?.Trim();
        request.HandoverNote = model.HandoverNote?.Trim();
        request.DocumentReference = model.DocumentReference?.Trim();
        Audit("MaterialRequest", requestId, "IssueRequest", actorUserId, request.ProjectId,
            new { Status = MaterialRequestStatus.Approved },
            new { request.Status, request.ReceiverName, request.HandoverNote, request.DocumentReference,
                Lines = items.Select(item => new { item.MaterialId, item.QuantityIssued }).ToArray() });
        return (true, null);
    }, cancellationToken);

    private const string Conflict = "Dữ liệu đã được xử lý hoặc thay đổi đồng thời. Vui lòng tải lại trang.";
    private const string ClosedProject = "Dự án đã hoàn thành, đã hủy hoặc lưu trữ; không được ghi vật tư.";
    private IQueryable<MaterialRequest> Requests() => db.MaterialRequests.AsNoTracking()
        .Include(item => item.Project).Include(item => item.RequestedBy)
        .Include(item => item.Items).ThenInclude(item => item.Material);
    private static MaterialRequestRow Row(MaterialRequest request, MaterialAccess access) =>
        new(request, access.CanEdit(request), access.CanReview(request), access.CanIssue(request));
    private static MaterialCatalogRow Snapshot(Material material) =>
        new(material.Id, material.MaterialCode, material.Name, material.Unit, material.IsActive, material.CurrentStock, material.Category);
    private async Task<MaterialRequest?> LoadRequestAsync(int id, CancellationToken ct)
    {
        var request = await db.MaterialRequests.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (request is not null) await db.Entry(request).ReloadAsync(ct);
        return request;
    }
    private void Audit(string type, int id, string action, string actor, int? projectId, object? before, object after) =>
        db.MaterialAuditLogs.Add(new MaterialAuditLog
        {
            EntityType = type, EntityId = id, Action = action, PerformedByUserId = actor, ProjectId = projectId,
            Detail = JsonSerializer.Serialize(new { OldValue = before, NewValue = after })
        });

    private async Task<(bool Succeeded, string? Error)> WriteAsync(
        Func<Task<(bool Succeeded, string? Error)>> operation, CancellationToken ct)
    {
        try { return await ExecuteWriteAsync(operation, ct); }
        catch (SqliteException exception) when (exception.SqliteErrorCode is 5 or 6)
        {
            return (false, Conflict);
        }
    }

    private async Task<(bool Succeeded, string? Error)> ExecuteWriteAsync(
        Func<Task<(bool Succeeded, string? Error)>> operation, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await operation();
            if (!result.Succeeded)
            {
                await transaction.RollbackAsync(ct);
                db.ChangeTracker.Clear();
                return result;
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (false, Conflict);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (false, "Không thể lưu vật tư: mã/tên bị trùng hoặc dữ liệu vi phạm ràng buộc.");
        }
        catch (Exception exception) when (exception is SqliteException { SqliteErrorCode: 5 or 6 } ||
            exception is DbUpdateException { InnerException: SqliteException { SqliteErrorCode: 5 or 6 } })
        {
            await transaction.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (false, Conflict);
        }
    }
}
