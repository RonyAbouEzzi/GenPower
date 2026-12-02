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

GenPower uses Stripe-hosted checkout with the user’s own private settings. DieselFlow’s payment simulation is project code and does not charge a bank card.


Leaflet 1.9.4 (BSD 2-Clause) is vendored under GenPower's resident and management static assets and DieselFlow's delivery address static assets. License files are included. Interactive map backgrounds use OpenStreetMap tiles with visible contributor attribution. Browser caching/referrer behavior is retained; no tile prefetch or offline downloading is implemented. Tile provider URL is configurable under Maps:TileUrlTemplate.


Stripe.net 53.1.0 is restored from NuGet under its MIT license. Its SDK license and dependencies are available in the NuGet package. Stripe-hosted checkout and API access require the user's own test credentials; no account secrets are distributed.


PDF documents use QuestPDF under its Community license for this university project. The embedded Noto Sans Arabic font is distributed with its SIL Open Font License in GenPower.Documents/Fonts. DieselFlow reuses the locally vendored Chart.js, jQuery validation and SignalR libraries. Nixtla TimeGPT is an optional external service using the account owner’s private API key.
