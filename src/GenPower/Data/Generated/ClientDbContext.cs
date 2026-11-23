// Generated from database scripts. Regenerate using scripts/Scaffold.ps1.
using System;
using System.Collections.Generic;
using GenPower.Client.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Client.Data;

public partial class ClientDbContext : Microsoft.AspNetCore.Identity.EntityFrameworkCore.IdentityDbContext<GenPower.Client.Models.ApplicationUser, GenPower.Client.Models.ResidentRole, string>
{
    public ClientDbContext(DbContextOptions<ClientDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<CardCheckout> CardCheckouts { get; set; }

    public virtual DbSet<AreaCopy> AreaCopies
    {
        get; set;
    }
    public virtual DbSet<GeneratorCopy> GeneratorCopies
    {
        get; set;
    }
    public virtual DbSet<GeneratorAreaCopy> GeneratorAreaCopies
    {
        get; set;
    }

    public virtual DbSet<CatalogueState> CatalogueStates
    {
        get; set;
    }

    public virtual DbSet<CustomerProfile> CustomerProfiles
    {
        get; set;
    }

    public virtual DbSet<InvoiceCopy> InvoiceCopies
    {
        get; set;
    }

    public virtual DbSet<MessageLog> MessageLogs
    {
        get; set;
    }

    public virtual DbSet<MeterReadingCopy> MeterReadingCopies
    {
        get; set;
    }

    public virtual DbSet<OutboxMessage> OutboxMessages
    {
        get; set;
    }

    public virtual DbSet<PaymentAttempt> PaymentAttempts
    {
        get; set;
    }

    public virtual DbSet<PlanChangeRequest> PlanChangeRequests
    {
        get; set;
    }

    public virtual DbSet<PlanCopy> PlanCopies
    {
        get; set;
    }

    public virtual DbSet<ProcessedMessage> ProcessedMessages
    {
        get; set;
    }

    public virtual DbSet<SubscriptionCopy> SubscriptionCopies
    {
        get; set;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CatalogueState>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("resident_catalogue_states");
        });

        modelBuilder.Entity<CustomerProfile>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("customer_profiles");

