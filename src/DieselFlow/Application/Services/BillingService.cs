using DieselManagement.Application.Abstractions;
using DieselManagement.Domain;
using DieselManagement.Domain.Entities;
using GenPower.Contracts;
namespace DieselManagement.Application.Services;
public sealed class BillingService(IDieselRepository r,IDieselEvents events)
{
    public const string StripeMethod = "Stripe test card";

    public async Task CreateInvoiceAsync(DieselOrder o,Delivery d,CancellationToken ct)
    {
        if(await r.AnyAsync(r.Query<Invoice>().Where(i=>i.DeliveryId==d.Id),ct))return;
        var fee=o.DeliveryFeeInvoiced?0:o.DeliveryFee;o.DeliveryFeeInvoiced=true;
        var i=new Invoice{Number=await r.NumberAsync("INV","DF-",ct),OrderId=o.Id,DeliveryId=d.Id,CustomerId=o.CustomerId,CustomerName=o.CustomerName,DeliveryAddress=o.DeliveryAddress,QuantityLitres=d.DeliveredLitres,PricePerLitre=o.PricePerLitre,DeliveryFee=fee,Total=Quantities.Total(d.DeliveredLitres,o.PricePerLitre,fee),UsdToLbp=o.UsdToLbp,DueAt=DateTime.UtcNow.AddDays(15)};
        r.Add(i);Publish(o,i);events.Notify("Invoice issued",i.Number,o.Id,customerId:o.CustomerId);
    }
    public Task<string> PayAsync(Actor a,string invoiceId,decimal amount,string method,string outcome,string attempt,string note,CancellationToken ct=default)
    {
        if(method is not ("Cash" or "Simulation" or "GenPower simulation"))throw new RuleException("Choose a valid payment method.");
        if(method=="Cash")a.Require(Roles.Admin,Roles.Manager);else if(!a.IsOperator&&a.Role!=Roles.Customer)throw new RuleException("You cannot record payments.");
        return RecordPaymentAsync(a,invoiceId,amount,method,outcome,attempt,note,ct);
    }

    private async Task<string> RecordPaymentAsync(Actor a,string invoiceId,decimal amount,string method,string outcome,string attempt,string note,CancellationToken ct)
    {
        if(outcome is not ("Success" or "Failed" or "Pending"))throw new RuleException("Choose a valid simulated result.");if(method=="Cash")outcome="Success";
        if(amount<=0||decimal.Round(amount,2)!=amount)throw new RuleException("Enter a positive amount with at most two decimal places.");if(!Guid.TryParse(attempt,out _))throw new RuleException("Invalid payment attempt. Refresh the invoice and try again.");
        await using var tx=await r.BeginAsync(ct);var i=await r.LockAsync<Invoice>(invoiceId,ct);Access.Customer(a,i.CustomerId);
        var previous=await r.FirstAsync(r.Query<Payment>().Where(p=>p.AttemptId==attempt),ct);if(previous is not null){if(previous.InvoiceId!=i.Id||previous.Amount!=amount||previous.Method!=method)throw new RuleException("This payment attempt belongs to another transaction.");return previous.Id;}
        if(amount>i.BalanceDue)throw new RuleException("Payment exceeds the outstanding balance. Refresh the invoice.");
        var pending=await r.ListAsync(r.Query<Payment>().Where(p=>p.InvoiceId==i.Id&&p.Kind=="Payment"&&p.Outcome=="Pending"),ct);if(amount+pending.Sum(p=>p.Amount)>i.BalanceDue)throw new RuleException("Pending payments already cover part of this balance. Confirm or fail those payments first.");
        var p=new Payment{InvoiceId=i.Id,OrderId=i.OrderId,CustomerId=i.CustomerId,AttemptId=attempt,Amount=amount,Method=method,Outcome=outcome,EmployeeId=a.Id,Note=note??""};if(p.Note.Length>500)throw new RuleException("Payment note is too long.");r.Add(p);if(outcome=="Success")i.PaidAmount+=amount;
        Status(i);await r.SaveAsync(ct);var o=await r.FindAsync<DieselOrder>(i.OrderId,ct)??throw new RuleException("Order not found.");Publish(o,i);Confirm(o,p,"Payment recorded");events.Audit(a.Id,"Payment "+outcome,p.Id,$"USD {amount}");await r.SaveAsync(ct);await tx.CommitAsync(ct);return p.Id;
    }
    public Task ConfirmAsync(Actor a,string id,string outcome,CancellationToken ct=default) =>
        SettlePaymentAsync(a,id,outcome,false,ct);

