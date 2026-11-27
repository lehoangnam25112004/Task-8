using System.Security.Claims;
using ConstructionProjectManagement.Controllers;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Models;
using ConstructionProjectManagement.Services;
using ConstructionProjectManagement.Services.Interfaces;
using ConstructionProjectManagement.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Task = System.Threading.Tasks.Task;

namespace ConstructionProjectManagement.Tests;

public sealed class Task07ControllerTests
{
    [Fact]
    public async Task Edit_InvalidFormPreservesCurrentUserOptionsWithoutCallingSave()
    {
        await using var db = NewContext();
        var service = new EmployeeStub();
        var controller = NewController(service, db);
        var model = new EmployeeEditViewModel { Id = 42, EmployeeCode = "EMP-42", UserId = "locked" };
        controller.ModelState.AddModelError(nameof(model.Phone), "Số điện thoại quá dài.");
        var result = Assert.IsType<ViewResult>(await controller.Edit(42, model, default));
        Assert.Same(model, result.Model);
        Assert.Equal(42, service.OptionsEmployeeId);
        Assert.Equal("actor", service.OptionsActorId);
        Assert.False(service.SaveCalled);
        var options = Assert.IsType<EmployeeFormOptions>(controller.ViewData["Options"]);
        Assert.Contains(options.Users, user => user.Id == "locked");
        Assert.False(controller.ModelState.IsValid);
    }

    [Fact]
    public async Task Create_ServiceDenialReturnsForbidInsteadOfSuccessRedirect()
    {
        await using var db = NewContext();
        var service = new EmployeeStub();
        var controller = NewController(service, db);
        var result = await controller.Create(
            new() { EmployeeCode = "EMP", UserId = "target" }, default);
        Assert.IsType<ForbidResult>(result);
        Assert.True(service.SaveCalled);
    }

    [Fact]
    public async Task Create_OptionsPermissionRevokedReturnsForbidWithoutThrowing()
    {
        await using var db = NewContext();
        var service = new EmployeeStub { DenyOptions = true };
        var controller = NewController(service, db);
        Assert.IsType<ForbidResult>(await controller.Create(default(CancellationToken)));
        Assert.False(service.SaveCalled);
    }

    [Fact]
    public async Task Edit_MismatchedIdCannotReachService()
    {
        await using var db = NewContext();
        var service = new EmployeeStub();
        var controller = NewController(service, db);
        Assert.IsType<BadRequestResult>(await controller.Edit(
            7, new EmployeeEditViewModel { Id = 8 }, default));
        Assert.False(service.SaveCalled);
        Assert.Null(service.OptionsEmployeeId);
    }

    private static ApplicationDbContext NewContext() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite("Data Source=:memory:").Options);

    private static EmployeesController NewController(IEmployeeService service, ApplicationDbContext db) =>
        new(service, db, new EquipmentService(db))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, "actor")], "test"))
                }
            }
        };

    private sealed class EmployeeStub : IEmployeeService
    {
        public bool SaveCalled { get; private set; }
        public int? OptionsEmployeeId { get; private set; }
        public string? OptionsActorId { get; private set; }
        public bool DenyOptions { get; init; }

        public Task<HrResult<EmployeeFormOptions>> GetOptionsAsync(int? id, string actorUserId,
            CancellationToken cancellationToken = default)
        {
            OptionsEmployeeId = id;
            OptionsActorId = actorUserId;
            if (DenyOptions) return Task.FromResult(HrResult<EmployeeFormOptions>.Denied());
            return Task.FromResult(HrResult<EmployeeFormOptions>.Ok(new(
                [new("locked", "Nhân viên [Tài khoản đã khóa]")], [])));
        }

        public Task<HrResult<EmployeeSaveWarning>> SaveAsync(Employee employee, string actorUserId,
            CancellationToken cancellationToken = default)
        {
            SaveCalled = true;
            return Task.FromResult(HrResult<EmployeeSaveWarning>.Denied());
        }

        public Task<HrResult<EmployeeListViewModel>> SearchAsync(string actorUserId, string? keyword = null,
            int? departmentId = null, bool? isActive = null, int page = 1, int pageSize = 20,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("Unexpected search.");

        public Task<HrResult<EmployeeEditViewModel>> GetEditAsync(int id, string actorUserId,
            CancellationToken cancellationToken = default) => throw new InvalidOperationException("Unexpected lookup.");
    }
}
