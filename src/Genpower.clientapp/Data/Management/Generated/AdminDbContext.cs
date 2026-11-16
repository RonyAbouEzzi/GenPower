// Generated from database scripts. Regenerate using scripts/Scaffold.ps1.
using System;
using System.Collections.Generic;
using GenPower.Admin.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace GenPower.Admin.Data;

public partial class AdminDbContext : Microsoft.AspNetCore.Identity.EntityFrameworkCore.IdentityDbContext<GenPower.Admin.Models.ApplicationUser, GenPower.Admin.Models.ManagementRole, string>
{
    public AdminDbContext(DbContextOptions<AdminDbContext> options, GenPower.Admin.Security.ManagerScope? managerScope = null)
        : base(options)
    {
        _managerScope = managerScope;
    }

    public virtual DbSet<Area> Areas
    {
        get; set;
    }
    public virtual DbSet<GeneratorCoverage> GeneratorCoverages
    {
        get; set;
    }

    public virtual DbSet<AuditLog> AuditLogs
    {
        get; set;
    }

    public virtual DbSet<CatalogueState> CatalogueStates
    {
        get; set;
    }

    public virtual DbSet<Customer> Customers
    {
        get; set;
    }

    public virtual DbSet<Generator> Generators
    {
        get; set;
    }

    public virtual DbSet<PlanMonthlyPrice> PlanMonthlyPrices
    {
        get; set;
    }

    public virtual DbSet<Invoice> Invoices
    {
        get; set;
    }

    public virtual DbSet<MessageLog> MessageLogs
    {
        get; set;
    }

    public virtual DbSet<Meter> Meters
    {
        get; set;
    }

    public virtual DbSet<MeterReading> MeterReadings
    {
        get; set;
    }

    public virtual DbSet<OutboxMessage> OutboxMessages
    {
        get; set;
    }

    public virtual DbSet<PaymentLedger> PaymentLedgers
    {
        get; set;
    }

    public virtual DbSet<Plan> Plans
    {
        get; set;
    }

    public virtual DbSet<PlanChangeRequest> PlanChangeRequests
    {
        get; set;
    }

    public virtual DbSet<ProcessedMessage> ProcessedMessages
    {
        get; set;
    }

