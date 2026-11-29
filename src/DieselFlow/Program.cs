using DieselManagement.Application.Abstractions;
using DieselManagement.Infrastructure.Repositories;
using DieselManagement.Infrastructure.Messaging;
using DieselManagement.Infrastructure.Forecasting;
using DieselManagement.Infrastructure.Assistant;
using DieselManagement.Web.Infrastructure;
using DieselManagement.Web.Hubs;
using DieselManagement.Web.Infrastructure.Authentication;
using GenPower.Messaging.Abstractions;
using GenPower.Messaging.Configuration;
using GenPower.Messaging.Transport;
using GenPower.Messaging.HostedServices;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using System.Threading.RateLimiting;
var builder=WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json",true,true)
    .AddJsonFile("appsettings.Stripe.local.json",optional:true,reloadOnChange:true).AddEnvironmentVariables();
builder.Services.AddScoped<IStripeCheckoutGateway,DieselManagement.Infrastructure.Payments.StripeCheckoutGateway>();
builder.Services.AddScoped<StripeCheckoutService>();
builder.Services.AddDbContext<DieselDbContext>(o=>o.UseMySQL(builder.Configuration.GetConnectionString("DefaultConnection")??throw new InvalidOperationException("Supplier database connection missing.")));
builder.Services.AddIdentity<DieselUser,IdentityRole>(o=>{o.User.RequireUniqueEmail=true;o.Password.RequiredLength=10;o.Lockout.MaxFailedAccessAttempts=5;o.Lockout.DefaultLockoutTimeSpan=TimeSpan.FromMinutes(5);}).AddEntityFrameworkStores<DieselDbContext>().AddDefaultTokenProviders();
builder.Services.AddScoped<SupplierCookieEvents>();builder.Services.ConfigureApplicationCookie(o=>{o.Cookie.Name="DieselFlow.Auth";o.Cookie.HttpOnly=true;o.LoginPath="/Account/Login";o.AccessDeniedPath="/Home/Denied";o.EventsType=typeof(SupplierCookieEvents);});
var keyDirectory=Path.Combine(builder.Environment.ContentRootPath,"App_Data","Keys");
builder.Services.AddDataProtection().SetApplicationName("DieselFlow").PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
builder.Services.AddJwtSessionCookies(keyDirectory);
builder.Services.AddControllersWithViews(o=>{o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());o.Filters.Add<BusinessExceptionFilter>();});
builder.Services.AddAuthorization(options =>
{
    var signedIn = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder(IdentityConstants.ApplicationScheme)
        .RequireAuthenticatedUser().RequireRole(Roles.All).Build();
    options.DefaultPolicy = signedIn;
    options.FallbackPolicy = signedIn;
});
builder.Services.AddAntiforgery(o=>o.Cookie.Name="DieselFlow.Antiforgery");builder.Services.AddSignalR();
builder.Services.AddRateLimiter(o=>{o.RejectionStatusCode=429;o.AddPolicy("accounts",c=>RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString()??"local",_=>new FixedWindowRateLimiterOptions{PermitLimit=20,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));});
builder.Services.AddRateLimiter(options => options.AddPolicy("assistant", context =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 8, Window = TimeSpan.FromMinutes(1) })));
builder.Services.AddHttpClient<OpenRouterQuestionRouter>(http => http.Timeout = TimeSpan.FromSeconds(25));
builder.Services.AddScoped<IDieselRepository,DieselRepository>();builder.Services.AddScoped<IDieselEvents,DieselEvents>();builder.Services.AddScoped<IEmployeeDirectory,EmployeeDirectory>();
builder.Services.AddScoped<InventoryService>();builder.Services.AddScoped<OrderService>();builder.Services.AddScoped<DeliveryService>();builder.Services.AddScoped<BillingService>();
builder.Services.AddHttpClient<IDemandForecaster,TimeGptForecaster>(http=>http.Timeout=TimeSpan.FromSeconds(20));
builder.Services.AddScoped<IMessageHandler,DieselMessageHandler>();builder.Services.AddScoped<IMessageStore,DieselMessageStore>();builder.Services.Configure<RabbitOptions>(builder.Configuration.GetSection("RabbitMQ"));builder.Services.AddSingleton<RabbitConnection>();builder.Services.AddHostedService<OutboxDispatcher>();builder.Services.AddHostedService<InboxConsumer>();builder.Services.AddHostedService<NotificationDispatcher>();
builder.Services.AddScoped<DieselManagement.Web.Reporting.ReportReader>();builder.Services.AddSingleton<GenPower.Documents.BusinessDocumentRenderer>();
builder.Services.PostConfigure<GenPower.Messaging.Configuration.RabbitOptions>(o=>o.AppName="Diesel");
var app=builder.Build();app.UseExceptionHandler("/Home/Error");if(!app.Environment.IsDevelopment())app.UseHsts();if(app.Configuration.GetValue<bool>("Security:RequireHttps"))app.UseHttpsRedirection();app.UseStatusCodePagesWithReExecute("/Home/Problem","?code={0}");app.UseStaticFiles();app.UseRouting();app.UseAuthentication();app.UseAuthorization();app.UseRateLimiter();app.MapHub<UpdatesHub>("/hubs/updates", options => options.CloseOnAuthenticationExpiration = true).RequireAuthorization();app.MapControllerRoute("default","{controller=Home}/{action=Index}/{id?}").RequireAuthorization();app.MapGet("/health/live",()=>Results.Ok(new{status="Healthy"})).AllowAnonymous();await DieselBootstrap.InitializeAsync(app.Services,app.Configuration);await app.RunAsync();
public partial class Program{}
