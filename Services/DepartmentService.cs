using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class DepartmentService(ApplicationDbContext db) : IDepartmentService
{
    public async Task<HrResult<IReadOnlyList<Department>>> GetAllAsync(string actorUserId,
        bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        if ((await HrActor.LoadAsync(db, actorUserId, cancellationToken))?.ManagesHr != true)
            return HrResult<IReadOnlyList<Department>>.Denied();
        return HrResult<IReadOnlyList<Department>>.Ok(await db.Departments.AsNoTracking()
            .Where(d => includeInactive || d.IsActive).OrderBy(d => d.Name).ToListAsync(cancellationToken));
    }

    public async Task<HrResult<DepartmentFormViewModel>> GetByIdAsync(
        int id, string actorUserId, CancellationToken cancellationToken = default)
    {
        if ((await HrActor.LoadAsync(db, actorUserId, cancellationToken))?.ManagesHr != true)
            return HrResult<DepartmentFormViewModel>.Denied();
        var model = await db.Departments.AsNoTracking().Where(d => d.Id == id)
            .Select(d => new DepartmentFormViewModel
            { Id = d.Id, Name = d.Name, Description = d.Description, IsActive = d.IsActive })
            .SingleOrDefaultAsync(cancellationToken);
        return model is null ? HrResult<DepartmentFormViewModel>.Fail("Không tìm thấy phòng ban.")
            : HrResult<DepartmentFormViewModel>.Ok(model);
    }

    public async Task<HrResult<int>> SaveAsync(DepartmentFormViewModel model, string actorUserId,
        CancellationToken cancellationToken = default)
    {
        if ((await HrActor.LoadAsync(db, actorUserId, cancellationToken))?.ManagesHr != true)
            return HrResult<int>.Denied();
        if (string.IsNullOrWhiteSpace(model.Name)) return HrResult<int>.Fail("Vui lòng nhập tên phòng ban.");
        model.Name = model.Name.Trim();
        if (HrSupport.Validate(model) is { } validation) return HrResult<int>.Fail(validation);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var normalized = HrText.NormalizeName(model.Name);
        if (await db.Departments.AnyAsync(d => d.NormalizedName == normalized && d.Id != model.Id, cancellationToken))
            return HrResult<int>.Fail("Tên phòng ban đã tồn tại.");
        var department = model.Id.HasValue
            ? await db.Departments.SingleOrDefaultAsync(d => d.Id == model.Id, cancellationToken)
            : new Department { Name = model.Name };
        if (department is null) return HrResult<int>.Fail("Không tìm thấy phòng ban.");
        var before = model.Id.HasValue ? new { department.Name, department.Description, department.IsActive } : null;
        if (!model.Id.HasValue) db.Departments.Add(department);
        department.Name = model.Name;
        department.Description = model.Description?.Trim();
        department.IsActive = model.IsActive;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            var action = before is null ? "Created" : before.IsActive != department.IsActive
                ? department.IsActive ? "Reactivated" : "Terminated" : "Updated";
            HrSupport.Audit(db, "Department", department.Id, action, actorUserId, before,
                new { department.Name, department.Description, department.IsActive });
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return HrResult<int>.Ok(department.Id);
        }
        catch (DbUpdateException exception) when (HrSupport.IsConstraint(exception))
        {
            await transaction.RollbackAsync(cancellationToken);
            return HrResult<int>.Fail("Không thể lưu phòng ban: tên đã tồn tại hoặc dữ liệu không hợp lệ.");
        }
    }

    public async Task<HrResult<int>> ToggleStatusAsync(int id, string actorUserId,
        CancellationToken cancellationToken = default)
    {
        var result = await GetByIdAsync(id, actorUserId, cancellationToken);
        if (!result.Succeeded)
            return result.Forbidden ? HrResult<int>.Denied() : HrResult<int>.Fail(result.Error!);
        result.Value!.IsActive = !result.Value.IsActive;
        return await SaveAsync(result.Value, actorUserId, cancellationToken);
    }
}
