using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

public sealed class ConstructionLogService(
    ApplicationDbContext dbContext,
    IWebHostEnvironment environment) : IConstructionLogService
{
    private static readonly HashSet<string> AllowedExtensions = [".jpg", ".jpeg", ".png"];

    public async Task<(bool Succeeded, string? Error)> SaveAsync(
        ConstructionLogEditViewModel model, string userId,
        CancellationToken cancellationToken = default)
    {
        var projectExists = await dbContext.Projects.AnyAsync(
            project => project.Id == model.ProjectId && !project.IsArchived, cancellationToken);
        if (!projectExists)
        {
            return (false, "Dự án không hợp lệ.");
        }

        var existingLog = model.Id == 0 ? null : await dbContext.ConstructionLogs.SingleOrDefaultAsync(
            item => item.Id == model.Id, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy nhật ký.");
        var equipmentId = model.EquipmentId;
        var actor = equipmentId.HasValue || existingLog?.EquipmentId is not null
            ? await EquipmentActorContext.LoadAsync(dbContext, userId, cancellationToken)
            : null;
        if (existingLog?.EquipmentId is not null && (actor is null || !actor.CanViewProject(existingLog.ProjectId)))
        {
            if (model.ProjectId != existingLog.ProjectId || equipmentId.HasValue)
                return (false, "Bạn không có quyền thay đổi dự án hoặc thiết bị liên kết của nhật ký này.");
            equipmentId = existingLog.EquipmentId;
        }
        else if (equipmentId.HasValue)
        {
            if (actor is null || !actor.CanViewProject(model.ProjectId) ||
                !await dbContext.EquipmentAssignments.AnyAsync(assignment =>
                    assignment.EquipmentId == equipmentId && assignment.ProjectId == model.ProjectId,
                    cancellationToken))
                return (false, "Thiết bị không thuộc phạm vi dự án hoặc chưa từng được bàn giao cho dự án này.");
        }

        if (model.Attachment is { Length: > 0 } file)
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(extension) || file.Length > 10 * 1024 * 1024)
            {
                return (false, "Ảnh đính kèm chỉ hỗ trợ JPG/PNG và tối đa 10 MB.");
            }
        }

        ConstructionLog log;
        if (model.Id == 0)
        {
            log = new ConstructionLog { ProjectId = model.ProjectId, CreatedById = userId };
            dbContext.ConstructionLogs.Add(log);
        }
        else
        {
            log = existingLog!;
        }

        log.ProjectId = model.ProjectId;
        log.LogDate = model.LogDate.Date;
        log.Weather = model.Weather.Trim();
        log.Workforce = model.Workforce?.Trim();
        log.WorkPerformed = model.WorkPerformed.Trim();
        log.MaterialsUsed = model.MaterialsUsed?.Trim();
        log.EquipmentUsed = model.EquipmentUsed?.Trim();
        log.EquipmentId = equipmentId;
        log.Issues = model.Issues?.Trim();

        if (model.Attachment is { Length: > 0 } attachment)
        {
            var directory = Path.Combine(environment.ContentRootPath, "App_Data", "ConstructionLogs");
            Directory.CreateDirectory(directory);
            var storageName = $"{Guid.NewGuid():N}{Path.GetExtension(attachment.FileName).ToLowerInvariant()}";
            await using var stream = File.Create(Path.Combine(directory, storageName));
            await attachment.CopyToAsync(stream, cancellationToken);
            log.AttachmentFileName = Path.GetFileName(attachment.FileName);
            log.AttachmentStorageName = storageName;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return (true, null);
    }
}
