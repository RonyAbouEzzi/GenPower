using GenPower.Client.Models;
using GenPower.Client.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Client.Controllers;

[Authorize]
public sealed class AccountController(SignInManager<ApplicationUser> signIn, GenPower.Client.Services.ResidentService residents) : OperationController
{
    [AllowAnonymous, HttpGet] public IActionResult Login(string? returnUrl = null) => User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Dashboard") : View(new LoginViewModel { ReturnUrl = returnUrl });
    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);
        var result = await signIn.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
            return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl!) : RedirectToAction("Index", "Dashboard");
        ModelState.AddModelError("", result.IsLockedOut ? "Too many attempts. Please try again later." : "Email or password is incorrect.");
        return View(model);
    }
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Register(CancellationToken ct)
    {

        return View(new RegisterViewModel());
    }
    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken ct)
    {

        if (!ModelState.IsValid)
            return View(model);
        ApplicationUser? user = null;
        if (!await ExecuteAsync(async () => { user = await residents.RegisterAsync(model, ct); }))
            return View(model);
        await signIn.SignInAsync(user!, false);
        TempData["Success"] = "Account created. Choose a generator and plan from My plan, then submit it for approval.";
        return RedirectToAction("Index", "Dashboard");
    }
}
