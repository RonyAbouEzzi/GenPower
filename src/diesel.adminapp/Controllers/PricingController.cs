using System.Globalization;
using GenPower.Contracts;
using Microsoft.AspNetCore.WebUtilities;

namespace DieselManagement.Web.Controllers;

[Authorize(Roles = Roles.Operators)]
public sealed class PricingController(DieselDbContext db, InventoryService service) : BusinessController(db)
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var price = await Db.Set<DieselPrice>().AsNoTracking().SingleOrDefaultAsync(p => p.IsCurrent, ct);
        await Populate(ct);
        return View(price is null ? new PriceForm() : new PriceForm
        {
            Price = price.PricePerLitre, Fee = price.DeliveryFee, UsdToLbp = price.UsdToLbp, PerKilometre = price.PerKilometre,
            DispatchLocation = price.DispatchLocation ?? "",
            DispatchMapUrl = Geography.ValidPoint(price.DispatchLatitude, price.DispatchLongitude)
                ? Ui.MapUrl(price.DispatchLatitude!.Value, price.DispatchLongitude!.Value) : ""
        });
    }

    [HttpPost]
    public async Task<IActionResult> Index(PriceForm form, CancellationToken ct)
    {
        if (!TryDispatchPoint(form.DispatchMapUrl, out var latitude, out var longitude))
            ModelState.AddModelError(nameof(form.DispatchMapUrl), "Paste an OpenStreetMap link with a map location or marker.");

        return await SaveAsync(async () => await service.SetPriceAsync(await ActorAsync(ct), form.Price, form.Fee,
            form.UsdToLbp, form.PerKilometre, form.DispatchLocation, latitude, longitude, ct), "Index", form, () => Populate(ct));
    }

    private async Task Populate(CancellationToken ct) =>
        ViewBag.History = await Db.Set<DieselPrice>().AsNoTracking().OrderByDescending(p => p.CreatedAt).Take(100).ToListAsync(ct);

    private static bool TryDispatchPoint(string? link, out double latitude, out double longitude)
    {
        latitude = longitude = 0;
        if (!Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps ||
            uri.Host is not ("www.openstreetmap.org" or "openstreetmap.org"))
            return false;

        var query = QueryHelpers.ParseQuery(uri.Query);
        var parts = uri.Fragment.StartsWith("#map=", StringComparison.Ordinal) ? uri.Fragment[5..].Split('/') : [];
        var lat = query.TryGetValue("mlat", out var markerLat) ? markerLat.ToString() : parts.ElementAtOrDefault(1);
        var lng = query.TryGetValue("mlon", out var markerLng) ? markerLng.ToString() : parts.ElementAtOrDefault(2);
        return double.TryParse(lat, NumberStyles.Float, CultureInfo.InvariantCulture, out latitude) &&
            double.TryParse(lng, NumberStyles.Float, CultureInfo.InvariantCulture, out longitude) &&
            Geography.ValidPoint(latitude, longitude);
    }
}
