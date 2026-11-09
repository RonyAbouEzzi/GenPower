-- Stop both apps. Apply once; no data is dropped or reset.
ALTER TABLE GenPowerAdminDb.plans ADD Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0), ADD Version bigint NOT NULL DEFAULT 1;
ALTER TABLE GenPowerAdminDb.plan_monthly_prices ADD Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0);
ALTER TABLE GenPowerAdminDb.invoices ADD Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0);
ALTER TABLE GenPowerClientDb.plan_copies ADD Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0);
ALTER TABLE GenPowerClientDb.subscription_copies ADD Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0);
ALTER TABLE GenPowerClientDb.invoice_copies ADD Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0);
-- Existing invoice totals remain untouched; their recorded Maintenance is zero.

USE GenPowerClientDb;
CREATE TABLE IF NOT EXISTS card_checkouts (Id varchar(36) PRIMARY KEY, InvoiceId varchar(36) NOT NULL, CustomerId varchar(255) NOT NULL, Amount decimal(14,2) NOT NULL, Currency varchar(3) NOT NULL, Status varchar(20) NOT NULL, ActiveInvoiceId varchar(36) UNIQUE, ProviderSessionId varchar(255) UNIQUE, CheckoutUrl varchar(2000), CreatedAt datetime(6) NOT NULL, KEY IX_CardCheckout_Customer(CustomerId), CHECK(Amount>0), CHECK(Status IN ('Creating','Ready','Paid','Expired'))) ENGINE=InnoDB;
