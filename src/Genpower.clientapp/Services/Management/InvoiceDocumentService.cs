using GenPower.Admin.Data;
using GenPower.Admin.Models.Entities;
using GenPower.Documents;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Admin.Services;

public sealed class InvoiceDocumentService(AdminDbContext db)
{
    // Only called after the controller has retrieved an invoice within the caller's scope.
    public async Task<InvoiceDocument> CreateAsync(Invoice invoice, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().SingleOrDefaultAsync(c => c.Id == invoice.CustomerId, ct);
        var generator = await db.Generators.AsNoTracking().SingleOrDefaultAsync(g => g.Id == invoice.GeneratorId, ct);
        return new InvoiceDocument
        {
            Id = invoice.Id, Period = invoice.Period,
            CustomerName = invoice.CustomerName ?? customer?.FullName ?? "Resident",
            Address = customer?.Address, Phone = customer?.Phone,
            GeneratorName = generator?.Name, GeneratorLocation = generator?.Location, ManagerName = null,
            PlanName = invoice.PlanName, BillingType = invoice.BillingType, Amps = invoice.Amps,
            MeterNumber = invoice.MeterNumber, PreviousReading = invoice.PreviousReading,
            CurrentReading = invoice.CurrentReading, Consumption = invoice.Consumption,
            UnitPrice = invoice.UnitPrice, FixedAmount = invoice.FixedAmount, Maintenance = invoice.Maintenance,
            Total = invoice.Total, PaidAmount = invoice.PaidAmount, Currency = invoice.Currency,
            Status = invoice.Status, IssuedAt = invoice.IssuedAt, DueDate = invoice.DueDate
        };
    }
}
