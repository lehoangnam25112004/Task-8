using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Task = System.Threading.Tasks.Task;
using WorkTask = ConstructionProjectManagement.Models.Task;
using WorkStatus = ConstructionProjectManagement.Models.TaskStatus;

namespace ConstructionProjectManagement.Tests;

public sealed class Task07HrAndTeamsTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private ApplicationDbContext db = null!;
    private EmployeeService employees = null!;
    private DepartmentService departments = null!;
    private TeamService teams = null!;
    private readonly Dictionary<string, ApplicationUser> users = [];
    private readonly Dictionary<string, Employee> people = [];
    private int projectA;
    private int projectB;
    private string Admin => users["Admin"].Id;

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        await db.Database.MigrateAsync();
        employees = new(db);
        departments = new(db);
        teams = new(db);
        foreach (var roleName in RoleNames.All)
        {
            var role = new IdentityRole(roleName) { NormalizedName = roleName.ToUpperInvariant() };
            var user = new ApplicationUser
            {
                UserName = roleName, FullName = "Nhân viên " + roleName,
                Email = roleName.Replace(" ", "") + "@test.invalid", IsActive = true
            };
            users.Add(roleName, user);
            db.Roles.Add(role);
            db.Users.Add(user);
            db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
            var employee = new Employee
            {
                EmployeeCode = "EMP-" + people.Count, UserId = user.Id,
                Phone = "0900000000", Position = "Kỹ thuật", DepartmentId = 1
            };
            people.Add(roleName, employee);
            db.Employees.Add(employee);
        }
        await db.SaveChangesAsync();
        var projects = new ProjectService(db);
        var first = await projects.CreateAsync(NewProject("HR-A"), users["Project Manager"].Id, null);
        var second = await projects.CreateAsync(NewProject("HR-B"), null, null);
        Assert.True(first.Succeeded, first.Error);
        Assert.True(second.Succeeded, second.Error);
        projectA = first.Project!.Id;
        projectB = second.Project!.Id;
        foreach (var role in new[] { "Site Manager", "Supervising Engineer", "Worker" })
            db.ProjectMembers.Add(new ProjectMember
            {
                ProjectId = projectA, UserId = users[role].Id, EmployeeId = people[role].Id, IsActive = true
            });
        db.ProjectMembers.Add(new ProjectMember
        {
            ProjectId = projectB, UserId = users["Project Manager"].Id,
            EmployeeId = people["Project Manager"].Id, IsActive = true
        });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await db.DisposeAsync();
        await connection.DisposeAsync();
    }

    [Theory]
    [InlineData("Admin", true, true, true)]
    [InlineData("Project Director", true, true, true)]
    [InlineData("Project Manager", true, false, true)]
    [InlineData("Site Manager", false, false, true)]
    [InlineData("Supervising Engineer", false, false, true)]
    [InlineData("Worker", false, false, true)]
    [InlineData("Materials Staff", false, false, false)]
    [InlineData("Client Representative", false, false, false)]
    public async Task RoleMatrix_EmployeesDepartmentsAndTeams_ServiceEnforcesAllEightRoles(
        string role, bool readsEmployees, bool managesHr, bool readsTeams)
    {
        var actor = users[role].Id;
        Assert.Equal(readsEmployees, (await employees.SearchAsync(actor)).Succeeded);
        Assert.Equal(managesHr, (await departments.GetAllAsync(actor)).Succeeded);
        Assert.Equal(managesHr, (await employees.GetEditAsync(people["Worker"].Id, actor)).Succeeded);
        Assert.Equal(managesHr, (await employees.GetOptionsAsync(null, actor)).Succeeded);
        var write = await departments.SaveAsync(new() { Name = "HR " + role }, actor);
        Assert.Equal(managesHr, write.Succeeded);
        if (!managesHr)
        {
            var denied = await employees.SaveAsync(new Employee
                { EmployeeCode = "FORBIDDEN", UserId = users["Worker"].Id }, actor);
            Assert.True(denied.Forbidden);
            Assert.True(write.Forbidden);
        }
        var list = await teams.GetTeamsForUserAsync(actor);
        Assert.Equal(readsTeams, list.Succeeded);
        var teamId = await NewTeamAsync("Role team", projectA);
        var add = await teams.AddMemberAsync(new()
            { TeamId = teamId, EmployeeId = people["Worker"].Id }, actor);
        var managesTeam = managesHr || role == "Project Manager";
        Assert.Equal(managesTeam, add.Succeeded);
        if (!managesTeam) Assert.True(add.Forbidden);
        var membershipId = managesTeam ? add.Value : (await teams.AddMemberAsync(new()
            { TeamId = teamId, EmployeeId = people["Worker"].Id }, Admin)).Value;
        var remove = await teams.RemoveMemberAsync(membershipId, actor);
        Assert.Equal(managesTeam, remove.Succeeded);
    }

    [Fact]
    public async Task Department_DuplicateName_UsesVietnameseCaseAndUnicodeNormalization()
    {
        var first = await departments.SaveAsync(new() { Name = "  Phòng Kỹ Thuật  " }, Admin);
        Assert.True(first.Succeeded, first.Error);
        var second = await departments.SaveAsync(new()
            { Name = "PHÒNG KỸ THUẬT".Normalize(System.Text.NormalizationForm.FormD) }, Admin);
        Assert.False(second.Succeeded);
        Assert.Contains("đã tồn tại", second.Error);
        db.Departments.Add(new() { Name = "phòng kỹ thuật" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Department_DeactivationPreservesEmployeesAndExistingSelection()
    {
        var employee = people["Worker"];
        var departmentId = employee.DepartmentId!.Value;
        Assert.True((await departments.ToggleStatusAsync(departmentId, Admin)).Succeeded);
        var options = await employees.GetOptionsAsync(employee.Id, Admin);
        Assert.Contains(options.Value!.Departments, option => option.Id == departmentId);
        var detached = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == employee.Id);
        detached.Phone = "0911111111";
        Assert.True((await employees.SaveAsync(detached, Admin)).Succeeded);
        var other = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == people["Materials Staff"].Id);
        other.DepartmentId = (await departments.SaveAsync(new() { Name = "Inactive" }, Admin)).Value;
        Assert.True((await departments.ToggleStatusAsync(other.DepartmentId.Value, Admin)).Succeeded);
        var optionsForNew = await employees.GetOptionsAsync(null, Admin);
        Assert.DoesNotContain(optionsForNew.Value!.Departments, option => option.Id == other.DepartmentId);
        other.Id = 0;
        other.UserId = (await NewUserAsync("unlinked")).Id;
        other.EmployeeCode = "NEW-INACTIVE-DEPT";
        Assert.False((await employees.SaveAsync(other, Admin)).Succeeded);
        Assert.True((await db.Employees.AsNoTracking().SingleAsync(e => e.Id == employee.Id)).IsActive);
    }

    [Fact]
    public async Task Employee_CodeAndUserAreUnique_AndLengthsAreValidated()
    {
        var user = await NewUserAsync("new");
        var employee = new Employee { EmployeeCode = "  new-code  ", UserId = user.Id };
        Assert.True((await employees.SaveAsync(employee, Admin)).Succeeded);
        Assert.Equal("NEW-CODE", employee.EmployeeCode);
        Assert.False((await employees.SaveAsync(new Employee
            { EmployeeCode = "new-code", UserId = (await NewUserAsync("other")).Id }, Admin)).Succeeded);
        Assert.False((await employees.SaveAsync(new Employee
            { EmployeeCode = "DIFFERENT", UserId = user.Id }, Admin)).Succeeded);
        employee.Phone = new string('1', 21);
        Assert.False((await employees.SaveAsync(employee, Admin)).Succeeded);
        employee.Phone = null;
        employee.EmployeeCode = new string('X', 51);
        Assert.False((await employees.SaveAsync(employee, Admin)).Succeeded);
    }

    [Fact]
    public async Task Employee_EditWithInactiveUser_PreservesSelectionAndLink()
    {
        var user = users["Worker"];
        user.IsActive = false;
        await db.SaveChangesAsync();
        var options = (await employees.GetOptionsAsync(people["Worker"].Id, Admin)).Value!;
        Assert.Contains(options.Users, option => option.Id == user.Id && option.Label.Contains("[Tài khoản đã khóa]"));
        Assert.DoesNotContain((await employees.GetOptionsAsync(null, Admin)).Value!.Users, option => option.Id == user.Id);
        var employee = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == people["Worker"].Id);
        employee.Phone = "0999999999";
        Assert.True((await employees.SaveAsync(employee, Admin)).Succeeded);
        Assert.Equal(user.Id, (await db.Employees.AsNoTracking().SingleAsync(e => e.Id == employee.Id)).UserId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Employee_Terminate_TrackedOrDetached_ClosesMembershipsAndPreservesHistory(bool tracked)
    {
        var employee = people["Project Manager"];
        var teamId = await NewTeamAsync("Termination", projectA);
        var membership = await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = employee.Id }, Admin);
        Assert.True(membership.Succeeded, membership.Error);
        Assert.True((await teams.SaveTeamAsync(new()
        {
            Id = teamId, Name = "Termination", ProjectId = projectA, LeaderId = employee.Id
        }, Admin)).Succeeded);
        var task = new WorkTask
        {
            ProjectId = projectA, Title = "Handover", Status = WorkStatus.InProgress,
            PercentComplete = 20, Assignments = [new TaskAssignment { UserId = employee.UserId }]
        };
        var successor = new WorkTask { ProjectId = projectA, Title = "Successor" };
        var equipment = new Equipment { EquipmentCode = "HR-EQ", Name = "Thiết bị" };
        db.Tasks.AddRange(task, successor);
        db.Equipment.Add(equipment);
        await db.SaveChangesAsync();
        db.TaskDependencies.Add(new() { TaskId = successor.Id, PredecessorTaskId = task.Id });
        db.EquipmentAssignments.Add(new()
        {
            EquipmentId = equipment.Id, ProjectId = projectA,
            AssignedToId = employee.UserId, HandedOverById = Admin
        });
        db.Incidents.Add(new()
        {
            ProjectId = projectA, Title = "Open", Description = "Handover",
            AssignedToId = employee.UserId, ReportedById = Admin
        });
        await db.SaveChangesAsync();
        if (!tracked) employee = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == employee.Id);
        employee.IsActive = false;
        var result = await employees.SaveAsync(employee, Admin);
        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(1, result.Value!.OpenTasks);
        Assert.Equal(1, result.Value.Equipment);
        Assert.Equal(1, result.Value.Incidents);
        Assert.Equal(1, result.Value.VacantTeams);
        db.ChangeTracker.Clear();
        Assert.Null((await db.Projects.SingleAsync(p => p.Id == projectA)).ProjectManagerId);
        Assert.False(await db.ProjectMembers.AnyAsync(m => m.EmployeeId == employee.Id && m.IsActive));
        Assert.False(await db.ProjectMemberRoleAssignments.AnyAsync(a =>
            a.ProjectMember.EmployeeId == employee.Id && a.EndedAt == null));
        Assert.False((await db.TeamMembers.SingleAsync(m => m.Id == membership.Value)).IsActive);
        Assert.NotNull((await db.TeamMembers.SingleAsync(m => m.Id == membership.Value)).LeftAt);
        Assert.Null((await db.ConstructionTeams.SingleAsync(t => t.Id == teamId)).LeaderId);
        Assert.True((await db.Users.SingleAsync(u => u.Id == employee.UserId)).IsActive);
        Assert.Equal(20m, (await db.Tasks.SingleAsync(t => t.Id == task.Id)).PercentComplete);
        Assert.Single(await db.TaskAssignments.ToListAsync());
        Assert.Single(await db.TaskDependencies.ToListAsync());
        Assert.Single(await db.EquipmentAssignments.ToListAsync());
        Assert.Single(await db.Incidents.ToListAsync());
        Assert.Contains(await db.HrAuditLogs.ToListAsync(), a =>
            a.EntityType == "Employee" && a.Action == "Terminated" && a.PerformedByUserId == Admin);
        Assert.Contains(await db.ProjectManagerHistories.ToListAsync(), h =>
            h.PreviousProjectManagerId == employee.UserId || h.NewProjectManagerId == employee.UserId);
    }

    [Fact]
    public async Task ProjectManager_SearchIsPagedActiveOnlyAndDoesNotReturnPrivateFields()
    {
        people["Worker"].IsActive = false;
        await db.SaveChangesAsync();
        var result = await employees.SearchAsync(users["Project Manager"].Id, pageSize: 2);
        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(2, result.Value!.Employees.Count);
        Assert.False(result.Value.CanManage);
        Assert.All(result.Value.Employees, e =>
        {
            Assert.Null(e.Phone);
            Assert.Null(e.UserName);
            Assert.True(e.IsActive);
        });
        var inactive = await employees.SearchAsync(users["Project Manager"].Id, isActive: false);
        Assert.Empty(inactive.Value!.Employees);
        var filtered = await employees.SearchAsync(Admin, keyword: "EMP-0", departmentId: 1, isActive: true);
        Assert.Single(filtered.Value!.Employees);
        Assert.False((await employees.SearchAsync(Admin, page: 0)).Succeeded);
    }

    [Fact]
    public async Task Team_ScopeIsolation_UsesPrimaryManagerNotIncidentalProjectMembership()
    {
        var own = await NewTeamAsync("Own", projectA);
        var outside = await NewTeamAsync("Outside", projectB);
        var mobile = await NewTeamAsync("Mobile", null);
        var pm = users["Project Manager"].Id;
        var pmTeams = (await teams.GetTeamsForUserAsync(pm)).Value!.Teams;
        Assert.Contains(pmTeams, t => t.Id == own && t.CanManage);
        Assert.Contains(pmTeams, t => t.Id == mobile && !t.CanManage);
        Assert.DoesNotContain(pmTeams, t => t.Id == outside);
        foreach (var role in new[] { "Site Manager", "Supervising Engineer" })
        {
            var visible = (await teams.GetTeamsForUserAsync(users[role].Id)).Value!.Teams;
            Assert.Single(visible);
            Assert.Equal(own, visible[0].Id);
            Assert.False(visible[0].CanManage);
        }
        Assert.True((await teams.AddMemberAsync(new()
            { TeamId = outside, EmployeeId = people["Project Manager"].Id }, pm)).Forbidden);
        Assert.True((await teams.SaveTeamAsync(new() { Name = "Forbidden mobile" }, pm)).Forbidden);
        Assert.True((await teams.GetFormAsync(outside, pm)).Forbidden);
    }

    [Fact]
    public async Task TeamProjectGroups_CountDistinctVisibleMembersAndPreserveMobileScope()
    {
        var first = await NewTeamAsync("Group first", projectA);
        var second = await NewTeamAsync("Group second", projectA);
        var outside = await NewTeamAsync("Group outside", projectB);
        var mobile = await NewTeamAsync("Group mobile", null);
        Assert.True((await teams.AddMemberAsync(new() { TeamId = first, EmployeeId = people["Worker"].Id }, Admin)).Succeeded);
        Assert.True((await teams.AddMemberAsync(new() { TeamId = second, EmployeeId = people["Worker"].Id }, Admin)).Succeeded);
        var groups = await teams.GetProjectsForUserAsync(Admin, "Group first");
        var project = Assert.Single(groups.Value!.Projects);
        Assert.Equal(projectA, project.ProjectId);
        Assert.Equal(2, project.ActiveTeams);
        Assert.Equal(1, project.ActiveMembers);
        Assert.Equal("HR-A", project.ProjectCode);
        Assert.Single((await teams.GetProjectsForUserAsync(Admin, "HR-A")).Value!.Projects);
        var pmGroups = (await teams.GetProjectsForUserAsync(users["Project Manager"].Id, "Group")).Value!.Projects;
        Assert.Equal(2, pmGroups.Count);
        Assert.DoesNotContain(pmGroups, group => group.ProjectId == projectB);
        var mobileDetail = await teams.GetProjectTeamsForUserAsync(users["Project Manager"].Id, null, "Group mobile");
        Assert.Equal(mobile, Assert.Single(mobileDetail.Value!.TeamPage.Teams).Id);
        Assert.False(mobileDetail.Value.CanCreate);
        Assert.False((await teams.GetProjectTeamsForUserAsync(users["Worker"].Id, projectB)).Succeeded);
        Assert.False((await teams.GetProjectTeamsForUserAsync(users["Worker"].Id, null)).Succeeded);
        Assert.Equal(2, (await teams.GetProjectTeamsForUserAsync(users["Worker"].Id, projectA)).Value!.TeamPage.Total);
        Assert.Contains((await teams.GetProjectTeamsForUserAsync(Admin, projectB)).Value!.TeamPage.Teams, team => team.Id == outside);
    }

    [Fact]
    public async Task TeamProjectDetails_RemainAccessibleToManagerAfterLastTeamMoves()
    {
        var teamId = await NewTeamAsync("Move last", projectA);
        Assert.True((await teams.SaveTeamAsync(new() { Id = teamId, Name = "Move last", ProjectId = projectB }, Admin)).Succeeded);
        var oldProject = await teams.GetProjectTeamsForUserAsync(users["Project Manager"].Id, projectA);
        Assert.True(oldProject.Succeeded);
        Assert.True(oldProject.Value!.CanCreate);
        Assert.Empty(oldProject.Value.TeamPage.Teams);
        Assert.False((await teams.GetProjectTeamsForUserAsync(users["Worker"].Id, projectA)).Succeeded);
    }

    [Fact]
    public async Task TeamProjectGroups_PaginateProjectsRatherThanTeams()
    {
        var projects = Enumerable.Range(1, 21).Select(i => NewProject($"PAGE-{i:D2}")).ToArray();
        db.Projects.AddRange(projects);
        await db.SaveChangesAsync();
        foreach (var project in projects)
            await NewTeamAsync("Page team", project.Id);
        await NewTeamAsync("Second team", projects[0].Id);
        var first = (await teams.GetProjectsForUserAsync(Admin, "PAGE-", page: 1)).Value!;
        var second = (await teams.GetProjectsForUserAsync(Admin, "PAGE-", page: 2)).Value!;
        Assert.Equal(21, first.Total);
        Assert.Equal(20, first.Projects.Count);
        Assert.Single(second.Projects);
        Assert.Equal(2, first.Projects[0].ActiveTeams);
        Assert.DoesNotContain(second.Projects[0].ProjectId, first.Projects.Select(project => project.ProjectId));
    }

    [Fact]
    public async Task Team_SearchByMemberCodeNameOrDepartment_RespectsProjectAndStatusFilters()
    {
        var own = await NewTeamAsync("Search own", projectA);
        await NewTeamAsync("Search outside", projectB);
        var added = await teams.AddMemberAsync(new()
            { TeamId = own, EmployeeId = people["Worker"].Id }, Admin);
        Assert.True(added.Succeeded, added.Error);
        var department = await db.Departments.SingleAsync(d => d.Id == people["Worker"].DepartmentId);
        foreach (var keyword in new[] { people["Worker"].EmployeeCode.ToLowerInvariant(),
                     users["Worker"].FullName!, department.Name })
        {
            var result = await teams.GetTeamsForUserAsync(Admin, keyword, projectA, true);
            Assert.True(result.Succeeded, result.Error);
            Assert.Equal(own, Assert.Single(result.Value!.Teams).Id);
        }
        Assert.Empty((await teams.GetTeamsForUserAsync(Admin, "Search", projectA, false)).Value!.Teams);
        Assert.Empty((await teams.GetTeamsForUserAsync(Admin,
            people["Worker"].EmployeeCode, projectB)).Value!.Teams);
        Assert.False((await teams.GetTeamsForUserAsync(Admin, page: 0)).Succeeded);
    }

    [Fact]
    public async Task Team_RemoveAndReAdd_PreservesMembershipHistoryAndWorkerScope()
    {
        var teamId = await NewTeamAsync("History", projectA);
        var employeeId = people["Worker"].Id;
        var actor = users["Worker"].Id;
        Assert.Empty((await teams.GetTeamsForUserAsync(actor)).Value!.Teams);
        var first = await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = employeeId }, Admin);
        Assert.True(first.Succeeded, first.Error);
        Assert.Single((await teams.GetTeamsForUserAsync(actor)).Value!.Teams);
        Assert.False((await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = employeeId }, Admin)).Succeeded);
        Assert.True((await teams.RemoveMemberAsync(first.Value, Admin)).Succeeded);
        var old = await db.TeamMembers.AsNoTracking().SingleAsync(m => m.Id == first.Value);
        Assert.Empty((await teams.GetTeamsForUserAsync(actor)).Value!.Teams);
        var second = await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = employeeId }, Admin);
        Assert.True(second.Succeeded, second.Error);
        Assert.NotEqual(first.Value, second.Value);
        Assert.Equal(2, await db.TeamMembers.CountAsync(m => m.TeamId == teamId));
        Assert.Equal(old.LeftAt, (await db.TeamMembers.AsNoTracking().SingleAsync(m => m.Id == first.Value)).LeftAt);
        db.TeamMembers.Add(new() { TeamId = teamId, EmployeeId = employeeId });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Team_RejectsInactiveEmployeeOrUser(bool employeeActive, bool userActive)
    {
        var teamId = await NewTeamAsync("Inactive", projectA);
        people["Worker"].IsActive = employeeActive;
        users["Worker"].IsActive = userActive;
        await db.SaveChangesAsync();
        var result = await teams.AddMemberAsync(new()
            { TeamId = teamId, EmployeeId = people["Worker"].Id }, Admin);
        Assert.False(result.Succeeded);
        Assert.Contains("nghỉ việc", result.Error);
        Assert.False(await db.TeamMembers.AnyAsync());
    }

    [Fact]
    public async Task Team_RejectsMissingTeamBadInputAndEmployeeOutsideProject()
    {
        var teamId = await NewTeamAsync("Validation", projectA);
        foreach (var input in new[]
        {
            new TeamMemberAddViewModel { TeamId = 99999, EmployeeId = people["Worker"].Id },
            new TeamMemberAddViewModel { TeamId = teamId, EmployeeId = 99999 },
            new TeamMemberAddViewModel { TeamId = teamId, EmployeeId = 0 },
            new TeamMemberAddViewModel { TeamId = teamId, EmployeeId = people["Client Representative"].Id },
            new TeamMemberAddViewModel { TeamId = teamId, EmployeeId = people["Worker"].Id, RoleInTeam = new string('X', 51) }
        })
        {
            var result = await teams.AddMemberAsync(input, Admin);
            Assert.False(result.Succeeded);
            Assert.False(string.IsNullOrWhiteSpace(result.Error));
        }
        Assert.False(await db.TeamMembers.AnyAsync());
    }

    [Theory]
    [InlineData(ProjectStatus.Completed, false)]
    [InlineData(ProjectStatus.Cancelled, false)]
    [InlineData(ProjectStatus.InProgress, true)]
    public async Task Team_ClosedProjectsRejectDirectWritesForAllManagers(ProjectStatus status, bool archived)
    {
        var teamId = await NewTeamAsync("Closed", projectA);
        var member = await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = people["Worker"].Id }, Admin);
        var project = await db.Projects.SingleAsync(p => p.Id == projectA);
        project.Status = status;
        project.IsArchived = archived;
        await db.SaveChangesAsync();
        foreach (var role in new[] { "Admin", "Project Director", "Project Manager" })
        {
            var actor = users[role].Id;
            Assert.True((await teams.SaveTeamAsync(new() { Name = "New closed", ProjectId = projectA }, actor)).Forbidden);
            Assert.True((await teams.SaveTeamAsync(new() { Id = teamId, Name = "Changed", ProjectId = projectA }, actor)).Forbidden);
            Assert.True((await teams.RemoveMemberAsync(member.Value, actor)).Forbidden);
            Assert.True((await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = people["Worker"].Id }, actor)).Forbidden);
        }
        var employee = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == people["Worker"].Id);
        employee.IsActive = false;
        Assert.True((await employees.SaveAsync(employee, Admin)).Succeeded);
        Assert.False((await db.TeamMembers.SingleAsync(m => m.Id == member.Value)).IsActive);
    }

    [Fact]
    public async Task Team_LeaderMustBeActiveMember_ArchiveClosesMembers_ReactivationDoesNotRestoreThem()
    {
        var teamId = await NewTeamAsync("Lifecycle", projectA);
        var form = new TeamEditViewModel
            { Id = teamId, Name = "Lifecycle", ProjectId = projectA, LeaderId = people["Worker"].Id };
        Assert.False((await teams.SaveTeamAsync(form, Admin)).Succeeded);
        var member = await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = people["Worker"].Id }, Admin);
        Assert.True((await teams.SaveTeamAsync(form, Admin)).Succeeded);
        form.IsActive = false;
        Assert.True((await teams.SaveTeamAsync(form, Admin)).Succeeded);
        Assert.Null((await db.ConstructionTeams.SingleAsync(t => t.Id == teamId)).LeaderId);
        Assert.False((await db.TeamMembers.SingleAsync(m => m.Id == member.Value)).IsActive);
        Assert.False((await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = people["Worker"].Id }, Admin)).Succeeded);
        form.IsActive = true;
        form.LeaderId = null;
        Assert.True((await teams.SaveTeamAsync(form, Admin)).Succeeded);
        Assert.False(await db.TeamMembers.AnyAsync(m => m.TeamId == teamId && m.IsActive));
    }

    [Fact]
    public async Task Team_NameUniquenessIncludesMobileTeams_AndMoveRequiresProjectMembership()
    {
        var teamId = await NewTeamAsync("Đội Kỹ Thuật", null);
        Assert.False((await teams.SaveTeamAsync(new() { Name = " ĐỘI KỸ THUẬT " }, Admin)).Succeeded);
        Assert.True((await teams.SaveTeamAsync(new() { Name = "Đội Kỹ Thuật", ProjectId = projectA }, Admin)).Succeeded);
        Assert.True((await teams.AddMemberAsync(new() { TeamId = teamId, EmployeeId = people["Client Representative"].Id }, Admin)).Succeeded);
        Assert.False((await teams.SaveTeamAsync(new()
            { Id = teamId, Name = "Move", ProjectId = projectA }, Admin)).Succeeded);
    }

    [Fact]
    public async Task Services_RecheckActiveActorAndCurrentDatabaseRoles()
    {
        var role = await db.UserRoles.SingleAsync(r => r.UserId == users["Project Director"].Id);
        db.UserRoles.Remove(role);
        await db.SaveChangesAsync();
        Assert.True((await departments.GetAllAsync(users["Project Director"].Id)).Forbidden);
        Assert.True((await teams.GetTeamsForUserAsync(users["Project Director"].Id)).Forbidden);
        users["Admin"].IsActive = false;
        await db.SaveChangesAsync();
        Assert.True((await employees.SearchAsync(Admin)).Forbidden);
        Assert.True((await departments.SaveAsync(new() { Name = "Denied" }, Admin)).Forbidden);
        Assert.True((await teams.SaveTeamAsync(new() { Name = "Denied" }, Admin)).Forbidden);
    }

    [Fact]
    public async Task Team_ConcurrentAdditions_HaveOneWinnerAndOneClearBusinessFailure()
    {
        var teamId = await NewTeamAsync("Concurrent", projectA);
        var path = Path.Combine(Path.GetTempPath(), $"cpms-task07-{Guid.NewGuid():N}.sqlite");
        try
        {
            await using (var destination = new SqliteConnection($"Data Source={path};Pooling=False"))
            {
                await destination.OpenAsync();
                connection.BackupDatabase(destination);
            }
            async Task<HrResult<int>> AddAsync()
            {
                await using var context = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseSqlite($"Data Source={path};Pooling=False;Default Timeout=10").Options);
                return await new TeamService(context).AddMemberAsync(
                    new() { TeamId = teamId, EmployeeId = people["Worker"].Id }, Admin);
            }
            var results = await Task.WhenAll(Task.Run(AddAsync), Task.Run(AddAsync));
            Assert.Single(results, result => result.Succeeded);
            Assert.Single(results, result => !result.Succeeded && !string.IsNullOrWhiteSpace(result.Error));
            await using var verify = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite($"Data Source={path};Pooling=False").Options);
            Assert.Equal(1, await verify.TeamMembers.CountAsync(m => m.TeamId == teamId && m.IsActive));
            Assert.Equal(1, await verify.HrAuditLogs.CountAsync(log =>
                log.EntityType == "TeamMember" && log.Action == "MemberAdded"));
        }
        finally
        {
            foreach (var file in new[] { path, path + "-wal", path + "-shm", path + "-journal" })
                File.Delete(file);
        }
    }

    [Fact]
    public async Task Audit_IsAtomicAndImmutable_AndEmployeeReactivationDoesNotRestoreAssignments()
    {
        var employee = await db.Employees.AsNoTracking().SingleAsync(e => e.Id == people["Worker"].Id);
        employee.IsActive = false;
        Assert.True((await employees.SaveAsync(employee, Admin)).Succeeded);
        employee.IsActive = true;
        Assert.True((await employees.SaveAsync(employee, Admin)).Succeeded);
        Assert.False(await db.ProjectMembers.AnyAsync(m => m.EmployeeId == employee.Id && m.IsActive));
        Assert.Contains(await db.HrAuditLogs.ToListAsync(), log => log.Action == "Reactivated");
        var count = await db.HrAuditLogs.CountAsync();
        Assert.False((await departments.SaveAsync(new() { Name = "" }, Admin)).Succeeded);
        Assert.Equal(count, await db.HrAuditLogs.CountAsync());
        var log = await db.HrAuditLogs.FirstAsync();
        log.Detail = "Tampered";
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    private async Task<int> NewTeamAsync(string name, int? projectId)
    {
        var result = await teams.SaveTeamAsync(new() { Name = name, ProjectId = projectId }, Admin);
        Assert.True(result.Succeeded, result.Error);
        return result.Value;
    }

    private async Task<ApplicationUser> NewUserAsync(string name)
    {
        var user = new ApplicationUser { UserName = name, FullName = name, IsActive = true };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static Project NewProject(string code) => new()
    {
        ProjectCode = code, Name = code, StartDate = DateTime.Today,
        ExpectedEndDate = DateTime.Today.AddDays(30), Status = ProjectStatus.InProgress
    };
}

public sealed class Task07MigrationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Upgrade_PreservesLegacyDataAndTriggers_OrRejectsDuplicatesAtomically(bool duplicates)
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261124063831_AddTask06TrackingExtensions");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Departments (Name) VALUES ('Phòng Kỹ Thuật');
            INSERT INTO AspNetUsers (Id, IsActive, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
            VALUES ('legacy', 1, 0, 0, 0, 0, 0);
            INSERT INTO Employees (EmployeeCode, UserId, IsActive) VALUES (' legacy ', 'legacy', 0);
            INSERT INTO ConstructionTeams (Name) VALUES ('Legacy team');
            INSERT INTO TeamMembers (TeamId, EmployeeId) VALUES (1, 1);
            """);
        if (duplicates)
        {
            await db.Database.ExecuteSqlRawAsync("INSERT INTO Departments (Name) VALUES ('PHÒNG KỸ THUẬT')");
            var exception = await Assert.ThrowsAsync<SqliteException>(() => migrator.MigrateAsync());
            Assert.Contains("TASK07_DuplicateNormalizedNames", exception.Message);
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM Departments";
            Assert.Equal(2L, await command.ExecuteScalarAsync());
            Assert.Contains(await db.Database.GetPendingMigrationsAsync(), m => m.EndsWith("_Task07HrAndTeamsCompletion"));
            return;
        }
        await migrator.MigrateAsync();
        var employee = await db.Employees.SingleAsync();
        Assert.Equal("LEGACY", employee.EmployeeCode);
        var member = await db.TeamMembers.SingleAsync();
        Assert.False(member.IsActive);
        Assert.Equal(member.JoinedAt, member.LeftAt);
        Assert.True(member.JoinedAt > DateTime.UtcNow.AddMinutes(-5));
        Assert.True((await db.Departments.SingleAsync()).IsActive);
        Assert.Equal(HrText.NormalizeName("Phòng Kỹ Thuật"), (await db.Departments.SingleAsync()).NormalizedName);
        Assert.True((await db.ConstructionTeams.SingleAsync()).IsActive);
        using var check = connection.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='trigger' AND name LIKE 'TR_Projects_PMHistory_%'";
        Assert.Equal(2L, await check.ExecuteScalarAsync());
        check.CommandText = "SELECT dflt_value FROM pragma_table_info('TeamMembers') WHERE name = 'JoinedAt'";
        Assert.Equal("CURRENT_TIMESTAMP", await check.ExecuteScalarAsync());
        check.CommandText = "SELECT dflt_value FROM pragma_table_info('ConstructionTeams') WHERE name = 'CreatedAt'";
        Assert.Equal("CURRENT_TIMESTAMP", await check.ExecuteScalarAsync());
        check.CommandText = "PRAGMA foreign_key_check";
        await using var violations = await check.ExecuteReaderAsync();
        Assert.False(await violations.ReadAsync());
    }

    [Fact]
    public async Task Startup_RequiresTask07Permission_AndEmptyDatabaseGetsSixDepartments()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20261124063831_AddTask06TrackingExtensions");
        var denied = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            DbInitializer.ApplyMigrationsAsync(db, new ConfigurationBuilder().Build()));
        Assert.Contains("CPMS_ALLOW_TASK07_MIGRATION", denied.Message);
        var allowed = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["CPMS_ALLOW_TASK07_MIGRATION"] = "true", ["CPMS_ALLOW_TASK08_MIGRATION"] = "true",
              ["CPMS_ALLOW_TASK09_MIGRATION"] = "true", ["CPMS_ALLOW_TASK11_MIGRATION"] = "true",
              ["CPMS_ALLOW_TASK12_MIGRATION"] = "true" }).Build();
        await DbInitializer.ApplyMigrationsAsync(db, allowed);
        Assert.Equal(6, await db.Departments.CountAsync());
        await DbInitializer.ApplyMigrationsAsync(db, allowed);
        Assert.Equal(6, await db.Departments.CountAsync());
        Assert.False(db.Database.HasPendingModelChanges());
    }
}