    private async Task SettlePaymentAsync(Actor a,string id,string outcome,bool verifiedStripe,CancellationToken ct)
    {
        a.Require(Roles.Admin,Roles.Manager,Roles.Customer);if(outcome is not ("Success" or "Failed"))throw new RuleException("Choose successful or failed.");
        var snapshot=await r.FirstAsync(r.Query<Payment>().Where(p=>p.Id==id),ct)??throw new RuleException("Payment not found.");await using var tx=await r.BeginAsync(ct);var i=await r.LockAsync<Invoice>(snapshot.InvoiceId,ct);Access.Customer(a,i.CustomerId);var p=await r.LockAsync<Payment>(id,ct);
        if((p.Method==StripeMethod)!=verifiedStripe)throw new RuleException("Only a verified Stripe result can confirm this card payment.");
        if(p.Outcome!="Pending")throw new RuleException("This payment has already been confirmed.");if(outcome=="Success"&&p.Amount>i.BalanceDue)throw new RuleException("The payment exceeds the current balance.");
        if (verifiedStripe)
            p.Note = outcome == "Success" ? "Stripe test payment verified in GenPower." : "Stripe checkout closed without a payment.";
        p.Outcome=outcome;if(outcome=="Success")i.PaidAmount+=p.Amount;Status(i);await r.SaveAsync(ct);var o=await r.FindAsync<DieselOrder>(i.OrderId,ct)??throw new RuleException("Order not found.");Publish(o,i);Confirm(o,p,"Pending payment resolved");events.Audit(a.Id,"Payment confirmed",p.Id,outcome);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }

    internal async Task<Payment> ReserveStripeAsync(Actor actor, string invoiceId, CancellationToken ct)
    {
        await using var tx = await r.BeginAsync(ct);
        var invoice = await r.LockAsync<Invoice>(invoiceId, ct);
        Access.Customer(actor, invoice.CustomerId);
        var order = await r.FindAsync<DieselOrder>(invoice.OrderId, ct) ?? throw new RuleException("Order not found.");
        if (order.Source != "Direct")
            throw new RuleException("Stripe checkout is available for direct DieselFlow orders.");

        var pending = await r.ListAsync(r.Query<Payment>()
            .Where(p => p.InvoiceId == invoiceId && p.Kind == "Payment" && p.Outcome == "Pending"), ct);
        var existing = pending.SingleOrDefault(p => p.Method == StripeMethod);
        if (existing is not null)
            return existing;
        if (pending.Count > 0)
            throw new RuleException("Resolve the pending payment attempts before starting card checkout.");
        StripeCheckoutRequest.UsdCents(invoice.BalanceDue);
        var payment = new Payment
        {
            InvoiceId = invoice.Id,
            OrderId = invoice.OrderId,
            CustomerId = invoice.CustomerId,
            AttemptId = Guid.NewGuid().ToString(),
            Amount = invoice.BalanceDue,
            Method = StripeMethod,
            EmployeeId = actor.Id
        };
        r.Add(payment);
        await r.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return payment;
    }

    internal async Task<string> FinishStripeAsync(Payment snapshot, string? paymentIntent, CancellationToken ct)
    {
        await using var tx = await r.BeginAsync(ct);
        var invoice = await r.LockAsync<Invoice>(snapshot.InvoiceId, ct);
        var payment = await r.LockAsync<Payment>(snapshot.Id, ct);
        if (payment.Method != StripeMethod || payment.Kind != "Payment" || payment.InvoiceId != invoice.Id)
            throw new RuleException("Card payment attempt not found.");
        if (payment.Outcome != "Pending")
            return payment.Outcome;

        var paid = paymentIntent is not null;
        if (paid && payment.Amount > invoice.BalanceDue)
            throw new RuleException("The invoice balance changed. Review the Stripe payment before accepting another payment.");
        payment.Outcome = paid ? "Success" : "Failed";
        payment.Note = paid ? $"Stripe test payment {paymentIntent}" : "Stripe checkout closed without payment.";
        if (paid)
            invoice.PaidAmount += payment.Amount;
        Status(invoice);
        await r.SaveAsync(ct);
        var order = await r.FindAsync<DieselOrder>(invoice.OrderId, ct) ?? throw new RuleException("Order not found.");
        Publish(order, invoice);
        Confirm(order, payment, "Stripe checkout resolved");
        events.Audit("Stripe", "Stripe checkout " + payment.Outcome, payment.Id, payment.Note);
        await r.SaveAsync(ct);
        await tx.CommitAsync(ct);
        return payment.Outcome;
    }

