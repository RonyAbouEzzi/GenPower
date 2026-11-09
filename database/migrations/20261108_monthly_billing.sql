-- Apply once to existing databases before restarting both updated applications.
USE GenPowerAdminDb;
CREATE TABLE IF NOT EXISTS plan_monthly_prices (PlanId varchar(36) NOT NULL, Period varchar(7) NOT NULL, BillingType varchar(16) NOT NULL, PricePerKwh decimal(12,4), FixedMonthlyAmount decimal(12,2), Version bigint NOT NULL, PRIMARY KEY(PlanId,Period), FOREIGN KEY(PlanId) REFERENCES plans(Id), CONSTRAINT ck_monthly_price CHECK ((BillingType='Metered' AND PricePerKwh>0 AND FixedMonthlyAmount IS NULL) OR (BillingType='Fixed' AND FixedMonthlyAmount>0 AND PricePerKwh IS NULL))) ENGINE=InnoDB;
-- Recover an unambiguous historical month rate where the current plan still matches
-- the invoice snapshot. Never infer a rate from conflicting prices or rewrite invoices.
INSERT INTO plan_monthly_prices (PlanId,Period,BillingType,PricePerKwh,FixedMonthlyAmount,Version)
SELECT s.PlanId,i.Period,i.BillingType,MIN(i.UnitPrice),MIN(i.FixedAmount),1
FROM invoices i JOIN subscriptions s ON s.Id=i.SubscriptionId JOIN plans p ON p.Id=s.PlanId
WHERE p.Name=i.PlanName AND p.BillingType=i.BillingType AND p.Amps=i.Amps
AND NOT EXISTS (SELECT 1 FROM plan_monthly_prices mp WHERE mp.PlanId=s.PlanId AND mp.Period=i.Period)
GROUP BY s.PlanId,i.Period,i.BillingType
HAVING (i.BillingType='Metered' AND COUNT(i.UnitPrice)=COUNT(*) AND MIN(i.UnitPrice)=MAX(i.UnitPrice) AND MIN(i.UnitPrice)>0)
OR (i.BillingType='Fixed' AND COUNT(i.FixedAmount)=COUNT(*) AND MIN(i.FixedAmount)=MAX(i.FixedAmount) AND MIN(i.FixedAmount)>0);
ALTER TABLE GenPowerAdminDb.invoices ADD UNIQUE KEY UX_Invoices_CustomerPeriod(CustomerId,Period);
ALTER TABLE GenPowerClientDb.invoice_copies ADD UNIQUE KEY UX_InvoiceCopies_CustomerPeriod(CustomerId,Period);
-- Invoice amounts and historical prices are never rewritten by this migration.
