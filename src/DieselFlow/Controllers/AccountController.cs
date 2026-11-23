using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using DieselManagement.Application.Abstractions;
namespace DieselManagement.Web.Controllers;
public sealed class AccountController(DieselDbContext db,UserManager<DieselUser> users,SignInManager<DieselUser> signIn,IDieselEvents events):BusinessController(db)
{
    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl, decimal? litres) =>
        User.Identity?.IsAuthenticated == true
            ? AccountDestination(User.IsInRole(Roles.Customer) ? litres : null)
            : View(new LoginForm { ReturnUrl = returnUrl, Litres = litres });

    [AllowAnonymous, HttpPost, EnableRateLimiting("accounts")]
    public async Task<IActionResult> Login(LoginForm f)
    {
        if (!ModelState.IsValid)
            return View(f);

        var user = await users.FindByEmailAsync(f.Email);
        var result = user is { IsActive: true }
            ? await signIn.PasswordSignInAsync(user, f.Password, false, true)
            : Microsoft.AspNetCore.Identity.SignInResult.Failed;
        if (result.Succeeded)
        {
            events.Audit(user!.Id, "Login", user.Id, "Supplier account signed in");
            await Db.SaveChangesAsync();
            if (Url.IsLocalUrl(f.ReturnUrl))
                return LocalRedirect(f.ReturnUrl!);

            var canOrderFromEstimate = f.Litres.HasValue && await users.IsInRoleAsync(user, Roles.Customer);
            return AccountDestination(canOrderFromEstimate ? f.Litres : null);
        }

        ModelState.AddModelError("", result.IsLockedOut
            ? "Too many unsuccessful attempts. Please try again in five minutes."
            : "The email or password is incorrect, or this account is inactive.");
        return View(f);
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register(decimal? litres) => View(new RegisterForm { Litres = litres });

    [AllowAnonymous, HttpPost, EnableRateLimiting("accounts")]
    public async Task<IActionResult> Register(RegisterForm f)
    {
        if (!ModelState.IsValid)
            return View(f);

        await using var tx = await Db.Database.BeginTransactionAsync();
        var user = new DieselUser
        {
            UserName = f.Email, Email = f.Email, DisplayName = f.Name.Trim(),
            PhoneNumber = f.Phone, EmailConfirmed = true
        };
        var result = await users.CreateAsync(user, f.Password);
        if (result.Succeeded)
        {
            result = await users.AddToRoleAsync(user, Roles.Customer);
            if (result.Succeeded)
            {
                var customer = new Customer { UserId = user.Id, Name = user.DisplayName, Email = user.Email!, Phone = f.Phone };
                Db.Add(customer);
                Db.Add(new CustomerAddress { CustomerId = customer.Id, Label = "Primary address", Address = f.Address.Trim() });
                events.Audit(user.Id, "Customer registered", customer.Id, "Direct supplier customer");
                await Db.SaveChangesAsync();
                await tx.CommitAsync();
                await signIn.SignInAsync(user, false);
                return AccountDestination(f.Litres);
            }
        }

        foreach (var error in result.Errors)
            ModelState.AddModelError("", error.Description);
        return View(f);
    }

    private IActionResult AccountDestination(decimal? litres) =>
        litres is decimal quantity && Quantities.IsValid(quantity)
            ? RedirectToAction("Create", "Orders", new { litres = quantity })
            : RedirectToAction("Index", "Home");
    [HttpPost]public async Task<IActionResult> Logout(){await signIn.SignOutAsync();return RedirectToAction(nameof(Login));}
    [HttpGet]public async Task<IActionResult> Profile(){var u=(await users.GetUserAsync(User))!;return View(new ProfileForm{Name=u.DisplayName,Phone=u.PhoneNumber??""});}
    [HttpPost]public async Task<IActionResult> Profile(ProfileForm f){if(ModelState.IsValid){var u=(await users.GetUserAsync(User))!;await using var tx=await Db.Database.BeginTransactionAsync();if(!string.IsNullOrEmpty(f.NewPassword)){var result=await users.ChangePasswordAsync(u,f.CurrentPassword??"",f.NewPassword);foreach(var e in result.Errors)ModelState.AddModelError("",e.Description);}if(ModelState.IsValid){u.DisplayName=f.Name.Trim();u.PhoneNumber=f.Phone;var result=await users.UpdateAsync(u);foreach(var e in result.Errors)ModelState.AddModelError("",e.Description);if(result.Succeeded){var c=await Db.Set<Customer>().SingleOrDefaultAsync(c=>c.UserId==u.Id);if(c is not null){c.Name=u.DisplayName;c.Phone=f.Phone;}events.Audit(u.Id,"Profile updated",u.Id,"Supplier profile");await Db.SaveChangesAsync();await tx.CommitAsync();await signIn.RefreshSignInAsync(u);TempData["Success"]="Profile updated.";return RedirectToAction(nameof(Profile));}}}return View(f);}
}