    public async Task RefundAsync(Actor a,string invoiceId,decimal amount,string reason,string attempt,CancellationToken ct=default)
    {
        a.Require(Roles.Admin,Roles.Manager);reason=Access.Text(reason,"Refund reason",500);if(amount<=0||decimal.Round(amount,2)!=amount||!Guid.TryParse(attempt,out _))throw new RuleException("Enter a valid refund amount.");
        await using var tx=await r.BeginAsync(ct);var i=await r.LockAsync<Invoice>(invoiceId,ct);if(await r.AnyAsync(r.Query<Payment>().Where(p=>p.AttemptId==attempt),ct))throw new RuleException("This refund has already been recorded.");
        if(amount>i.PaidAmount)throw new RuleException("Refund cannot exceed the net amount paid.");
        var cardPayments=await r.ListAsync(r.Query<Payment>().Where(p=>p.InvoiceId==i.Id&&p.Method==StripeMethod&&p.Outcome=="Success"),ct);
        if(amount>i.PaidAmount-cardPayments.Sum(p=>p.Amount))throw new RuleException("This form can only refund cash or simulated payments. Stripe refunds are unavailable in DieselFlow.");
        i.PaidAmount-=amount;i.CreditedAmount+=amount;
        var p=new Payment{InvoiceId=i.Id,OrderId=i.OrderId,CustomerId=i.CustomerId,AttemptId=attempt,Amount=amount,Method="Refund",Outcome="Success",Kind="Refund",EmployeeId=a.Id,Note=reason};r.Add(p);Status(i);await r.SaveAsync(ct);
        var o=await r.FindAsync<DieselOrder>(i.OrderId,ct)??throw new RuleException("Order not found.");Publish(o,i);events.Audit(a.Id,"Refund recorded",p.Id,reason);events.Notify("Refund recorded",i.Number,o.Id,customerId:i.CustomerId);await r.SaveAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task ExternalPaymentAsync(DieselPaymentRecorded m,OrderService orders,CancellationToken ct)
    {
        var o=await orders.ExternalOrder(m.OrderId,m.GeneratorOwnerId,ct);var i=await r.FirstAsync(r.Query<Invoice>().Where(i=>i.Id==m.InvoiceId&&i.OrderId==o.Id),ct);
        if(i is null)throw new RuleException("Invoice not found for this order.");
        try{var actor=new Actor("GenPower",Roles.Customer,CustomerId:o.CustomerId);var previous=await r.FirstAsync(r.Query<Payment>().Where(p=>p.AttemptId==m.PaymentId&&p.InvoiceId==i.Id),ct);
            if(previous is not null&&previous.Amount!=m.Amount)throw new RuleException("Payment amount does not match the original attempt.");
            if (m.PaymentMethod == StripeMethod)
            {
                if (previous is not null && previous.Method != StripeMethod)
                    throw new RuleException("This attempt belongs to a different payment method.");
                if (previous is null)
                {
                    if (m.Outcome != "Pending")
                        throw new RuleException("Reserve the invoice balance before opening Stripe Checkout.");
                    await RecordPaymentAsync(actor,i.Id,m.Amount,StripeMethod,"Pending",m.PaymentId,"Stripe checkout started in GenPower.",ct);
                }
                else if (previous.Outcome == "Pending" && m.Outcome is "Success" or "Failed")
                    await SettlePaymentAsync(actor,previous.Id,m.Outcome,true,ct);
                else
                    Confirm(o,previous,"Existing Stripe payment");
                return;
            }
            if(previous?.Outcome=="Pending"&&m.Outcome is "Success" or "Failed")await ConfirmAsync(actor,previous.Id,m.Outcome,ct);
            else if(previous is not null)Confirm(o,previous,"Existing recorded result");
            else await PayAsync(actor,i.Id,m.Amount,"GenPower simulation",m.Outcome,m.PaymentId,"GenPower simulated payment",ct);}
        catch(RuleException e){events.Publish(new DieselPaymentConfirmed(m.OrderId,m.GeneratorOwnerId,m.PaymentId,m.InvoiceId,m.Amount,"Failed",e.Message,DateTime.UtcNow));}
    }
    public void Publish(DieselOrder o,Invoice i){if(OrderService.External(o))events.Publish(new DieselInvoiceUpdated(o.ExternalOrderId!,o.ExternalOwnerId!,i.Id,i.Number,i.DeliveryId,i.QuantityLitres,i.PricePerLitre,i.DeliveryFee,i.Total,i.PaidAmount,i.CreditedAmount,i.Status,i.CreatedAt,i.DueAt,i.Version,i.UsdToLbp));}
    private void Confirm(DieselOrder o,Payment p,string reason){if(OrderService.External(o))events.Publish(new DieselPaymentConfirmed(o.ExternalOrderId!,o.ExternalOwnerId!,p.AttemptId,p.InvoiceId,p.Amount,p.Outcome,reason,DateTime.UtcNow));events.Notify("Payment "+p.Outcome.ToLowerInvariant(),$"USD {p.Amount:N2}",o.Id,customerId:p.CustomerId);}
    public static void Status(Invoice i)=>i.Status=i.CreditedAmount==i.Total?"Refunded":i.BalanceDue==0?"Paid":i.PaidAmount>0?"Partially Paid":"Unpaid";
}
