using GenPower.Client.Data;
using GenPower.Client.Models;
using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.Messaging;
using GenPower.Client.Hubs;
using GenPower.Client.Infrastructure;
using GenPower.Client.Integrations;
using GenPower.Client.Security;
using GenPower.Messaging.Abstractions;
using GenPower.Messaging.Configuration;
using GenPower.Messaging.Transport;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true)
    .AddJsonFile("appsettings.Stripe.local.json", optional: true, reloadOnChange: true).AddEnvironmentVariables();
var connection = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("GenPower database connection is missing.");
builder.Services.AddHttpContextAccessor();
builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddDbContext<ClientDbContext>(o => o.UseMySQL(connection));
builder.Services.AddDbContext<GenPower.Admin.Data.AdminDbContext>(o => o.UseMySQL(connection));
builder.Services.AddScoped<GenPower.Admin.Security.ManagerScope>();
var keyDirectory = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "Keys");
builder.Services.AddGenPowerIdentity(keyDirectory);
builder.Services.AddAntiforgery(o => o.Cookie.Name = "GenPower.Antiforgery");
builder.Services.AddDataProtection().SetApplicationName("GenPower.Client")
    .PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
builder.Services.AddSignalR();
builder.Services.Configure<RabbitOptions>(builder.Configuration.GetSection("RabbitMQ"));
builder.Services.AddSingleton<RabbitConnection>();
builder.Services.AddScoped<IOutbox, OutboxWriter>();
builder.Services.AddKeyedScoped<IOutbox, GenPower.Admin.Messaging.OutboxWriter>("Management");
builder.Services.AddScoped<IClientRepository, ClientRepository>();
builder.Services.AddScoped<ResidentService>();
builder.Services.AddScoped<PlanCatalogueService>();
builder.Services.AddScoped<InvoiceDocumentService>();
builder.Services.AddSingleton<GenPower.Documents.InvoicePdfRenderer>();
builder.Services.AddScoped<IPaymentGateway, StripePaymentGateway>();
builder.Services.AddScoped<CardCheckoutService>();
builder.Services.AddHostedService<CardCheckoutReconciler>();
builder.Services.AddScoped<GenPower.Admin.Fuel.FuelMessageHandler>();
builder.Services.AddScoped<GenPower.Admin.Fuel.FuelService>();
builder.Services.AddScoped<GenPower.Admin.Fuel.FuelCheckoutService>();
builder.Services.AddScoped<GenPower.Admin.Fuel.FuelStorageService>();
builder.Services.AddDbContext<GenPower.Admin.Fuel.FuelDbContext>(o=>o.UseMySQL(connection));
builder.Services.AddScoped<IMessageStore,GenPower.Admin.Fuel.FuelMessageStore>();
builder.Services.AddHostedService<GenPower.Messaging.HostedServices.OutboxDispatcher>();
builder.Services.AddHostedService<GenPower.Messaging.HostedServices.InboxConsumer>();
builder.Services.AddSingleton<GenPower.Documents.BusinessDocumentRenderer>();
builder.Services.AddScoped<ClientMessageHandler>();
builder.Services.AddScoped<GenPower.Admin.Messaging.AdminMessageHandler>();
builder.Services.AddScoped<EfMessageStore>(p => new(p.GetRequiredService<ClientDbContext>(), p.GetRequiredService<ClientMessageHandler>(),
    p.GetRequiredService<Microsoft.AspNetCore.SignalR.IHubContext<UpdatesHub>>(), p.GetRequiredService<ILogger<EfMessageStore>>()));
builder.Services.AddScoped<GenPower.Admin.Messaging.EfMessageStore>(p => new(p.GetRequiredService<GenPower.Admin.Data.AdminDbContext>(),
    p.GetRequiredService<GenPower.Admin.Messaging.AdminMessageHandler>(), p.GetRequiredService<Microsoft.AspNetCore.SignalR.IHubContext<GenPower.Admin.Hubs.UpdatesHub>>(),
    p.GetRequiredService<ILogger<GenPower.Admin.Messaging.EfMessageStore>>()));
builder.Services.AddHostedService<LocalGenPowerDispatcher>();
builder.Services.AddScoped<GenPower.Admin.Repositories.IAdminRepository, GenPower.Admin.Repositories.AdminRepository>();
builder.Services.AddScoped<GenPower.Admin.Repositories.IReportRepository, GenPower.Admin.Repositories.ReportRepository>();
builder.Services.AddScoped<GenPower.Admin.Services.CatalogueService>();
builder.Services.AddScoped<GenPower.Admin.Services.AreaService>();
builder.Services.AddScoped<GenPower.Admin.Services.SubscriptionService>();
builder.Services.AddScoped<GenPower.Admin.Services.MonthlyPricingService>();
builder.Services.AddScoped<GenPower.Admin.Services.InvoiceService>();
builder.Services.AddScoped<GenPower.Admin.Services.CollectorService>();
builder.Services.AddScoped<GenPower.Admin.Services.MeterReadingService>();
builder.Services.AddScoped<GenPower.Admin.Services.MeterScanService>();
builder.Services.AddScoped<GenPower.Admin.Services.ReportService>();
builder.Services.AddScoped<GenPower.Admin.Services.DiagnosticsService>();
builder.Services.AddScoped<GenPower.Admin.Services.InvoiceDocumentService>();
builder.Services.AddScoped<GenPower.Admin.Services.MeterPhotoStorage>();
builder.Services.AddScoped<GenPower.Admin.Services.PlanImageStorage>();
builder.Services.AddHttpClient<GenPower.Admin.Integrations.IMeterOcrService, GenPower.Admin.Integrations.AzureMeterOcrService>(http => http.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddHealthChecks().AddCheck<DependencyHealthCheck>("dependencies", tags: ["ready"]);
builder.Services.PostConfigure<GenPower.Messaging.Configuration.RabbitOptions>(o=>o.AppName="GenPower");
var app = builder.Build();
app.UseExceptionHandler("/Home/Error");
if (!app.Environment.IsDevelopment()) app.UseHsts();
app.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}");
if (app.Configuration.GetValue<bool>("Security:RequireHttps")) app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = x => x.Tags.Contains("ready") }).AllowAnonymous();
app.MapHub<UpdatesHub>("/hubs/updates", options => options.CloseOnAuthenticationExpiration = true)
    .RequireAuthorization(PortalAuthentication.ResidentAccess);
app.MapHub<GenPower.Admin.Hubs.UpdatesHub>("/Management/hubs/updates", options => options.CloseOnAuthenticationExpiration = true)
    .RequireAuthorization(PortalAuthentication.ManagementAccess);
app.MapControllerRoute("management", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .RequireAuthorization(PortalAuthentication.ManagementAccess);
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}")
    .RequireAuthorization(PortalAuthentication.ResidentAccess);
await GenPower.Admin.Data.AdminBootstrap.InitializeAsync(app.Services, app.Configuration, app.Environment);
await ClientBootstrap.InitializeAsync(app.Services, app.Configuration, app.Environment);
await app.RunAsync();
public partial class Program { }
