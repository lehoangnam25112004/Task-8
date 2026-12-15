using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Services;

public sealed class EquipmentCategoryService(ApplicationDbContext db)
{
    private async Task RequireManager(string userId, CancellationToken ct)
    {
        var actor = await EquipmentActorContext.LoadAsync(db, userId, ct);
        if (actor is null || actor.Roles.Contains("Client Representative") ||
            !actor.HasRole("Admin", "Project Director", "Materials Staff"))
            throw new UnauthorizedAccessException("Bạn không có quyền quản lý nhóm thiết bị.");
    }

    public async Task<EquipmentCategoryEditViewModel?> GetAsync(int id, string userId, CancellationToken ct)
    {
        await RequireManager(userId, ct);
        return await db.EquipmentCategories.AsNoTracking().Where(item => item.Id == id)
            .Select(item => new EquipmentCategoryEditViewModel { Id = item.Id, Name = item.Name,
                Description = item.Description, IsActive = item.IsActive, ConcurrencyStamp = item.ConcurrencyStamp })
            .SingleOrDefaultAsync(ct);
    }

    public async Task<(bool Succeeded, string? Error)> SaveAsync(EquipmentCategoryEditViewModel model, string userId, CancellationToken ct)
    {
        await RequireManager(userId, ct);
        model.Name = MaterialCategoryService.Clean(model.Name ?? "");
        if (HrSupport.Validate(model) is { } validation) return (false, validation);
        if (string.IsNullOrWhiteSpace(model.Name)) return (false, "Vui lòng nhập tên nhóm.");
        var normalized = MaterialCategoryService.Normalize(model.Name);
        if (normalized.Length > 100) return (false, "Tên nhóm thiết bị quá dài sau chuẩn hóa.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (await db.EquipmentCategories.AnyAsync(item => item.NormalizedName == normalized && item.Id != model.Id, ct))
                return (false, "Tên nhóm thiết bị đã tồn tại.");
            var group = model.Id == 0 ? new EquipmentCategory() :
                await db.EquipmentCategories.SingleOrDefaultAsync(item => item.Id == model.Id, ct);
            if (group is null) return (false, "Không tìm thấy nhóm thiết bị.");
            if (model.Id != 0 && group.ConcurrencyStamp != model.ConcurrencyStamp)
                return (false, "Dữ liệu đã thay đổi. Vui lòng tải lại.");
            var oldName = group.Name;
            var oldNormalized = group.NormalizedName;
            if (normalized != oldNormalized)
            {
                var existingNames = await db.Equipment.AsNoTracking().Where(item => item.Category != null)
                    .Select(item => item.Category!).ToListAsync(ct);
                if (existingNames.Any(name => MaterialCategoryService.Normalize(name) == normalized))
                    return (false, "Tên nhóm thiết bị đã tồn tại.");
            }
            if (model.Id == 0) db.EquipmentCategories.Add(group);
            group.Name = model.Name;
            group.NormalizedName = normalized;
            group.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
            group.IsActive = model.IsActive;
            group.ConcurrencyStamp = Guid.NewGuid().ToString();
            if (model.Id != 0 && oldName != group.Name)
            {
                var items = await db.Equipment.Where(item => item.Category != null).ToListAsync(ct);
                foreach (var item in items.Where(item => MaterialCategoryService.Normalize(item.Category!) == oldNormalized))
                {
                    var previous = item.Category;
                    item.Category = group.Name;
                    item.ConcurrencyStamp = Guid.NewGuid();
                    db.EquipmentAuditLogs.Add(new EquipmentAuditLog { EquipmentId = item.Id, Action = "CategoryChanged",
                        OldValue = previous, NewValue = group.Name, ActorUserId = userId });
                }
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return (true, null);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (false, "Dữ liệu đã thay đổi. Vui lòng tải lại.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (false, "Tên nhóm thiết bị đã tồn tại hoặc dữ liệu không hợp lệ.");
        }
        catch (Exception ex) when (ex is SqliteException { SqliteErrorCode: 5 or 6 } ||
            ex is DbUpdateException { InnerException: SqliteException { SqliteErrorCode: 5 or 6 } })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (false, "Dữ liệu đang được cập nhật. Vui lòng thử lại.");
        }
    }

    public async Task<(bool Succeeded, string? Error)> ToggleAsync(int id, string stamp, string userId, CancellationToken ct)
    {
        await RequireManager(userId, ct);
        var group = await db.EquipmentCategories.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, ct);
        if (group is null) return (false, "Không tìm thấy nhóm thiết bị.");
        return await SaveAsync(new EquipmentCategoryEditViewModel { Id = id, Name = group.Name,
            Description = group.Description, IsActive = !group.IsActive, ConcurrencyStamp = stamp }, userId, ct);
    }
}
