using GenPower.Client.Data;
using GenPower.Client.Integrations;
using GenPower.Client.Models;
using GenPower.Client.Models.Entities;
using GenPower.Client.Repositories;
using GenPower.Client.ViewModels;
using GenPower.Contracts;
using GenPower.Messaging.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace GenPower.Client.Services;

public sealed class ResidentService(ClientDbContext db, IClientRepository repo, IOutbox outbox, UserManager<ApplicationUser> users, IPaymentGateway gateway)
{
    public async Task<ApplicationUser> RegisterAsync(RegisterViewModel model, CancellationToken ct = default)
    {
        ValidateLocation(model.Latitude, model.Longitude);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = model.Email.Trim(), Email = model.Email.Trim() };
        var result = await users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
            throw new BusinessRuleException(string.Join(" ", result.Errors.Select(x => x.Description)));
        var role = await users.AddToRoleAsync(user, "Customer");
        if (!role.Succeeded)
            throw new BusinessRuleException("Customer role could not be assigned.");
        var profile = new CustomerProfile { Id = user.Id, FullName = model.FullName.Trim(), Phone = model.Phone.Trim(), Address = model.Address.Trim(), Latitude = Geography.Normalize(model.Latitude!.Value), Longitude = Geography.Normalize(model.Longitude!.Value), Version = 1 };
        db.CustomerProfiles.Add(profile);
        outbox.Add(new CustomerProfileUpdated(user.Id, profile.FullName, user.Email!, profile.Phone, profile.Address, profile.Version, profile.AreaId, profile.Latitude, profile.Longitude));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return user;
    }
    public async Task UpdateProfileAsync(string customerId, ProfileViewModel model, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var p = (await db.CustomerProfiles.FromSqlInterpolated($"SELECT * FROM customer_profiles WHERE Id={customerId} FOR UPDATE").ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessRuleException("Profile not found.");
        if (p.Version != model.Version)
            throw new BusinessRuleException("Your profile changed. Reload before saving.");
        var locked = await repo.LocationLockedAsync(customerId, ct);
        if (locked && (!Geography.SamePoint(p.Latitude, p.Longitude, model.Latitude, model.Longitude) || p.Address != model.Address.Trim()))
            throw new BusinessRuleException("Your service location is locked while a plan is active or awaiting approval.");
        if (!locked)
        {
            ValidateLocation(model.Latitude, model.Longitude);
            p.Latitude = Geography.Normalize(model.Latitude!.Value);
            p.Longitude = Geography.Normalize(model.Longitude!.Value);
        }
        p.FullName = model.FullName.Trim();
        p.Phone = model.Phone.Trim();
        p.Address = model.Address.Trim();
        p.Version++;
        var u = await users.FindByIdAsync(customerId) ?? throw new BusinessRuleException("Account not found.");
        outbox.Add(new CustomerProfileUpdated(p.Id, p.FullName, u.Email!, p.Phone, p.Address, p.Version, p.AreaId, p.Latitude, p.Longitude));
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task SaveDraftAsync(string customerId, RequestViewModel model, CancellationToken ct)
    {
        var s = await repo.SubscriptionAsync(customerId, ct);
        var plan = await db.PlanCopies.FindAsync([model.RequestedPlanId], ct);
        if (plan is null || !plan.IsActive)
            throw new BusinessRuleException("Select an active available plan.");
        var active = s?.Status == "Active";
        if (plan.BillingType != model.BillingType)
            throw new BusinessRuleException("Choose a plan matching your selected billing option.");
        if (active && plan.Id == s!.PlanId)
            throw new BusinessRuleException("Select a different available plan.");
        var generator = await EligibleGeneratorAsync(customerId, model.GeneratorId, plan, s, ct);
        var reason = model.Reason?.Trim() ?? "";

        if (reason.Length > 500)
            throw new BusinessRuleException("The message cannot exceed 500 characters.");
        var draft = model.Id is null ? new PlanChangeRequest { Id = Guid.NewGuid().ToString(), CustomerId = customerId, SubscriptionId = s?.Id, Action = active ? "Change" : "Subscribe", Status = "Draft", Version = 1 }
            : await repo.RequestAsync(model.Id, customerId, ct) ?? throw new BusinessRuleException("Request not found.");
        if (draft.SubscriptionId != s?.Id || draft.Action != (active ? "Change" : "Subscribe"))
            throw new BusinessRuleException("Your subscription changed. Delete this draft and start a new request.");
        if (draft.Status != "Draft")
            throw new BusinessRuleException("Only draft requests can be changed.");
        draft.GeneratorId = generator.Id;
        draft.RequestedPlanId = plan.Id;
        draft.Reason = reason.Length == 0 ? (active ? "Plan replacement request" : "Initial subscription request") : reason;
        if (model.Id is null)
            repo.AddRequest(draft);
        else
            draft.Version++;
        await repo.SaveAsync(ct);
    }
    public async Task SubmitAsync(string customerId, string id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.CustomerProfiles.FromSqlInterpolated($"SELECT * FROM customer_profiles WHERE Id={customerId} FOR UPDATE").ToListAsync(ct);
        var r = await repo.RequestAsync(id, customerId, ct) ?? throw new BusinessRuleException("Request not found.");
        if (r.Status != "Draft")
            throw new BusinessRuleException("This request has already been submitted.");
        var subscription = await repo.SubscriptionAsync(customerId, ct);
        if (r.SubscriptionId != subscription?.Id || r.Action != (subscription?.Status == "Active" ? "Change" : "Subscribe"))
            throw new BusinessRuleException("Your subscription changed. Delete this draft and start a new request.");
        var plan = await db.PlanCopies.FindAsync([r.RequestedPlanId], ct);
        if (plan is null || !plan.IsActive || (subscription?.Status == "Active" && plan.Id == subscription.PlanId))
            throw new BusinessRuleException("This plan is no longer available. Edit your draft and choose another plan.");
        await EligibleGeneratorAsync(customerId, r.GeneratorId, plan, subscription, ct);
        if (await db.PlanChangeRequests.AnyAsync(x => x.CustomerId == customerId && x.Status == "Submitted", ct))
            throw new BusinessRuleException("Please wait for the previous request's decision.");
        r.Status = "Submitted";
        r.SubmittedAt = DateTime.UtcNow;
        r.ActiveSubmissionKey = customerId;
        r.Version++;
        outbox.Add(new PlanChangeRequested(r.Id, customerId, r.SubscriptionId, r.RequestedPlanId, r.Reason, r.SubmittedAt.Value, r.Action, r.GeneratorId));
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }
    public async Task DeleteDraftAsync(string customerId, string id, CancellationToken ct)
    {
        var r = await repo.RequestAsync(id, customerId, ct) ?? throw new BusinessRuleException("Request not found.");
        if (r.Status != "Draft")
            throw new BusinessRuleException("Submitted requests cannot be deleted.");
        repo.RemoveRequest(r);
        await repo.SaveAsync(ct);
    }
    public async Task RequestCancellationAsync(string customerId, CancelPlanViewModel model, CancellationToken ct)
    {
        if (!model.Confirmed)
            throw new BusinessRuleException("Confirm that you want to cancel your active plan.");
        if (model.Reason?.Length > 500)
            throw new BusinessRuleException("The message cannot exceed 500 characters.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.CustomerProfiles.FromSqlInterpolated($"SELECT * FROM customer_profiles WHERE Id={customerId} FOR UPDATE").ToListAsync(ct);
        var subscription = await repo.SubscriptionAsync(customerId, ct);
        if (subscription?.Status != "Active" || subscription.Id != model.SubscriptionId || subscription.Version != model.Version)
            throw new BusinessRuleException("Your active plan changed. Reload My plan before cancelling.");
        if (await db.PlanChangeRequests.AnyAsync(r => r.CustomerId == customerId && r.Status == "Submitted", ct))
            throw new BusinessRuleException("A request is already awaiting Admin review. Wait for its decision first.");
        var request = new PlanChangeRequest
        {
            Id = Guid.NewGuid().ToString(),
            CustomerId = customerId,
            SubscriptionId = subscription.Id,
            GeneratorId = subscription.GeneratorId,
            RequestedPlanId = subscription.PlanId,
            Action = "Cancel",
            Reason = model.Reason?.Trim() ?? "",
            Status = "Submitted",
            SubmittedAt = DateTime.UtcNow,
            ActiveSubmissionKey = customerId,
            Version = 1
        };
        repo.AddRequest(request);
        outbox.Add(new PlanChangeRequested(request.Id, customerId, subscription.Id, request.RequestedPlanId, request.Reason, request.SubmittedAt.Value, "Cancel", subscription.GeneratorId));
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static void ValidateLocation(double? latitude, double? longitude)
    {
        if (!Geography.ValidPoint(latitude, longitude))
            throw new BusinessRuleException("Choose your service location on the map.");
    }
    private async Task<GeneratorCopy> EligibleGeneratorAsync(string customerId, string? id, PlanCopy plan, SubscriptionCopy? subscription, CancellationToken ct)
    {
        var profile = await repo.ProfileAsync(customerId, ct) ?? throw new BusinessRuleException("Profile not found.");
        var generator = (await repo.GeneratorsAsync(profile.Latitude, profile.Longitude, ct)).SingleOrDefault(g => g.Id == id)
            ?? throw new BusinessRuleException("Choose an active generator covering your map location.");
        if (subscription?.Status == "Active" && generator.Id != subscription.GeneratorId)
            throw new BusinessRuleException("A replacement uses your current generator. Cancel the connection before applying to another generator.");
        if (generator.ManagerId is null || plan.ManagerId != generator.ManagerId)
            throw new BusinessRuleException("Choose a plan offered by this generator's owner.");
        return generator;
    }
    public async Task<PaymentAttempt> PayAsync(string customerId, CheckoutViewModel model, CancellationToken ct)
    {
        if (!Guid.TryParse(model.AttemptId, out _))
            throw new BusinessRuleException("Invalid payment attempt.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var invoice = (await db.InvoiceCopies.FromSqlInterpolated($"SELECT * FROM invoice_copies WHERE Id={model.InvoiceId} AND CustomerId={customerId} FOR UPDATE")
            .AsNoTracking().ToListAsync(ct)).SingleOrDefault() ?? throw new BusinessRuleException("Invoice not found.");
        var existing = await db.PaymentAttempts.FindAsync([model.AttemptId], ct);
        if (existing is not null)
        {
            if (existing.CustomerId != customerId || existing.InvoiceId != model.InvoiceId)
                throw new BusinessRuleException("Payment attempt does not belong to this invoice.");
            return existing;
        }
        var paid = await db.PaymentAttempts.SingleOrDefaultAsync(x => x.SuccessfulInvoiceId == invoice.Id, ct);
        if (paid is not null)
            return paid;
        if (invoice.Status == "Paid" || invoice.Total - invoice.PaidAmount <= 0)
            throw new BusinessRuleException("This invoice is already paid.");
        var amount = invoice.Total - invoice.PaidAmount;
        var result = await gateway.PayAsync(model.AttemptId, amount, invoice.Currency, model.Outcome, ct);
        var payment = new PaymentAttempt
        {
            Id = model.AttemptId,
            InvoiceId = invoice.Id,
            CustomerId = customerId,
            TransactionId = result.TransactionId,
            Amount = amount,
            Currency = invoice.Currency,
            Outcome = result.Outcome,
            SuccessfulInvoiceId = result.Outcome == "Succeeded" ? invoice.Id : null,
            CreatedAt = DateTime.UtcNow
        };
        repo.AddPayment(payment);
        outbox.Add(new PaymentResultRecorded(payment.Id, payment.TransactionId, payment.InvoiceId, customerId, payment.Amount, payment.Currency, payment.Outcome, payment.CreatedAt));
        await repo.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return payment;
    }
}
