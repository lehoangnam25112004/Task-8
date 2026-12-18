using Microsoft.AspNetCore.Mvc;

namespace ConstructionProjectManagement.Helpers;

public static class HandoverReturnUrl
{
    public static string? Resolve(IUrlHelper url, HttpRequest request, int? id)
    {
        var target = request.Query["returnUrl"].ToString();
        var baseUri = new Uri($"{request.Scheme}://{request.Host}");
        var expected = id.HasValue
            ? url.Action("Details", "Handover", new { id })!
            : url.Action("Index", "Handover")!;
        return url.IsLocalUrl(target) && Uri.TryCreate(baseUri, target, out var result) &&
            (string.Equals(result.AbsolutePath.TrimEnd('/'), expected.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) ||
             !id.HasValue && string.Equals(result.AbsolutePath.TrimEnd('/'), expected.TrimEnd('/') + "/Index", StringComparison.OrdinalIgnoreCase))
            ? target : null;
    }
}
