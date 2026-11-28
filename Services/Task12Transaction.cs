using System.Data;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Helpers;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ConstructionProjectManagement.Services;

internal static class Task12Transaction
{
    public static async Task<(bool Succeeded, string? Error)> RunAsync(
        ApplicationDbContext db, ILogger logger, Func<Task<(bool Succeeded, string? Error)>> work,
        CancellationToken ct)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var result = await work();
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
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Xung đột cập nhật TASK-12.");
            db.ChangeTracker.Clear();
            return (false, Task12Rules.Conflict);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            logger.LogWarning(ex, "Dữ liệu TASK-12 vi phạm khóa hoặc ràng buộc.");
            db.ChangeTracker.Clear();
            return (false, "Dữ liệu trùng hoặc vi phạm ràng buộc. Vui lòng kiểm tra và tải lại.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 5 or 6 })
        {
            logger.LogWarning(ex, "Giao dịch TASK-12 đang bị khóa bởi phiên khác.");
            db.ChangeTracker.Clear();
            return (false, Task12Rules.Conflict);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 5 or 6)
        {
            logger.LogWarning(ex, "Không thể bắt đầu/lưu giao dịch TASK-12 do tranh chấp.");
            db.ChangeTracker.Clear();
            return (false, Task12Rules.Conflict);
        }
    }
}
