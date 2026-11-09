-- Existing installations: apply once before starting both updated applications.
-- A NULL SubscriptionId denotes an initial subscription request.
-- Existing plan-change requests and all subscription data are preserved.
ALTER TABLE GenPowerClientDb.plan_change_requests MODIFY SubscriptionId varchar(36) NULL;
ALTER TABLE GenPowerAdminDb.plan_change_requests MODIFY SubscriptionId varchar(36) NULL;
