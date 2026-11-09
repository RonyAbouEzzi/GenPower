# Third-party components

The solution uses ASP.NET Core / .NET / Entity Framework Core from Microsoft, MySql.EntityFrameworkCore from Oracle, RabbitMQ.Client, xUnit, and Microsoft.NET.Test.Sdk. Their package licenses and notices are available in the restored NuGet packages and their official repositories.

Browser libraries are vendored so the classroom demonstration does not depend on a CDN:

| Library | Version/source | License |
|---|---|---|
| ASP.NET Core SignalR JavaScript | @microsoft/signalr 10.0.0 | MIT; Microsoft |
| Chart.js | 4.4.8 | MIT; Chart.js contributors |
| jQuery, jQuery Validation, unobtrusive validation | ASP.NET Core MVC template copies | MIT; notices included in wwwroot/lib |
| Bootstrap | ASP.NET Core MVC template copy (unused by the custom layout) | MIT; notices included in wwwroot/lib |

External API documentation: [Azure Image Analysis Read](https://learn.microsoft.com/azure/ai-services/computer-vision/concept-ocr), [EF Core reverse engineering](https://learn.microsoft.com/ef/core/managing-schemas/scaffolding/), [RabbitMQ .NET client guide](https://www.rabbitmq.com/client-libraries/dotnet-api-guide).

The demo payment gateway is project code and performs no real payment processing.


Leaflet 1.9.4 (BSD 2-Clause) is vendored under both apps' wwwroot/lib/leaflet. License files are included. Interactive map backgrounds use OpenStreetMap tiles with visible contributor attribution. Browser caching/referrer behavior is retained; no tile prefetch or offline downloading is implemented. Tile provider URL is configurable under Maps:TileUrlTemplate.


Stripe.net 53.1.0 is restored from NuGet under its MIT license. Its SDK license and dependencies are available in the NuGet package. Stripe-hosted checkout and API access require the user's own test credentials; no account secrets are distributed.
