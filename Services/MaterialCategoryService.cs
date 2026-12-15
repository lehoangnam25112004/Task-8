using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.ViewModels;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class MaterialCategoryService(ApplicationDbContext db)
{
    public static string Clean(string value) => Regex.Replace(value.Trim().Normalize(NormalizationForm.FormC), @"\s+", " ");
    public static string Normalize(string value) => Clean(value).ToUpperInvariant();

    public async Task<IReadOnlyList<MaterialCategoryRow>> ListAsync(string userId, CancellationToken ct = default)
    {
        var access = await MaterialAccess.LoadAsync(db, userId, ct);
        MaterialAccess.Require(access.CanReadCatalog);
        var groups = await db.MaterialCategories.AsNoTracking().OrderBy(item => item.Name).ToListAsync(ct);
        var names = await db.Materials.AsNoTracking().Where(item => item.Category != null)
            .Select(item => item.Category!).ToListAsync(ct);
        var counts = names.GroupBy(Normalize).ToDictionary(group => group.Key, group => group.Count());
        return groups.Select(group => new MaterialCategoryRow(group, counts.GetValueOrDefault(group.NormalizedName))).ToList();
    }

    public async Task<MaterialCategoryEditViewModel?> GetAsync(int id, string userId, CancellationToken ct = default)
    {
        MaterialAccess.Require((await MaterialAccess.LoadAsync(db, userId, ct)).CanManageCatalog);
        return await db.MaterialCategories.AsNoTracking().Where(item => item.Id == id)
            .Select(item => new MaterialCategoryEditViewModel { Id = item.Id, Name = item.Name,
                Description = item.Description, ConcurrencyStamp = item.ConcurrencyStamp }).SingleOrDefaultAsync(ct);
    }

    public async Task<(bool Succeeded, string? Error)> SaveAsync(MaterialCategoryEditViewModel model,
        string userId, CancellationToken ct = default)
    {
        MaterialAccess.Require((await MaterialAccess.LoadAsync(db, userId, ct)).CanManageCatalog);
        model.Name = Clean(model.Name ?? "");
        if (HrSupport.Validate(model) is { } validation) return (false, validation);
        if (string.IsNullOrWhiteSpace(model.Name)) return (false, "Vui lòng nhập tên nhóm.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var normalized = Normalize(model.Name);
            if (await db.MaterialCategories.AnyAsync(item => item.NormalizedName == normalized && item.Id != model.Id, ct))
                return (false, "Tên nhóm vật tư đã tồn tại.");
            var group = model.Id == 0 ? new MaterialCategory() :
                await db.MaterialCategories.SingleOrDefaultAsync(item => item.Id == model.Id, ct);
            if (group is null) return (false, "Không tìm thấy nhóm vật tư.");
            if (model.Id != 0 && group.ConcurrencyStamp != model.ConcurrencyStamp)
                return (false, "Dữ liệu đã thay đổi. Vui lòng tải lại.");
            var oldName = group.Name;
            var oldNormalized = group.NormalizedName;
            if (model.Id == 0) db.MaterialCategories.Add(group);
            group.Name = model.Name;
            group.NormalizedName = normalized;
            group.Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
            group.ConcurrencyStamp = Guid.NewGuid().ToString();
            if (model.Id != 0 && oldName != group.Name)
            {
                var items = await db.Materials.Where(item => item.Category != null).ToListAsync(ct);
                foreach (var item in items.Where(item => Normalize(item.Category!) == oldNormalized))
                    item.Category = group.Name;
            }
            await db.SaveChangesAsync(ct);
            db.MaterialAuditLogs.Add(new MaterialAuditLog { EntityType = "MaterialCategory", EntityId = group.Id,
                Action = model.Id == 0 ? "CreateCategory" : "UpdateCategory", PerformedByUserId = userId,
                Detail = JsonSerializer.Serialize(new { Before = oldName, After = group.Name, group.Description }) });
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
            return (false, "Tên nhóm vật tư đã tồn tại hoặc dữ liệu không hợp lệ.");
        }
        catch (Exception ex) when (ex is SqliteException { SqliteErrorCode: 5 or 6 } ||
            ex is DbUpdateException { InnerException: SqliteException { SqliteErrorCode: 5 or 6 } })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (false, "Dữ liệu đang được cập nhật. Vui lòng thử lại.");
        }
    }

    public async Task<(bool Succeeded, string? Error)> ToggleAsync(int id, string stamp, string userId, CancellationToken ct = default)
    {
        MaterialAccess.Require((await MaterialAccess.LoadAsync(db, userId, ct)).CanManageCatalog);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var group = await db.MaterialCategories.SingleOrDefaultAsync(item => item.Id == id, ct);
        if (group is null) return (false, "Không tìm thấy nhóm vật tư.");
        if (group.ConcurrencyStamp != stamp) return (false, "Dữ liệu đã thay đổi. Vui lòng tải lại.");
        group.IsActive = !group.IsActive;
        group.ConcurrencyStamp = Guid.NewGuid().ToString();
        db.MaterialAuditLogs.Add(new MaterialAuditLog { EntityType = "MaterialCategory", EntityId = group.Id,
            Action = "ToggleCategoryActive", PerformedByUserId = userId,
            Detail = JsonSerializer.Serialize(new { group.Name, group.IsActive }) });
        try
        {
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
        catch (Exception ex) when (ex is SqliteException { SqliteErrorCode: 5 or 6 } ||
            ex is DbUpdateException { InnerException: SqliteException { SqliteErrorCode: 5 or 6 } })
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            return (false, "Dữ liệu đang được cập nhật. Vui lòng thử lại.");
        }
    }
}