    public virtual DbSet<Subscription> Subscriptions
    {
        get; set;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("audit_logs");

            entity.Property(e => e.Action).HasMaxLength(80);
            entity.Property(e => e.Actor).HasMaxLength(255);
            entity.Property(e => e.CreatedAt).HasMaxLength(6);
            entity.Property(e => e.Detail).HasMaxLength(1000);
            entity.Property(e => e.EntityId).HasMaxLength(255);
        });

        modelBuilder.Entity<CatalogueState>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("catalogue_states");
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("customers");

            entity.Property(e => e.Address).HasMaxLength(400);
            entity.Property(e => e.Email).HasMaxLength(256);
            entity.Property(e => e.FullName).HasMaxLength(120);
            entity.Property(e => e.Phone).HasMaxLength(30);
        });

        modelBuilder.Entity<Generator>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("generators");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.Location).HasMaxLength(200);
            entity.Property(e => e.Name).HasMaxLength(100);
        });

        modelBuilder.Entity<PlanMonthlyPrice>(entity =>
        {
            entity.ToTable("plan_monthly_prices");
            entity.HasKey(e => new { e.PlanId, e.Period });
            entity.Property(e => e.PlanId).HasMaxLength(36);
            entity.Property(e => e.Period).HasMaxLength(7);
            entity.Property(e => e.BillingType).HasMaxLength(16);
            entity.Property(e => e.PricePerKwh).HasPrecision(12, 4);
            entity.Property(e => e.FixedMonthlyAmount).HasPrecision(12, 2);
            entity.HasOne(e => e.Plan).WithMany().HasForeignKey(e => e.PlanId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Invoice>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("invoices");
            entity.Property(e => e.GeneratorId).HasMaxLength(36);

            entity.HasIndex(e => e.CustomerId, "IX_Invoices_Customer");
            entity.HasIndex(e => new { e.CustomerId, e.Period }, "UX_Invoices_CustomerPeriod").IsUnique();

            entity.HasIndex(e => new { e.SubscriptionId, e.Period }, "UX_Invoices_Period").IsUnique();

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

            entity.ToTable("management_message_logs");

            entity.HasIndex(e => e.MessageId, "IX_MessageLog_Message");

            entity.Property(e => e.CreatedAt).HasMaxLength(6);
            entity.Property(e => e.Detail).HasMaxLength(1000);
            entity.Property(e => e.Direction).HasMaxLength(20);
            entity.Property(e => e.MessageId).HasMaxLength(36);
            entity.Property(e => e.MessageType).HasMaxLength(80);
            entity.Property(e => e.Status).HasMaxLength(30);
        });

        modelBuilder.Entity<Meter>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("meters");

            entity.HasIndex(e => e.MeterNumber, "MeterNumber").IsUnique();

            entity.HasIndex(e => e.SubscriptionId, "SubscriptionId").IsUnique();

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.InitialReading).HasPrecision(14, 3);
            entity.Property(e => e.LastReading).HasPrecision(14, 3);
            entity.Property(e => e.LastReadingPeriod).HasMaxLength(7);
            entity.Property(e => e.MeterNumber).HasMaxLength(80);
            entity.Property(e => e.SubscriptionId).HasMaxLength(36);

            entity.HasOne(d => d.Subscription).WithOne(p => p.Meter)
                .HasForeignKey<Meter>(d => d.SubscriptionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("meters_ibfk_1");
        });

        modelBuilder.Entity<MeterReading>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("meter_readings");

            entity.HasIndex(e => e.SubscriptionId, "SubscriptionId");

            entity.HasIndex(e => new { e.MeterId, e.Period }, "UX_Reading_Period").IsUnique();

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.CreatedAt).HasMaxLength(6);
            entity.Property(e => e.CreatedBy).HasMaxLength(255);
            entity.Property(e => e.CustomerId).HasMaxLength(255);
            entity.Property(e => e.MeterId).HasMaxLength(36);
            entity.Property(e => e.OcrConfidence).HasPrecision(5, 4);
            entity.Property(e => e.OcrStatus).HasMaxLength(300);
            entity.Property(e => e.OcrSuggestedValue).HasPrecision(14, 3);
            entity.Property(e => e.Period).HasMaxLength(7);
            entity.Property(e => e.PhotoFileName).HasMaxLength(200);
            entity.Property(e => e.PreviousValue).HasPrecision(14, 3);
            entity.Property(e => e.Status).HasMaxLength(20);
            entity.Property(e => e.SubscriptionId).HasMaxLength(36);
            entity.Property(e => e.Value).HasPrecision(14, 3);

            entity.HasOne(d => d.Meter).WithMany(p => p.MeterReadings)
                .HasForeignKey(d => d.MeterId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("meter_readings_ibfk_1");

            entity.HasOne(d => d.Subscription).WithMany(p => p.MeterReadings)
                .HasForeignKey(d => d.SubscriptionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("meter_readings_ibfk_2");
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

        modelBuilder.Entity<PaymentLedger>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("payment_ledger");

            entity.HasIndex(e => e.InvoiceId, "InvoiceId");

            entity.HasIndex(e => e.PaymentAttemptId, "PaymentAttemptId").IsUnique();

            entity.Property(e => e.Id).HasMaxLength(80);
            entity.Property(e => e.Amount).HasPrecision(14);
            entity.Property(e => e.Currency).HasMaxLength(3);
            entity.Property(e => e.CustomerId).HasMaxLength(255);
            entity.Property(e => e.InvoiceId).HasMaxLength(36);
            entity.Property(e => e.OccurredAt).HasMaxLength(6);
            entity.Property(e => e.Outcome).HasMaxLength(20);
            entity.Property(e => e.PaymentAttemptId).HasMaxLength(36);

            entity.HasOne(d => d.Invoice).WithMany(p => p.PaymentLedgers)
                .HasForeignKey(d => d.InvoiceId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("payment_ledger_ibfk_1");
        });

        modelBuilder.Entity<Plan>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("plans");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.BillingType).HasMaxLength(16);
            entity.Property(e => e.FixedMonthlyAmount).HasPrecision(12);
            entity.Property(e => e.Name).HasMaxLength(100);
            entity.Property(e => e.PricePerKwh).HasPrecision(12, 4);
        });

        modelBuilder.Entity<PlanChangeRequest>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("plan_change_requests");
            entity.Property(e => e.Action).HasMaxLength(16).HasDefaultValue("Change");

            entity.HasIndex(e => e.SubscriptionId, "SubscriptionId");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.CustomerId).HasMaxLength(255);
            entity.Property(e => e.DecidedAt).HasMaxLength(6);
            entity.Property(e => e.DecisionReason).HasMaxLength(500);
            entity.Property(e => e.Reason).HasMaxLength(500);
            entity.Property(e => e.RequestedPlanId).HasMaxLength(36);
            entity.Property(e => e.Status).HasMaxLength(20);
            entity.Property(e => e.SubmittedAt).HasMaxLength(6);
            entity.Property(e => e.SubscriptionId).HasMaxLength(36);

            entity.HasOne(d => d.Subscription).WithMany(p => p.PlanChangeRequests)
                .HasForeignKey(d => d.SubscriptionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("plan_change_requests_ibfk_1");
        });

        modelBuilder.Entity<ProcessedMessage>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("genpower_local_processed");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.MessageType).HasMaxLength(80);
            entity.Property(e => e.ProcessedAt).HasMaxLength(6);
        });

        modelBuilder.Entity<Subscription>(entity =>
        {
            entity.HasKey(e => e.Id).HasName("PRIMARY");

            entity.ToTable("subscriptions");

            entity.HasIndex(e => e.CustomerId, "CustomerId").IsUnique();

            entity.HasIndex(e => e.GeneratorId, "GeneratorId");

            entity.HasIndex(e => e.PlanId, "PlanId");

            entity.Property(e => e.Id).HasMaxLength(36);
            entity.Property(e => e.BillingType).HasMaxLength(16);
            entity.Property(e => e.GeneratorId).HasMaxLength(36);
            entity.Property(e => e.PlanId).HasMaxLength(36);
            entity.Property(e => e.Status).HasMaxLength(20);

            entity.HasOne(d => d.Customer).WithOne(p => p.Subscription)
                .HasForeignKey<Subscription>(d => d.CustomerId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("subscriptions_ibfk_1");

            entity.HasOne(d => d.Generator).WithMany(p => p.Subscriptions)
                .HasForeignKey(d => d.GeneratorId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("subscriptions_ibfk_2");

            entity.HasOne(d => d.Plan).WithMany(p => p.Subscriptions)
                .HasForeignKey(d => d.PlanId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("subscriptions_ibfk_3");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
