using System.Text.Json;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskEntity = ConstructionProjectManagement.Models.Task;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task12DashboardTests
{
    [Fact]
    public async Task EightRoles_ProtectMoneyAndScopeWorkforceAndAssignedTasks()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        var first = new Project { ProjectCode = "DASH-A", Name = "A", ClientName = "Client A", Status = ProjectStatus.InProgress };
        var second = new Project { ProjectCode = "DASH-B", Name = "B", CurrencyCode = "USD", Status = ProjectStatus.InProgress };
        db.AddRange(first, second);
        var actors = new Dictionary<string, ApplicationUser>();
        foreach (var roleName in RoleNames.All)
        {
            var role = new IdentityRole(roleName) { NormalizedName = roleName.ToUpperInvariant() };
            var actor = new ApplicationUser { UserName = roleName, FullName = roleName, IsActive = true, OrganizationName = "Client A" };
            actors.Add(roleName, actor);
            db.AddRange(role, actor);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = actor.Id, RoleId = role.Id });
            first.Members.Add(new ProjectMember { UserId = actor.Id, IsActive = true });
        }
        db.Users.Add(new ApplicationUser { UserName = "outsider", IsActive = true });
        await db.SaveChangesAsync();
        db.ProjectExpenses.AddRange(
            new ProjectExpense { ProjectId = first.Id, RecordedById = actors[RoleNames.ProjectManager].Id,
                Category = "Legacy", Description = "A", Amount = 123m },
            new ProjectExpense { ProjectId = second.Id, RecordedById = actors[RoleNames.ProjectManager].Id,
                Category = "Legacy", Description = "B", CurrencyCode = "USD", Amount = 17m });
        db.Tasks.AddRange(
            new TaskEntity { ProjectId = first.Id, Title = "Assigned", Assignments = [new TaskAssignment { UserId = actors[RoleNames.Worker].Id }] },
            new TaskEntity { ProjectId = first.Id, Title = "Unassigned" });
        await db.SaveChangesAsync();
        var service = new DashboardService(db);
        foreach (var (role, actor) in actors)
        {
            var access = await Task12Access.LoadAsync(db, actor.Id);
            Assert.NotNull(access);
            var result = await service.GetSummaryAsync(access.Scope);
            if (role is RoleNames.Admin or RoleNames.ProjectDirector or RoleNames.ProjectManager)
            {
                Assert.NotNull(result.RecordedExpenseByCurrency);
                Assert.Contains(result.RecordedExpenseByCurrency, item => item.CurrencyCode == "VND" && item.RecordedExpense == 123m);
            }
            else
            {
                Assert.Null(result.RecordedExpenseByCurrency);
                Assert.DoesNotContain("RecordedExpenseByCurrency", JsonSerializer.Serialize(result));
            }
            Assert.Equal(role == RoleNames.Admin ? 9 : 8, result.ActiveUserCount);
            if (role == RoleNames.Worker) Assert.Equal(1, result.OpenTaskCount);
            if (role == RoleNames.Admin)
                Assert.Contains(result.RecordedExpenseByCurrency!, item => item.CurrencyCode == "USD" && item.RecordedExpense == 17m);
        }
        var clientRole = await db.Roles.SingleAsync(x => x.Name == RoleNames.ClientRepresentative);
        var manager = actors[RoleNames.ProjectManager];
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager.Id, RoleId = clientRole.Id });
        await db.SaveChangesAsync();
        var hybrid = await Task12Access.LoadAsync(db, manager.Id);
        Assert.NotNull(hybrid);
        var restricted = await service.GetSummaryAsync(hybrid.Scope);
        Assert.Null(restricted.RecordedExpenseByCurrency);
        Assert.Equal(1, restricted.ProjectCount);
    }
}
