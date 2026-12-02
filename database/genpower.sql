-- One GenPower business database; resident and management identities remain separate.
CREATE DATABASE IF NOT EXISTS GenPowerDb CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
USE GenPowerDb;
-- GenPower Admin: execute this file in MySQL Workbench against MySQL 8.0+.
-- Schema-first source. Re-run safely on an empty/current installation; no data is dropped.

CREATE TABLE IF NOT EXISTS management_asp_net_roles (Id varchar(255) PRIMARY KEY, Name varchar(256), NormalizedName varchar(256), ConcurrencyStamp longtext, UNIQUE KEY RoleNameIndex(NormalizedName));
CREATE TABLE IF NOT EXISTS management_asp_net_users (ManagerId varchar(255), DisplayName varchar(100), BusinessName varchar(100), Id varchar(255) PRIMARY KEY, UserName varchar(256), NormalizedUserName varchar(256), Email varchar(256), NormalizedEmail varchar(256), EmailConfirmed tinyint(1) NOT NULL, PasswordHash longtext, SecurityStamp longtext, ConcurrencyStamp longtext, PhoneNumber longtext, PhoneNumberConfirmed tinyint(1) NOT NULL, TwoFactorEnabled tinyint(1) NOT NULL, LockoutEnd datetime(6), LockoutEnabled tinyint(1) NOT NULL, AccessFailedCount int NOT NULL, UNIQUE KEY UserNameIndex(NormalizedUserName), KEY EmailIndex(NormalizedEmail));
CREATE TABLE IF NOT EXISTS management_asp_net_role_claims (Id int AUTO_INCREMENT PRIMARY KEY, RoleId varchar(255) NOT NULL, ClaimType longtext, ClaimValue longtext, FOREIGN KEY(RoleId) REFERENCES management_asp_net_roles(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS management_asp_net_user_claims (Id int AUTO_INCREMENT PRIMARY KEY, UserId varchar(255) NOT NULL, ClaimType longtext, ClaimValue longtext, FOREIGN KEY(UserId) REFERENCES management_asp_net_users(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS management_asp_net_user_logins (LoginProvider varchar(128) NOT NULL, ProviderKey varchar(128) NOT NULL, ProviderDisplayName longtext, UserId varchar(255) NOT NULL, PRIMARY KEY(LoginProvider,ProviderKey), FOREIGN KEY(UserId) REFERENCES management_asp_net_users(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS management_asp_net_user_roles (UserId varchar(255) NOT NULL, RoleId varchar(255) NOT NULL, PRIMARY KEY(UserId,RoleId), FOREIGN KEY(UserId) REFERENCES management_asp_net_users(Id) ON DELETE CASCADE, FOREIGN KEY(RoleId) REFERENCES management_asp_net_roles(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS management_asp_net_user_tokens (UserId varchar(255) NOT NULL, LoginProvider varchar(128) NOT NULL, Name varchar(128) NOT NULL, Value longtext, PRIMARY KEY(UserId,LoginProvider,Name), FOREIGN KEY(UserId) REFERENCES management_asp_net_users(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS genpower_local_outbox (Id varchar(36) PRIMARY KEY, MessageType varchar(80) NOT NULL, RoutingKey varchar(100) NOT NULL, Payload longtext NOT NULL, CreatedAt datetime(6) NOT NULL, PublishedAt datetime(6), Attempts int NOT NULL DEFAULT 0, LastError varchar(1000), NextAttemptAt datetime(6), DeadLetteredAt datetime(6), KEY IX_Outbox_Pending(PublishedAt,CreatedAt)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS genpower_local_processed (Id varchar(36) PRIMARY KEY, MessageType varchar(80) NOT NULL, ProcessedAt datetime(6) NOT NULL) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS management_message_logs (Id bigint AUTO_INCREMENT PRIMARY KEY, MessageId varchar(36), MessageType varchar(80) NOT NULL, Direction varchar(20) NOT NULL, Status varchar(30) NOT NULL, Detail varchar(1000), CreatedAt datetime(6) NOT NULL, KEY IX_MessageLog_Message(MessageId)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS catalogue_states (Id int PRIMARY KEY, Version bigint NOT NULL) ENGINE=InnoDB;
INSERT IGNORE INTO catalogue_states (Id,Version) VALUES (1,0);
CREATE TABLE IF NOT EXISTS customers (Latitude double NULL, Longitude double NULL, AreaId varchar(36), Id varchar(255) PRIMARY KEY, FullName varchar(120) NOT NULL, Email varchar(256) NOT NULL, Phone varchar(30) NOT NULL, Address varchar(400) NOT NULL, Version bigint NOT NULL) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS generators (ManagerId varchar(255), FuelLatitude double NULL, FuelLongitude double NULL, TankLitres decimal(14,3) NULL, FuelLitres decimal(14,3) NULL, BurnLitresPerHour decimal(14,3) NULL, RuntimeFuelLitres decimal(17,6) NULL, FuelTrackingSinceUtc datetime(6) NULL, Id varchar(36) PRIMARY KEY, Name varchar(100) NOT NULL, Location varchar(200) NOT NULL, CapacityAmps int NOT NULL, AllocatedAmps int NOT NULL, IsActive tinyint(1) NOT NULL, Version bigint NOT NULL, CHECK(CapacityAmps>0 AND AllocatedAmps>=0 AND AllocatedAmps<=CapacityAmps)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS plans (GeneratorId varchar(36) NULL,ImageUrl varchar(2048) NULL,Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0), Version bigint NOT NULL DEFAULT 1, ManagerId varchar(255), Id varchar(36) PRIMARY KEY, Name varchar(100) NOT NULL, BillingType varchar(16) NOT NULL, Amps int NOT NULL, PricePerKwh decimal(12,4), FixedMonthlyAmount decimal(12,2), IsActive tinyint(1) NOT NULL, CONSTRAINT ck_schema_Plans_Price CHECK ((BillingType='Metered' AND PricePerKwh>0 AND FixedMonthlyAmount IS NULL) OR (BillingType='Fixed' AND FixedMonthlyAmount>0 AND PricePerKwh IS NULL)), CONSTRAINT ck_schema_Plans_Amps CHECK(Amps>0), CONSTRAINT FK_Plans_Generator FOREIGN KEY (GeneratorId) REFERENCES generators(Id) ON DELETE RESTRICT) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS plan_monthly_prices (Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0), ManagerId varchar(255), PlanId varchar(36) NOT NULL, Period varchar(7) NOT NULL, BillingType varchar(16) NOT NULL, PricePerKwh decimal(12,4), FixedMonthlyAmount decimal(12,2), Version bigint NOT NULL, PRIMARY KEY(PlanId,Period), FOREIGN KEY(PlanId) REFERENCES plans(Id), CONSTRAINT ck_monthly_price CHECK ((BillingType='Metered' AND PricePerKwh>0 AND FixedMonthlyAmount IS NULL) OR (BillingType='Fixed' AND FixedMonthlyAmount>0 AND PricePerKwh IS NULL))) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS subscriptions (ManagerId varchar(255), Id varchar(36) PRIMARY KEY, CustomerId varchar(255) NOT NULL UNIQUE, GeneratorId varchar(36) NOT NULL, PlanId varchar(36) NOT NULL, Amps int NOT NULL, BillingType varchar(16) NOT NULL, Status varchar(20) NOT NULL, Version bigint NOT NULL, FOREIGN KEY(CustomerId) REFERENCES customers(Id), FOREIGN KEY(GeneratorId) REFERENCES generators(Id), FOREIGN KEY(PlanId) REFERENCES plans(Id)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS meters (Id varchar(36) PRIMARY KEY, MeterNumber varchar(80) COLLATE utf8mb4_bin NOT NULL UNIQUE, SubscriptionId varchar(36) NOT NULL UNIQUE, InitialReading decimal(14,3) NOT NULL, LastReading decimal(14,3) NOT NULL, LastReadingPeriod varchar(7), Version bigint NOT NULL, FOREIGN KEY(SubscriptionId) REFERENCES subscriptions(Id), CHECK(InitialReading>=0 AND LastReading>=InitialReading)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS plan_change_requests (GeneratorId varchar(36), CustomerName varchar(120), ManagerId varchar(255), Id varchar(36) PRIMARY KEY, CustomerId varchar(255) NOT NULL, SubscriptionId varchar(36) NULL, RequestedPlanId varchar(36) NOT NULL, Action varchar(16) NOT NULL DEFAULT 'Change', Reason varchar(500) NOT NULL, Status varchar(20) NOT NULL, SubmittedAt datetime(6) NOT NULL, DecidedAt datetime(6), DecisionReason varchar(500), Version bigint NOT NULL, FOREIGN KEY(SubscriptionId) REFERENCES subscriptions(Id)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS meter_readings (CustomerName varchar(120), MeterNumber varchar(80), ManagerId varchar(255), Id varchar(36) PRIMARY KEY, MeterId varchar(36) NOT NULL, SubscriptionId varchar(36) NOT NULL, CustomerId varchar(255) NOT NULL, Period varchar(7) NOT NULL, Value decimal(14,3) NOT NULL, PreviousValue decimal(14,3), Status varchar(20) NOT NULL, PhotoFileName varchar(200), OcrSuggestedValue decimal(14,3), OcrConfidence decimal(5,4), OcrStatus varchar(300) NOT NULL, CreatedBy varchar(255) NOT NULL, CreatedAt datetime(6) NOT NULL, Version bigint NOT NULL, UNIQUE KEY UX_Reading_Period(MeterId,Period), FOREIGN KEY(MeterId) REFERENCES meters(Id), FOREIGN KEY(SubscriptionId) REFERENCES subscriptions(Id), CHECK(Value>=0)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS invoices (Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0), CustomerName varchar(120), ManagerId varchar(255), Id varchar(36) PRIMARY KEY, GeneratorId varchar(36) NOT NULL, SubscriptionId varchar(36) NOT NULL, CustomerId varchar(255) NOT NULL, Period varchar(7) NOT NULL, BillingType varchar(16) NOT NULL, PlanName varchar(100) NOT NULL, Amps int NOT NULL, MeterId varchar(36), MeterNumber varchar(80), PreviousReading decimal(14,3), CurrentReading decimal(14,3), Consumption decimal(14,3), UnitPrice decimal(12,4), FixedAmount decimal(12,2), Total decimal(14,2) NOT NULL, PaidAmount decimal(14,2) NOT NULL, Currency varchar(3) NOT NULL, Status varchar(20) NOT NULL, IssuedAt datetime(6) NOT NULL, DueDate datetime(6) NOT NULL, Version bigint NOT NULL, UNIQUE KEY UX_Invoices_Period(SubscriptionId,Period), KEY IX_Invoices_Customer(CustomerId), UNIQUE KEY UX_Invoices_CustomerPeriod(CustomerId,Period), CHECK(Total>=0 AND PaidAmount>=0 AND PaidAmount<=Total)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS payment_ledger (Id varchar(80) PRIMARY KEY, PaymentAttemptId varchar(36) NOT NULL UNIQUE, InvoiceId varchar(36) NOT NULL, CustomerId varchar(255) NOT NULL, Amount decimal(14,2) NOT NULL, Currency varchar(3) NOT NULL, Outcome varchar(20) NOT NULL, OccurredAt datetime(6) NOT NULL, FOREIGN KEY(InvoiceId) REFERENCES invoices(Id)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS audit_logs (Id bigint AUTO_INCREMENT PRIMARY KEY, Actor varchar(255) NOT NULL, Action varchar(80) NOT NULL, EntityId varchar(255) NOT NULL, Detail varchar(1000) NOT NULL, CreatedAt datetime(6) NOT NULL) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS areas (Latitude double NULL, Longitude double NULL, RadiusMeters int NULL, ManagerId varchar(255), Id varchar(36) PRIMARY KEY, Name varchar(100) NOT NULL, IsActive tinyint(1) NOT NULL, Version bigint NOT NULL, UNIQUE KEY UX_Areas_ManagerName(ManagerId,Name)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS generator_coverage (GeneratorId varchar(36) NOT NULL, AreaId varchar(36) NOT NULL, PRIMARY KEY(GeneratorId,AreaId), FOREIGN KEY(GeneratorId) REFERENCES generators(Id) ON DELETE CASCADE, FOREIGN KEY(AreaId) REFERENCES areas(Id)) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS collector_areas (
    CollectorId varchar(255) NOT NULL,
    AreaId varchar(36) NOT NULL,
    PRIMARY KEY (CollectorId, AreaId),
    FOREIGN KEY (CollectorId) REFERENCES management_asp_net_users(Id) ON DELETE CASCADE,
    FOREIGN KEY (AreaId) REFERENCES areas(Id) ON DELETE CASCADE
) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS collector_meter_visits (
    SubscriptionId varchar(36) NOT NULL,
    Period varchar(7) NOT NULL,
    ManagerId varchar(255) NOT NULL,
    CollectorId varchar(255) NOT NULL,
    CollectedAt datetime(6) NOT NULL,
    PRIMARY KEY (SubscriptionId, Period, ManagerId),
    FOREIGN KEY (SubscriptionId) REFERENCES subscriptions(Id) ON DELETE CASCADE,
    KEY IX_collector_meter_visits_period (Period)
) ENGINE=InnoDB;

-- Use the same spherical radius as GenPower's coverage rules.
CREATE OR REPLACE SQL SECURITY INVOKER VIEW collector_subscribers AS
SELECT ca.CollectorId, s.Id AS SubscriptionId, s.CustomerId, a.Id AS AreaId
FROM collector_areas ca
JOIN management_asp_net_users u ON u.Id = ca.CollectorId
JOIN areas a ON a.Id = ca.AreaId AND a.ManagerId = u.ManagerId AND a.IsActive = 1
JOIN generator_coverage gc ON gc.AreaId = a.Id
JOIN subscriptions s ON s.GeneratorId = gc.GeneratorId AND s.ManagerId = a.ManagerId AND s.Status = 'Active'
JOIN customers c ON c.Id = s.CustomerId
WHERE CASE
    WHEN c.Latitude BETWEEN -90 AND 90 AND c.Longitude BETWEEN -180 AND 180
        AND a.Latitude BETWEEN -90 AND 90 AND a.Longitude BETWEEN -180 AND 180
        AND a.RadiusMeters BETWEEN 1 AND 100000
    THEN ST_Distance_Sphere(POINT(IF(c.Longitude = -180, 180, c.Longitude), c.Latitude),
             POINT(IF(a.Longitude = -180, 180, a.Longitude), a.Latitude), 6371008.8) <= a.RadiusMeters + 0.01
    ELSE c.Latitude IS NULL AND c.Longitude IS NULL AND c.AreaId = a.Id
END;

CREATE OR REPLACE SQL SECURITY INVOKER VIEW collector_invoices AS
SELECT DISTINCT ca.CollectorId, i.Id AS InvoiceId, i.SubscriptionId, i.CustomerId
FROM collector_areas ca
JOIN management_asp_net_users u ON u.Id = ca.CollectorId
JOIN areas a ON a.Id = ca.AreaId AND a.ManagerId = u.ManagerId AND a.IsActive = 1
JOIN generator_coverage gc ON gc.AreaId = a.Id
JOIN invoices i ON i.GeneratorId = gc.GeneratorId AND i.ManagerId = a.ManagerId
JOIN customers c ON c.Id = i.CustomerId
WHERE CASE
    WHEN c.Latitude BETWEEN -90 AND 90 AND c.Longitude BETWEEN -180 AND 180
        AND a.Latitude BETWEEN -90 AND 90 AND a.Longitude BETWEEN -180 AND 180
        AND a.RadiusMeters BETWEEN 1 AND 100000
    THEN ST_Distance_Sphere(POINT(IF(c.Longitude = -180, 180, c.Longitude), c.Latitude),
             POINT(IF(a.Longitude = -180, 180, a.Longitude), a.Latitude), 6371008.8) <= a.RadiusMeters + 0.01
    ELSE c.Latitude IS NULL AND c.Longitude IS NULL AND c.AreaId = a.Id
END;

-- GenPower Client: execute this file in MySQL Workbench against MySQL 8.0+.
-- Schema-first source. Re-run safely on an empty/current installation; no data is dropped.

CREATE TABLE IF NOT EXISTS resident_asp_net_roles (Id varchar(255) PRIMARY KEY, Name varchar(256), NormalizedName varchar(256), ConcurrencyStamp longtext, UNIQUE KEY RoleNameIndex(NormalizedName));
CREATE TABLE IF NOT EXISTS resident_asp_net_users (Id varchar(255) PRIMARY KEY, UserName varchar(256), NormalizedUserName varchar(256), Email varchar(256), NormalizedEmail varchar(256), EmailConfirmed tinyint(1) NOT NULL, PasswordHash longtext, SecurityStamp longtext, ConcurrencyStamp longtext, PhoneNumber longtext, PhoneNumberConfirmed tinyint(1) NOT NULL, TwoFactorEnabled tinyint(1) NOT NULL, LockoutEnd datetime(6), LockoutEnabled tinyint(1) NOT NULL, AccessFailedCount int NOT NULL, UNIQUE KEY UserNameIndex(NormalizedUserName), KEY EmailIndex(NormalizedEmail));
CREATE TABLE IF NOT EXISTS resident_asp_net_role_claims (Id int AUTO_INCREMENT PRIMARY KEY, RoleId varchar(255) NOT NULL, ClaimType longtext, ClaimValue longtext, FOREIGN KEY(RoleId) REFERENCES resident_asp_net_roles(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS resident_asp_net_user_claims (Id int AUTO_INCREMENT PRIMARY KEY, UserId varchar(255) NOT NULL, ClaimType longtext, ClaimValue longtext, FOREIGN KEY(UserId) REFERENCES resident_asp_net_users(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS resident_asp_net_user_logins (LoginProvider varchar(128) NOT NULL, ProviderKey varchar(128) NOT NULL, ProviderDisplayName longtext, UserId varchar(255) NOT NULL, PRIMARY KEY(LoginProvider,ProviderKey), FOREIGN KEY(UserId) REFERENCES resident_asp_net_users(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS resident_asp_net_user_roles (UserId varchar(255) NOT NULL, RoleId varchar(255) NOT NULL, PRIMARY KEY(UserId,RoleId), FOREIGN KEY(UserId) REFERENCES resident_asp_net_users(Id) ON DELETE CASCADE, FOREIGN KEY(RoleId) REFERENCES resident_asp_net_roles(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS resident_asp_net_user_tokens (UserId varchar(255) NOT NULL, LoginProvider varchar(128) NOT NULL, Name varchar(128) NOT NULL, Value longtext, PRIMARY KEY(UserId,LoginProvider,Name), FOREIGN KEY(UserId) REFERENCES resident_asp_net_users(Id) ON DELETE CASCADE);
CREATE TABLE IF NOT EXISTS resident_message_logs (Id bigint AUTO_INCREMENT PRIMARY KEY, MessageId varchar(36), MessageType varchar(80) NOT NULL, Direction varchar(20) NOT NULL, Status varchar(30) NOT NULL, Detail varchar(1000), CreatedAt datetime(6) NOT NULL, KEY IX_MessageLog_Message(MessageId)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS resident_catalogue_states (Id int PRIMARY KEY, Version bigint NOT NULL) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS customer_profiles (Latitude double NULL, Longitude double NULL, AreaId varchar(36), Id varchar(255) PRIMARY KEY, FullName varchar(120) NOT NULL, Phone varchar(30) NOT NULL, Address varchar(400) NOT NULL, Version bigint NOT NULL) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS plan_copies (GeneratorId varchar(36) NULL,ImageUrl varchar(2048) NULL,Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0), ManagerId varchar(255), Id varchar(36) PRIMARY KEY, Name varchar(100) NOT NULL, BillingType varchar(16) NOT NULL, Amps int NOT NULL, PricePerKwh decimal(12,4), FixedMonthlyAmount decimal(12,2), IsActive tinyint(1) NOT NULL, CONSTRAINT ck_schema_PlanCopies_Price CHECK ((BillingType='Metered' AND PricePerKwh>0 AND FixedMonthlyAmount IS NULL) OR (BillingType='Fixed' AND FixedMonthlyAmount>0 AND PricePerKwh IS NULL)), CONSTRAINT ck_schema_PlanCopies_Amps CHECK(Amps>0)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS subscription_copies (Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0), Id varchar(36) PRIMARY KEY, CustomerId varchar(255) NOT NULL UNIQUE, GeneratorId varchar(36) NOT NULL, GeneratorName varchar(100) NOT NULL, PlanId varchar(36) NOT NULL, PlanName varchar(100) NOT NULL, Amps int NOT NULL, BillingType varchar(16) NOT NULL, PricePerKwh decimal(12,4), FixedMonthlyAmount decimal(12,2), MeterId varchar(36), MeterNumber varchar(80), Status varchar(20) NOT NULL, Version bigint NOT NULL) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS resident_plan_requests (GeneratorId varchar(36), Id varchar(36) PRIMARY KEY, CustomerId varchar(255) NOT NULL, SubscriptionId varchar(36) NULL, RequestedPlanId varchar(36) NOT NULL, Action varchar(16) NOT NULL DEFAULT 'Change', Reason varchar(500) NOT NULL, Status varchar(20) NOT NULL, SubmittedAt datetime(6), DecidedAt datetime(6), DecisionReason varchar(500), ActiveSubmissionKey varchar(36) UNIQUE, Version bigint NOT NULL, KEY IX_Request_Customer(CustomerId)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS payment_attempts (Id varchar(36) PRIMARY KEY, InvoiceId varchar(36) NOT NULL, CustomerId varchar(255) NOT NULL, TransactionId varchar(80) NOT NULL UNIQUE, Amount decimal(14,2) NOT NULL, Currency varchar(3) NOT NULL, Outcome varchar(20) NOT NULL, SuccessfulInvoiceId varchar(36) UNIQUE, CreatedAt datetime(6) NOT NULL, KEY IX_Payment_Customer(CustomerId)) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS meter_reading_copies (Id varchar(36) PRIMARY KEY, MeterId varchar(36) NOT NULL, MeterNumber varchar(80) NOT NULL, SubscriptionId varchar(36) NOT NULL, CustomerId varchar(255) NOT NULL, Period varchar(7) NOT NULL, Value decimal(14,3) NOT NULL, PreviousValue decimal(14,3) NOT NULL, RecordedAt datetime(6) NOT NULL, Version bigint NOT NULL) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS invoice_copies (Maintenance decimal(12,2) NOT NULL DEFAULT 0 CHECK(Maintenance>=0), Id varchar(36) PRIMARY KEY, SubscriptionId varchar(36) NOT NULL, CustomerId varchar(255) NOT NULL, Period varchar(7) NOT NULL, BillingType varchar(16) NOT NULL, PlanName varchar(100) NOT NULL, Amps int NOT NULL, MeterId varchar(36), MeterNumber varchar(80), PreviousReading decimal(14,3), CurrentReading decimal(14,3), Consumption decimal(14,3), UnitPrice decimal(12,4), FixedAmount decimal(12,2), Total decimal(14,2) NOT NULL, PaidAmount decimal(14,2) NOT NULL, Currency varchar(3) NOT NULL, Status varchar(20) NOT NULL, IssuedAt datetime(6) NOT NULL, DueDate datetime(6) NOT NULL, Version bigint NOT NULL, UNIQUE KEY UX_InvoiceCopies_Period(SubscriptionId,Period), KEY IX_InvoiceCopies_Customer(CustomerId), UNIQUE KEY UX_InvoiceCopies_CustomerPeriod(CustomerId,Period), CHECK(Total>=0 AND PaidAmount>=0 AND PaidAmount<=Total)) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS area_copies (Latitude double NULL, Longitude double NULL, RadiusMeters int NULL, Id varchar(36) PRIMARY KEY, Name varchar(100) NOT NULL, IsActive tinyint(1) NOT NULL) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS generator_copies (Id varchar(36) PRIMARY KEY, Name varchar(100) NOT NULL, Location varchar(200) NOT NULL, ManagerId varchar(255), ManagerName varchar(100) NOT NULL, CapacityAmps int NOT NULL, AvailableAmps int NOT NULL, IsActive tinyint(1) NOT NULL) ENGINE=InnoDB;
CREATE TABLE IF NOT EXISTS generator_area_copies (GeneratorId varchar(36) NOT NULL, AreaId varchar(36) NOT NULL, PRIMARY KEY(GeneratorId,AreaId), FOREIGN KEY(GeneratorId) REFERENCES generator_copies(Id) ON DELETE CASCADE) ENGINE=InnoDB;

CREATE TABLE IF NOT EXISTS card_checkouts (Id varchar(36) PRIMARY KEY, InvoiceId varchar(36) NOT NULL, CustomerId varchar(255) NOT NULL, Amount decimal(14,2) NOT NULL, Currency varchar(3) NOT NULL, Status varchar(20) NOT NULL, ActiveInvoiceId varchar(36) UNIQUE, ProviderSessionId varchar(255) UNIQUE, CheckoutUrl varchar(2000), CreatedAt datetime(6) NOT NULL, KEY IX_CardCheckout_Customer(CustomerId), CHECK(Amount>0), CHECK(Status IN ('Creating','Ready','Paid','Expired'))) ENGINE=InnoDB;

-- Independent fuel integration records.
CREATE TABLE `fuel_inbox` (
    `Id` varchar(36) NOT NULL,
    `MessageType` varchar(255) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `fuel_message_logs` (
    `Id` bigint NOT NULL AUTO_INCREMENT,
    `MessageId` varchar(36) NULL,
    `MessageType` varchar(255) NOT NULL,
    `Direction` varchar(255) NOT NULL,
    `Status` varchar(255) NOT NULL,
    `Detail` varchar(1000) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `fuel_outbox` (
    `Id` varchar(36) NOT NULL,
    `MessageType` varchar(255) NOT NULL,
    `RoutingKey` varchar(255) NOT NULL,
    `Payload` longtext NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `PublishedAt` datetime(6) NULL,
    `Attempts` int NOT NULL,
    `LastError` varchar(1000) NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `fuel_prices` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `Supplier` varchar(255) NOT NULL,
    `PriceId` varchar(36) NULL,
    `DispatchLocation` varchar(255) NULL,
    `DispatchLatitude` double NULL,
    `DispatchLongitude` double NULL,
    `PerKilometre` decimal(14,2) NOT NULL,
    `Price` decimal(14,4) NOT NULL,
    `Fee` decimal(14,2) NOT NULL,
    `UsdToLbp` decimal(14,2) NOT NULL,
    `EffectiveAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    `Available` tinyint(1) NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `fuel_warehouses` (
    `Id` varchar(36) NOT NULL,
    `OwnerId` varchar(36) NOT NULL,
    `Name` varchar(100) NOT NULL,
    `Address` varchar(480) NOT NULL,
    `Latitude` double NOT NULL,
    `Longitude` double NOT NULL,
    `UnallocatedLitres` decimal(14,3) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_fuel_warehouse_unallocated` CHECK (UnallocatedLitres >= 0)
);


CREATE TABLE `fuel_orders` (
    `Id` varchar(36) NOT NULL,
    `OwnerId` varchar(36) NOT NULL,
    `GeneratorId` varchar(36) NULL,
    `GeneratorName` varchar(255) NULL,
    `WarehouseId` varchar(36) NULL,
    `WarehouseName` varchar(100) NULL,
    `DispatchLocation` varchar(255) NULL,
    `DistanceKm` decimal(14,3) NULL,
    `Name` varchar(255) NOT NULL,
    `Phone` varchar(255) NOT NULL,
    `Address` varchar(600) NOT NULL,
    `Latitude` double NULL,
    `Longitude` double NULL,
    `RequestedDate` datetime(6) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `RequestedLitres` decimal(14,3) NOT NULL,
    `ApprovedLitres` decimal(14,3) NOT NULL,
    `DeliveredLitres` decimal(14,3) NOT NULL,
    `AcknowledgedLitres` decimal(14,3) NOT NULL,
    `Price` decimal(14,4) NOT NULL,
    `Fee` decimal(14,2) NOT NULL,
    `Total` decimal(14,2) NOT NULL,
    `UsdToLbp` decimal(14,2) NOT NULL,
    `Status` varchar(255) NOT NULL,
    `Note` varchar(500) NOT NULL,
    `ScheduledAt` datetime(6) NULL,
    `CancellationStatus` varchar(255) NULL,
    `SupplierVersion` bigint NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_fuel_orders_fuel_warehouses_WarehouseId` FOREIGN KEY (`WarehouseId`) REFERENCES `fuel_warehouses` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `fuel_stock_movements` (
    `Id` varchar(36) NOT NULL,
    `WarehouseId` varchar(36) NOT NULL,
    `TankPosition` int NULL,
    `OrderId` varchar(36) NULL,
    `TransferId` varchar(36) NULL,
    `GeneratorName` varchar(255) NULL,
    `ActorId` varchar(36) NULL,
    `Kind` varchar(255) NOT NULL,
    `Litres` decimal(14,3) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_fuel_stock_movement_litres` CHECK (Litres > 0),
    CONSTRAINT `FK_fuel_stock_movements_fuel_warehouses_WarehouseId` FOREIGN KEY (`WarehouseId`) REFERENCES `fuel_warehouses` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `fuel_storage_tanks` (
    `Id` varchar(36) NOT NULL,
    `WarehouseId` varchar(36) NOT NULL,
    `Position` int NOT NULL,
    `CapacityLitres` decimal(14,3) NOT NULL,
    `StoredLitres` decimal(14,3) NOT NULL,
    `RemovedAt` datetime(6) NULL,
    `Version` bigint NOT NULL DEFAULT 1,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_fuel_storage_tank_capacity` CHECK (CapacityLitres > 0 AND StoredLitres >= 0 AND StoredLitres <= CapacityLitres),
    CONSTRAINT `FK_fuel_storage_tanks_fuel_warehouses_WarehouseId` FOREIGN KEY (`WarehouseId`) REFERENCES `fuel_warehouses` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `fuel_history` (
    `Id` varchar(36) NOT NULL,
    `OrderId` varchar(36) NOT NULL,
    `Status` varchar(255) NOT NULL,
    `Detail` varchar(1000) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_fuel_history_fuel_orders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `fuel_orders` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `fuel_invoices` (
    `Id` varchar(36) NOT NULL,
    `OrderId` varchar(36) NOT NULL,
    `OwnerId` varchar(36) NOT NULL,
    `Number` varchar(255) NOT NULL,
    `DeliveryId` varchar(36) NOT NULL,
    `Quantity` decimal(14,3) NOT NULL,
    `Price` decimal(14,4) NOT NULL,
    `Fee` decimal(14,2) NOT NULL,
    `Total` decimal(14,2) NOT NULL,
    `Paid` decimal(14,2) NOT NULL,
    `Credited` decimal(14,2) NOT NULL,
    `UsdToLbp` decimal(14,2) NOT NULL,
    `Status` varchar(255) NOT NULL,
    `IssuedAt` datetime(6) NOT NULL,
    `DueAt` datetime(6) NOT NULL,
    `SupplierVersion` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_fuel_invoices_fuel_orders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `fuel_orders` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `fuel_payments` (
    `Id` varchar(36) NOT NULL,
    `InvoiceId` varchar(36) NOT NULL,
    `OwnerId` varchar(36) NOT NULL,
    `Amount` decimal(14,2) NOT NULL,
    `Outcome` varchar(255) NOT NULL,
    `RequestedOutcome` varchar(255) NOT NULL,
    `Note` varchar(500) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Method` varchar(255) NOT NULL DEFAULT 'Simulation',
    `ProviderSessionId` varchar(255) NULL,
    `CheckoutStartedAt` datetime(6) NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_fuel_payments_fuel_invoices_InvoiceId` FOREIGN KEY (`InvoiceId`) REFERENCES `fuel_invoices` (`Id`) ON DELETE RESTRICT
);


CREATE INDEX `IX_fuel_history_OrderId` ON `fuel_history` (`OrderId`);


CREATE UNIQUE INDEX `IX_fuel_invoices_Number` ON `fuel_invoices` (`Number`);


CREATE INDEX `IX_fuel_invoices_OrderId` ON `fuel_invoices` (`OrderId`);


CREATE INDEX `IX_fuel_orders_OwnerId_CreatedAt` ON `fuel_orders` (`OwnerId`, `CreatedAt`);


CREATE INDEX `IX_fuel_orders_WarehouseId` ON `fuel_orders` (`WarehouseId`);


CREATE INDEX `IX_fuel_payments_InvoiceId` ON `fuel_payments` (`InvoiceId`);


CREATE INDEX `IX_fuel_stock_movements_WarehouseId_CreatedAt` ON `fuel_stock_movements` (`WarehouseId`, `CreatedAt`);


CREATE INDEX `IX_fuel_stock_movements_WarehouseId_TransferId` ON `fuel_stock_movements` (`WarehouseId`, `TransferId`);


CREATE UNIQUE INDEX `IX_fuel_storage_tanks_WarehouseId_Position` ON `fuel_storage_tanks` (`WarehouseId`, `Position`);


CREATE UNIQUE INDEX `IX_fuel_warehouses_OwnerId_Name` ON `fuel_warehouses` (`OwnerId`, `Name`);

CREATE TABLE IF NOT EXISTS `__EFMigrationsHistory` (`MigrationId` varchar(150) NOT NULL,`ProductVersion` varchar(32) NOT NULL,PRIMARY KEY (`MigrationId`));
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261116080316_InitialFuelIntegration','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261122090555_GeneratorDeliveryQuotes','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261123065812_OwnerFuelWarehouses','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261123073925_TankMaintenance','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261123100000_GeneratorRuntimeTracking','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261123101500_AutomaticGeneratorRuntime','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261124120000_CollectionAndLocalDelivery','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261124130000_ManagementBusinessNames','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261202100000_PlanGeneratorAssignments','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261202120000_FuelStripeCheckout','10.0.14');
