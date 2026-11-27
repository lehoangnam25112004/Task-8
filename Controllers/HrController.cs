using System.Security.Claims;
using ConstructionProjectManagement.Data;
using ConstructionProjectManagement.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ConstructionProjectManagement.Controllers;

public abstract class HrController(ApplicationDbContext db) : Controller
{
    protected ApplicationDbContext Db => db;
    protected string ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var actor = await HrActor.LoadAsync(db, ActorId, context.HttpContext.RequestAborted);
        if (actor is null || context.ActionDescriptor.EndpointMetadata.OfType<AuthorizeAttribute>()
                .Where(attribute => !string.IsNullOrEmpty(attribute.Roles))
                .Any(attribute => !attribute.Roles!.Split(',').Any(role => actor.Roles.Contains(role.Trim()))))
        {
            context.Result = Forbid();
            return;
        }
        await next();
    }

    protected IActionResult Failure<T>(HrResult<T> result) =>
        result.Forbidden ? Forbid() : BadRequest(result.Error);
}
