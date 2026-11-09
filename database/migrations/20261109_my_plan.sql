-- Apply once to existing installations before running both updated apps.
ALTER TABLE GenPowerClientDb.plan_change_requests ADD COLUMN Action varchar(16) NOT NULL DEFAULT 'Change' AFTER RequestedPlanId;
ALTER TABLE GenPowerAdminDb.plan_change_requests ADD COLUMN Action varchar(16) NOT NULL DEFAULT 'Change' AFTER RequestedPlanId;
UPDATE GenPowerClientDb.plan_change_requests SET Action='Subscribe' WHERE SubscriptionId IS NULL;
UPDATE GenPowerAdminDb.plan_change_requests SET Action='Subscribe' WHERE SubscriptionId IS NULL;
UPDATE GenPowerClientDb.plan_change_requests SET ActiveSubmissionKey=CustomerId WHERE Status='Submitted';
-- Existing invoices, meters, payments and subscriptions are preserved.

ALTER TABLE GenPowerAdminDb.invoices ADD COLUMN GeneratorId varchar(36) NULL AFTER Id;
UPDATE GenPowerAdminDb.invoices i JOIN GenPowerAdminDb.subscriptions s ON s.Id=i.SubscriptionId SET i.GeneratorId=s.GeneratorId;
ALTER TABLE GenPowerAdminDb.invoices MODIFY GeneratorId varchar(36) NOT NULL;
