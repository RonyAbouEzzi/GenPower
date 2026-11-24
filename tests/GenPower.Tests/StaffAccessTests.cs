using System.Reflection;
using System.Security.Claims;
using GenPower.Admin.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace GenPower.Tests;

public sealed class StaffAccessTests
{
    [Theory]
    [InlineData(typeof(SubscriptionsController), "Index", "Staff", true)]
    [InlineData(typeof(SubscriptionsController), "Create", "Staff", true)]
    [InlineData(typeof(RequestsController), "Index", "Staff", true)]
    [InlineData(typeof(RequestsController), "Decide", "Staff", true)]
    [InlineData(typeof(ReadingsController), "Index", "Staff", true)]
    [InlineData(typeof(InvoicesController), "Generate", "Staff", true)]
    [InlineData(typeof(InvoicesController), "Price", "Staff", false)]
    [InlineData(typeof(FuelStorageController), "Details", "Staff", false)]
    [InlineData(typeof(RequestsController), "Decide", "Customer", false)]
    [InlineData(typeof(RequestsController), "Decide", "Collector", false)]
    [InlineData(typeof(SubscriptionsController), "Create", "Collector", false)]
    public async Task Staff_access_matches_workspace_responsibilities(Type controller, string action, string role, bool allowed)
    {
        using var services = new ServiceCollection().AddLogging().AddAuthorization().BuildServiceProvider();
        var policies = services.GetRequiredService<IAuthorizationPolicyProvider>();
        var authorization = services.GetRequiredService<IAuthorizationService>();
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "Test"));
        var actions = controller.GetMethods().Where(method => method.Name == action).ToList();
        Assert.NotEmpty(actions);

        foreach (var method in actions)
        {
            var metadata = controller.GetCustomAttributes<AuthorizeAttribute>()
                .Concat(method.GetCustomAttributes<AuthorizeAttribute>());
            var policy = await AuthorizationPolicy.CombineAsync(policies, metadata);
            Assert.NotNull(policy);
            var result = await authorization.AuthorizeAsync(user, null, policy);
            Assert.Equal(allowed, result.Succeeded);
        }
    }
}
