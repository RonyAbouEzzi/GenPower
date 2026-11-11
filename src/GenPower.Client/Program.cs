using GenPower.Client.Data;
using GenPower.Client.Models;
using GenPower.Client.Repositories;
using GenPower.Client.Services;
using GenPower.Client.Messaging;
using GenPower.Client.Hubs;
using GenPower.Client.Infrastructure;
using GenPower.Client.Integrations;
using GenPower.Messaging.Abstractions;
using GenPower.Messaging.Configuration;
using GenPower.Messaging.HostedServices;
using GenPower.Messaging.Transport;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
// Optional local overrides are never included in source control or the delivery archive.
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true).AddJsonFile("appsettings.Stripe.local.json", optional: true, reloadOnChange: true).AddEnvironmentVariables();
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddDbContext<ClientDbContext>(o => o.UseMySQL(builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Database connection is missing.")));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o => { o.User.RequireUniqueEmail = true; o.Password.RequiredLength = 10; o.Lockout.MaxFailedAccessAttempts = 5; o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5); })
 .AddEntityFrameworkStores<ClientDbContext>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(o => { o.Cookie.Name = "GenPower.Client.Auth"; o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Home/AccessDenied"; o.Cookie.HttpOnly = true; });
builder.Services.AddAntiforgery(o => o.Cookie.Name = "GenPower.Client.Antiforgery");
builder.Services.AddDataProtection().SetApplicationName("GenPower.Client").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "Keys")));
builder.Services.AddSignalR();
builder.Services.Configure<RabbitOptions>(builder.Configuration.GetSection("RabbitMQ"));
builder.Services.AddSingleton<RabbitConnection>();
builder.Services.AddScoped<IOutbox, OutboxWriter>();
builder.Services.AddScoped<IMessageStore, EfMessageStore>();
builder.Services.AddScoped<IClientRepository, ClientRepository>();
builder.Services.AddScoped<InvoiceDocumentService>();
builder.Services.AddSingleton<GenPower.Documents.InvoicePdfRenderer>();
builder.Services.AddScoped<ResidentService>();
builder.Services.AddScoped<PlanCatalogueService>();
builder.Services.AddScoped<IPaymentGateway, StripePaymentGateway>();
builder.Services.AddScoped<CardCheckoutService>();
builder.Services.AddHostedService<CardCheckoutReconciler>();
builder.Services.AddScoped<IMessageHandler, ClientMessageHandler>();
builder.Services.AddHostedService<OutboxDispatcher>();
builder.Services.AddHostedService<InboxConsumer>();
builder.Services.AddHealthChecks().AddCheck<DependencyHealthCheck>("dependencies", tags: ["ready"]);
builder.Services.AddAuthorization(options => options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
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
app.MapHub<UpdatesHub>("/hubs/updates");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
await ClientBootstrap.InitializeAsync(app.Services, app.Configuration, app.Environment);
await app.RunAsync();
public partial class Program
{
}
