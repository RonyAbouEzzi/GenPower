using GenPower.Admin.Models;
using GenPower.Admin.Data;
using GenPower.Admin.Security;
using Microsoft.EntityFrameworkCore;
using GenPower.Admin.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
namespace GenPower.Admin.Controllers;

[Authorize]
[Area("Management")]
public sealed class AccountController(SignInManager<ApplicationUser> signIn, UserManager<ApplicationUser> users, AdminDbContext db, ManagerScope scope) : OperationController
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
        return RedirectToAction("Index", "Home", new { area = "" });
    }

    [Authorize(Roles = "Admin,Manager"), HttpGet]
    public async Task<IActionResult> Team(CancellationToken ct)
    {
        var members = await (from u in db.Users
                             join ur in db.UserRoles on u.Id equals ur.UserId
                             join r in db.Roles on ur.RoleId equals r.Id
                             where r.Name == "Admin" || r.Name == "Manager" || r.Name == "Staff" || r.Name == "Collector"
                             select new TeamMember(u.Id, u.DisplayName ?? u.Email ?? "", u.Email ?? "", r.Name!, u.ManagerId)).ToListAsync(ct);
        ViewBag.Managers = scope.IsAdmin ? await OwnerOptions.ManagersAsync(db, ct) : [];
        return View(members.Where(u => scope.IsAdmin || u.Id == scope.ManagerId || u.ManagerId == scope.ManagerId).ToList());
    }
    [Authorize(Roles = "Admin,Manager"), HttpGet]
    public async Task<IActionResult> CreateStaff(CancellationToken ct)
    {
        ViewBag.Managers = scope.IsAdmin ? await OwnerOptions.ManagersAsync(db, ct) : [];
        return View(new StaffViewModel { ManagerId = scope.ManagerId });
    }
    [Authorize(Roles = "Admin,Manager"), HttpPost]
    public async Task<IActionResult> CreateStaff(StaffViewModel model, CancellationToken ct)
    {
        ViewBag.Managers = scope.IsAdmin ? await OwnerOptions.ManagersAsync(db, ct) : [];
        if (!scope.IsAdmin && model.Role is not ("Staff" or "Collector"))
            return Forbid();
        if (!scope.IsAdmin && !string.IsNullOrWhiteSpace(model.ManagerId) && model.ManagerId != scope.ManagerId)
            ModelState.AddModelError(nameof(model.ManagerId), "You can create team accounts only for your own Manager workspace.");
        var manager = scope.IsAdmin ? model.ManagerId : scope.ManagerId;
        if (model.Role is "Staff" or "Collector")
        {
            var owner = manager is null ? null : await users.FindByIdAsync(manager);
            if (owner is null || !await users.IsInRoleAsync(owner, "Manager"))
                ModelState.AddModelError(nameof(model.ManagerId), "Choose the team member's manager.");
        }
        if (!ModelState.IsValid)
            return View(model);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = new ApplicationUser { Id = Guid.NewGuid().ToString(), Email = model.Email.Trim(), UserName = model.Email.Trim(), DisplayName = model.DisplayName.Trim(), ManagerId = model.Role is "Staff" or "Collector" ? manager : null };
        var result = await users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError("", error.Description);
            return View(model);
        }
        var assigned = await users.AddToRoleAsync(user, model.Role);
        if (!assigned.Succeeded)
        {
            ModelState.AddModelError("", "Could not assign the role.");
            return View(model);
        }
        db.AuditLogs.Add(new() { Actor = ActorId, Action = "TeamAccountCreated", EntityId = user.Id, Detail = model.Role, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        TempData["Success"] = "Account created with its assigned access.";
        return RedirectToAction(nameof(Team));
    }
}
