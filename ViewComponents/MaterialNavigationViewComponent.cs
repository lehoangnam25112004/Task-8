using System.Security.Claims;
using ConstructionProjectManagement.Services.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace ConstructionProjectManagement.ViewComponents;

public sealed class MaterialNavigationViewComponent(IMaterialService materials) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        var allowed = userId is not null &&
            await materials.CanReadCatalogAsync(userId, HttpContext.RequestAborted);
        return View(allowed);
    }
}
