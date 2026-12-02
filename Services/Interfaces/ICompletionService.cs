namespace ConstructionProjectManagement.Services.Interfaces;

public interface ICompletionService
{
    Task<IReadOnlyCollection<Models.Task>?> GetOpenTasksAsync(string userId, IReadOnlyCollection<string> roles, CancellationToken cancellationToken = default);
    Task<(bool Succeeded, string? Error)> ArchiveProjectAsync(int projectId, string userId, string? reason, CancellationToken cancellationToken = default);
}
