using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ConstructionProjectManagement.Helpers;

public sealed class VietnameseIdentityPageFilter(ILogger<VietnameseIdentityPageFilter> logger) : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is PageResult result &&
            context.HttpContext.Request.Path.StartsWithSegments("/Identity"))
        {
            var modelState = result.ViewData?.ModelState ??
                (context.Controller is PageModel page ? page.ModelState : context.ModelState);
            foreach (var entry in modelState.Values)
            {
                for (var index = 0; index < entry.Errors.Count; index++)
                {
                    var error = entry.Errors[index];
                    if (error.Exception is null && !string.IsNullOrWhiteSpace(error.ErrorMessage))
                        entry.Errors[index] = new ModelError(IdentityUiDisplay.Message(error.ErrorMessage, logger));
                }
            }
        }
        await next();
    }
}
