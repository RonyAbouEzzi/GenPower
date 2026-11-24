using GenPower.Admin.Models;
using GenPower.Admin.Data;
using GenPower.Admin.Security;
using Microsoft.EntityFrameworkCore;
using GenPower.Admin.ViewModels;
using GenPower.Client.Infrastructure;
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
    public async Task<IActionResult> Team(string? q, CancellationToken ct, int page = 1)
    {
        var term = ListSearch.Normalize(q);
        var members = await (from u in db.Users
                             join ur in db.UserRoles on u.Id equals ur.UserId
                             join r in db.Roles on ur.RoleId equals r.Id
                             where (r.Name == "Admin" || r.Name == "Manager" || r.Name == "Staff" || r.Name == "Collector") &&
                                 (scope.IsAdmin || scope.ManagerId != null && (u.Id == scope.ManagerId || u.ManagerId == scope.ManagerId))
                             orderby u.DisplayName ?? u.Email, u.Id, r.Name
                             select new TeamMember(u.Id, u.DisplayName ?? u.Email ?? "", u.Email ?? "", r.Name!, u.ManagerId, u.BusinessName)).ToListAsync(ct);
        var owners = members.Where(m => m.Role == "Manager").ToDictionary(m => m.Id);
        var filtered = members.Where(m => ListSearch.Matches(term, m.Name, m.Email, m.Role, m.BusinessName,
            m.ManagerId is { } owner ? owners.GetValueOrDefault(owner)?.BusinessName ?? owners.GetValueOrDefault(owner)?.Name : null)).ToList();
        var listing = PageResult<TeamMember>.Slice(filtered, page);
        var collectorIds = listing.Items.Where(u => u.Role == "Collector").Select(u => u.Id).ToArray();
        var assignments = await (from assignment in db.CollectorAreas
                                 join area in db.Areas on assignment.AreaId equals area.Id
                                 where area.IsActive && collectorIds.Contains(assignment.CollectorId)
                                 orderby area.Name
                                 select new { assignment.CollectorId, area.Name }).ToListAsync(ct);
        ViewBag.CollectorAreas = assignments.ToLookup(a => a.CollectorId, a => a.Name);
        ViewBag.TeamManagers = owners;
        ViewData["ListSearch"] = term;
        return View(listing);
    }

    [Authorize(Roles = "Admin,Manager"), HttpGet]
    public async Task<IActionResult> CollectorAreas(string id, CancellationToken ct)
    {
        var collector = await users.FindByIdAsync(id);
        if (!await CanAssignCollectorAsync(collector))
            return NotFound();
        var selected = await db.CollectorAreas.AsNoTracking().Where(a => a.CollectorId == id).Select(a => a.AreaId).ToArrayAsync(ct);
        return View(await CollectorAreaOptionsAsync(collector!, selected, ct));
    }

    [Authorize(Roles = "Admin,Manager"), HttpPost]
    public async Task<IActionResult> CollectorAreas(string id, string[] areaIds, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var collector = (await db.Users.FromSqlInterpolated($"SELECT * FROM management_asp_net_users WHERE Id={id} FOR UPDATE")
            .ToListAsync(ct)).SingleOrDefault();
        if (!await CanAssignCollectorAsync(collector))
            return NotFound();
        areaIds = areaIds.Distinct().ToArray();
        var model = await CollectorAreaOptionsAsync(collector!, areaIds, ct);
        if (areaIds.Except(model.Areas.Select(a => a.Id)).Any())
        {
            ModelState.AddModelError("", "Choose active service areas owned by the collector's manager.");
            return View(model);
        }
        await db.CollectorAreas.Where(a => a.CollectorId == id).ExecuteDeleteAsync(ct);
        db.CollectorAreas.AddRange(areaIds.Select(areaId => new GenPower.Admin.Models.Entities.CollectorArea { CollectorId = id, AreaId = areaId }));
        db.AuditLogs.Add(new() { Actor = ActorId, Action = "CollectorAreasSaved", EntityId = id,
            Detail = $"{areaIds.Length} assigned area(s).", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        TempData["Success"] = $"Service areas saved for {model.CollectorName}.";
        return RedirectToAction(nameof(Team));
    }

    private async Task<bool> CanAssignCollectorAsync(ApplicationUser? collector) =>
        collector?.ManagerId is not null && (scope.IsAdmin || collector.ManagerId == scope.ManagerId) &&
        await users.IsInRoleAsync(collector, "Collector") && !await users.IsInRoleAsync(collector, "Admin") &&
        !await users.IsInRoleAsync(collector, "Manager") && !await users.IsInRoleAsync(collector, "Staff");

    private async Task<CollectorAreasViewModel> CollectorAreaOptionsAsync(ApplicationUser collector, string[] selected, CancellationToken ct) =>
        new() { CollectorId = collector.Id, CollectorName = collector.DisplayName ?? collector.Email ?? "",
            AreaIds = selected, Areas = await db.Areas.AsNoTracking().Where(a => a.IsActive && a.ManagerId == collector.ManagerId)
                .OrderBy(a => a.Name).ToListAsync(ct) };
    [Authorize(Roles = "Admin,Manager"), HttpGet]
    public async Task<IActionResult> CreateStaff(CancellationToken ct)
    {
        var model = new StaffViewModel { ManagerId = scope.IsAdmin ? null : scope.ManagerId };
        await PopulateStaffAsync(model, ct);
        return View(model);
    }
    [Authorize(Roles = "Admin,Manager"), HttpPost]
    public async Task<IActionResult> CreateStaff(StaffViewModel model, CancellationToken ct)
    {
        await PopulateStaffAsync(model, ct);
        if (!scope.IsAdmin && model.Role is not ("Staff" or "Collector"))
            return Forbid();
        if (!scope.IsAdmin && !string.IsNullOrWhiteSpace(model.ManagerId) && model.ManagerId != scope.ManagerId)
            ModelState.AddModelError(nameof(model.ManagerId), "You can create team accounts only for your own Manager workspace.");
        if (model.Role == "Manager" && string.IsNullOrWhiteSpace(model.BusinessName))
            ModelState.AddModelError(nameof(model.BusinessName), "Enter the generator owner's business name.");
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
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(), Email = model.Email.Trim(), UserName = model.Email.Trim(), DisplayName = model.DisplayName.Trim(),
            BusinessName = model.Role == "Manager" ? model.BusinessName!.Trim() : null,
            ManagerId = model.Role is "Staff" or "Collector" ? manager : null
        };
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

    private async Task PopulateStaffAsync(StaffViewModel model, CancellationToken ct)
    {
        if (scope.IsAdmin)
            ViewBag.Managers = await OwnerOptions.ManagersAsync(db, ct);
        else if (scope.ManagerId is { } owner)
            model.AssignedBusinessName = await db.Users.AsNoTracking().Where(u => u.Id == owner)
                .Select(u => u.BusinessName ?? u.DisplayName ?? u.Email).SingleOrDefaultAsync(ct);
    }
}