            entity.Property(e => e.Address).HasMaxLength(400);
            entity.Property(e => e.FullName).HasMaxLength(120);
            entity.Property(e => e.Phone).HasMaxLength(30);
        });

        modelBuilder.Entity<InvoiceCopy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("invoice_copies");

            entity.HasIndex(e => e.CustomerId, "IX_InvoiceCopies_Customer");
            entity.HasIndex(e => new { e.CustomerId, e.Period }, "UX_InvoiceCopies_CustomerPeriod").IsUnique();

            entity.HasIndex(e => new { e.SubscriptionId, e.Period }, "UX_InvoiceCopies_Period").IsUnique();

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.BillingType).HasMaxLength(16);
            entity.Property(e => e.Consumption).HasPrecision(14, 3);
            entity.Property(e => e.Currency).HasMaxLength(3);
            entity.Property(e => e.CurrentReading).HasPrecision(14, 3);
            entity.Property(e => e.DueDate).HasMaxLength(6);
            entity.Property(e => e.FixedAmount).HasPrecision(12);
            entity.Property(e => e.IssuedAt).HasMaxLength(6);
            entity.Property(e => e.MeterId).HasMaxLength(36);
            entity.Property(e => e.MeterNumber).HasMaxLength(80);
            entity.Property(e => e.PaidAmount).HasPrecision(14);
            entity.Property(e => e.Period).HasMaxLength(7);
            entity.Property(e => e.PlanName).HasMaxLength(100);
            entity.Property(e => e.PreviousReading).HasPrecision(14, 3);
            entity.Property(e => e.Status).HasMaxLength(20);
            entity.Property(e => e.SubscriptionId).HasMaxLength(36);
            entity.Property(e => e.Total).HasPrecision(14);
            entity.Property(e => e.UnitPrice).HasPrecision(12, 4);
        });

        modelBuilder.Entity<MessageLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("resident_message_logs");

            entity.HasIndex(e => e.MessageId, "IX_MessageLog_Message");

            entity.Property(e => e.CreatedAt).HasMaxLength(6);
            entity.Property(e => e.Detail).HasMaxLength(1000);
            entity.Property(e => e.Direction).HasMaxLength(20);
            entity.Property(e => e.MessageId).HasMaxLength(36);
            entity.Property(e => e.MessageType).HasMaxLength(80);
            entity.Property(e => e.Status).HasMaxLength(30);
        });

        modelBuilder.Entity<MeterReadingCopy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("meter_reading_copies");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.CustomerId).HasMaxLength(255);
            entity.Property(e => e.MeterId).HasMaxLength(36);
            entity.Property(e => e.MeterNumber).HasMaxLength(80);
            entity.Property(e => e.Period).HasMaxLength(7);
            entity.Property(e => e.PreviousValue).HasPrecision(14, 3);
            entity.Property(e => e.RecordedAt).HasMaxLength(6);
            entity.Property(e => e.SubscriptionId).HasMaxLength(36);
            entity.Property(e => e.Value).HasPrecision(14, 3);
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("genpower_local_outbox");

            entity.HasIndex(e => new { e.PublishedAt, e.CreatedAt }, "IX_Outbox_Pending");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.CreatedAt).HasMaxLength(6);
            entity.Property(e => e.LastError).HasMaxLength(1000);
            entity.Property(e => e.MessageType).HasMaxLength(80);
            entity.Property(e => e.PublishedAt).HasMaxLength(6);
            entity.Property(e => e.RoutingKey).HasMaxLength(100);
        });

        modelBuilder.Entity<PaymentAttempt>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("payment_attempts");

            entity.HasIndex(e => e.CustomerId, "IX_Payment_Customer");

            entity.HasIndex(e => e.SuccessfulInvoiceId, "SuccessfulInvoiceId").IsUnique();

            entity.HasIndex(e => e.TransactionId, "TransactionId").IsUnique();

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Amount).HasPrecision(14);
            entity.Property(e => e.CreatedAt).HasMaxLength(6);
            entity.Property(e => e.Currency).HasMaxLength(3);
            entity.Property(e => e.InvoiceId).HasMaxLength(36);
            entity.Property(e => e.Outcome).HasMaxLength(20);
            entity.Property(e => e.SuccessfulInvoiceId).HasMaxLength(36);
            entity.Property(e => e.TransactionId).HasMaxLength(80);
        });

        modelBuilder.Entity<PlanChangeRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("resident_plan_requests");
            entity.Property(e => e.Action).HasMaxLength(16).HasDefaultValue("Change");

            entity.HasIndex(e => e.ActiveSubmissionKey, "ActiveSubmissionKey").IsUnique();

            entity.HasIndex(e => e.CustomerId, "IX_Request_Customer");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.ActiveSubmissionKey).HasMaxLength(36);
            entity.Property(e => e.DecidedAt).HasMaxLength(6);
            entity.Property(e => e.DecisionReason).HasMaxLength(500);
            entity.Property(e => e.Reason).HasMaxLength(500);
            entity.Property(e => e.RequestedPlanId).HasMaxLength(36);
            entity.Property(e => e.Status).HasMaxLength(20);
            entity.Property(e => e.SubmittedAt).HasMaxLength(6);
            entity.Property(e => e.SubscriptionId).HasMaxLength(36);
        });

        modelBuilder.Entity<PlanCopy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("plan_copies");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.BillingType).HasMaxLength(16);
            entity.Property(e => e.FixedMonthlyAmount).HasPrecision(12);
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.PricePerKwh).HasPrecision(12, 4);
        });

        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("genpower_local_processed");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.MessageType).HasMaxLength(80);
            entity.Property(e => e.ProcessedAt).HasMaxLength(6);
        });

        modelBuilder.Entity<SubscriptionCopy>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("subscription_copies");

            entity.HasIndex(e => e.CustomerId, "CustomerId").IsUnique();

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.BillingType).HasMaxLength(16);
            entity.Property(e => e.FixedMonthlyAmount).HasPrecision(12);
            entity.Property(e => e.GeneratorId).HasMaxLength(36);
            entity.Property(e => e.GeneratorName).HasMaxLength(100);
            entity.Property(e => e.MeterId).HasMaxLength(36);
            entity.Property(e => e.MeterNumber).HasMaxLength(80);
            entity.Property(e => e.PlanId).HasMaxLength(36);
            entity.Property(e => e.PlanName).HasMaxLength(100);
            entity.Property(e => e.PricePerKwh).HasPrecision(12, 4);
            entity.Property(e => e.Status).HasMaxLength(20);
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
