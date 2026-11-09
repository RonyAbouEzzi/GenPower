using GenPower.Admin.Data;
using GenPower.Admin.Models;
using GenPower.Admin.Repositories;
using GenPower.Admin.Services;
using GenPower.Admin.Messaging;
using GenPower.Admin.Hubs;
using GenPower.Admin.Infrastructure;
using GenPower.Admin.Integrations;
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
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true).AddEnvironmentVariables();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<GenPower.Admin.Security.ManagerScope>();
builder.Services.AddScoped<IUserClaimsPrincipalFactory<ApplicationUser>, GenPower.Admin.Security.ManagerClaimsFactory>();
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
builder.Services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddDbContext<AdminDbContext>(o => o.UseMySQL(builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Database connection is missing.")));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o => { o.User.RequireUniqueEmail = true; o.Password.RequiredLength = 10; o.Lockout.MaxFailedAccessAttempts = 5; o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5); })
 .AddEntityFrameworkStores<AdminDbContext>().AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(o => { o.Cookie.Name = "GenPower.Admin.Auth"; o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Home/AccessDenied"; o.Cookie.HttpOnly = true; });
builder.Services.AddAntiforgery(o => o.Cookie.Name = "GenPower.Admin.Antiforgery");
builder.Services.AddDataProtection().SetApplicationName("GenPower.Admin").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "Keys")));
builder.Services.AddSignalR();
builder.Services.Configure<RabbitOptions>(builder.Configuration.GetSection("RabbitMQ"));
builder.Services.AddSingleton<RabbitConnection>();
builder.Services.AddScoped<IOutbox, OutboxWriter>();
builder.Services.AddScoped<IMessageStore, EfMessageStore>();
builder.Services.AddScoped<IAdminRepository, AdminRepository>();
builder.Services.AddScoped<IReportRepository, ReportRepository>();
builder.Services.AddScoped<CatalogueService>();
builder.Services.AddScoped<AreaService>();
builder.Services.AddScoped<SubscriptionService>();
builder.Services.AddScoped<MonthlyPricingService>();
builder.Services.AddScoped<InvoiceService>();
builder.Services.AddScoped<MeterReadingService>();
builder.Services.AddScoped<MeterScanService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<DiagnosticsService>();
builder.Services.AddScoped<MeterPhotoStorage>();
builder.Services.AddHttpClient<IMeterOcrService, AzureMeterOcrService>(http => http.Timeout = TimeSpan.FromSeconds(20));
builder.Services.AddScoped<IMessageHandler, AdminMessageHandler>();
builder.Services.AddHostedService<OutboxDispatcher>();
builder.Services.AddHostedService<InboxConsumer>();
builder.Services.AddHealthChecks().AddCheck<DependencyHealthCheck>("dependencies", tags: ["ready"]);
var app = builder.Build();
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Home/Error"); app.UseHsts(); }
if (app.Configuration.GetValue<bool>("Security:RequireHttps")) app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = x => x.Tags.Contains("ready") });
app.MapHub<UpdatesHub>("/hubs/updates");
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
await AdminBootstrap.InitializeAsync(app.Services, app.Configuration, app.Environment);
await app.RunAsync();
public partial class Program
{
}
