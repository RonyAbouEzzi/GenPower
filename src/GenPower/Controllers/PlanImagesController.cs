using GenPower.Admin.Services;
using GenPower.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GenPower.Client.Controllers;

public sealed class PlanImagesController(PlanImageStorage images) : Controller
{
    [AllowAnonymous, HttpGet("/plan-images/{fileName}")]
    public IActionResult Get(string fileName)
    {
        var path = images.Resolve(fileName);
        if (path is null || !System.IO.File.Exists(path)) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "public, max-age=86400";
        return PhysicalFile(path, PlanImageUrls.ContentType(fileName)!);
    }
}
