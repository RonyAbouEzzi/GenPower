CREATE DATABASE IF NOT EXISTS DieselSupplyDb CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
USE DieselSupplyDb;
CREATE TABLE `asp_net_roles` (
    `Id` varchar(255) NOT NULL,
    `Name` varchar(256) NULL,
    `NormalizedName` varchar(256) NULL,
    `ConcurrencyStamp` longtext NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `audit_logs` (
    `Id` varchar(36) NOT NULL,
    `ActorId` varchar(255) NOT NULL,
    `Action` varchar(255) NOT NULL,
    `EntityId` varchar(255) NOT NULL,
    `Detail` varchar(1000) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `diesel_prices` (
    `Id` varchar(36) NOT NULL,
    `PricePerLitre` decimal(14,4) NOT NULL,
    `DeliveryFee` decimal(14,3) NOT NULL,
    `UsdToLbp` decimal(14,3) NOT NULL,
    `PerKilometre` decimal(14,2) NOT NULL,
    `DispatchLocation` varchar(255) NULL,
    `DispatchLatitude` double NULL,
    `DispatchLongitude` double NULL,
    `ChangedBy` varchar(255) NOT NULL,
    `IsCurrent` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `message_logs` (
    `Id` varchar(36) NOT NULL,
    `MessageId` varchar(255) NULL,
    `MessageType` varchar(255) NOT NULL,
    `Direction` varchar(255) NOT NULL,
    `Status` varchar(255) NOT NULL,
    `Detail` varchar(1000) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `notifications` (
    `Id` varchar(36) NOT NULL,
    `UserId` varchar(255) NULL,
    `CustomerId` varchar(255) NULL,
    `Role` varchar(255) NULL,
    `WarehouseId` varchar(255) NULL,
    `Title` varchar(255) NOT NULL,
    `Body` varchar(500) NOT NULL,
    `OrderId` varchar(255) NULL,
    `IsRead` tinyint(1) NOT NULL,
    `RealtimeSentAt` datetime(6) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `number_sequences` (
    `Id` varchar(36) NOT NULL,
    `Series` varchar(255) NOT NULL,
    `LastNumber` bigint NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `outbox_messages` (
    `Id` varchar(36) NOT NULL,
    `MessageType` varchar(255) NOT NULL,
    `RoutingKey` varchar(255) NOT NULL,
    `Payload` longtext NOT NULL,
    `PublishedAt` datetime(6) NULL,
    `Attempts` int NOT NULL,
    `LastError` varchar(1000) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `processed_messages` (
    `Id` varchar(36) NOT NULL,
    `MessageType` varchar(255) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `warehouses` (
    `Id` varchar(36) NOT NULL,
    `Name` varchar(255) NOT NULL,
    `Address` varchar(255) NOT NULL,
    `IsActive` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `asp_net_role_claims` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `RoleId` varchar(255) NOT NULL,
    `ClaimType` longtext NULL,
    `ClaimValue` longtext NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_asp_net_role_claims_asp_net_roles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `asp_net_roles` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `asp_net_users` (
    `Id` varchar(255) NOT NULL,
    `DisplayName` varchar(100) NOT NULL,
    `WarehouseId` varchar(36) NULL,
    `IsActive` tinyint(1) NOT NULL,
    `UserName` varchar(256) NULL,
    `NormalizedUserName` varchar(256) NULL,
    `Email` varchar(256) NULL,
    `NormalizedEmail` varchar(256) NULL,
    `EmailConfirmed` tinyint(1) NOT NULL,
    `PasswordHash` longtext NULL,
    `SecurityStamp` longtext NULL,
    `ConcurrencyStamp` longtext NULL,
    `PhoneNumber` longtext NULL,
    `PhoneNumberConfirmed` tinyint(1) NOT NULL,
    `TwoFactorEnabled` tinyint(1) NOT NULL,
    `LockoutEnd` datetime(6) NULL,
    `LockoutEnabled` tinyint(1) NOT NULL,
    `AccessFailedCount` int NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_asp_net_users_warehouses_WarehouseId` FOREIGN KEY (`WarehouseId`) REFERENCES `warehouses` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `diesel_tanks` (
    `Id` varchar(36) NOT NULL,
    `WarehouseId` varchar(255) NOT NULL,
    `Name` varchar(255) NOT NULL,
    `CapacityLitres` decimal(14,3) NOT NULL,
    `CurrentLitres` decimal(14,3) NOT NULL,
    `ReservedLitres` decimal(14,3) NOT NULL,
    `MinimumLitres` decimal(14,3) NOT NULL,
    `AverageCostPerLitre` decimal(14,4) NOT NULL,
    `IsActive` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_Tank_Levels` CHECK (CapacityLitres > 0 AND CurrentLitres >= 0 AND CurrentLitres <= CapacityLitres AND ReservedLitres >= 0 AND ReservedLitres <= CurrentLitres AND MinimumLitres >= 0 AND MinimumLitres <= CapacityLitres),
    CONSTRAINT `FK_diesel_tanks_warehouses_WarehouseId` FOREIGN KEY (`WarehouseId`) REFERENCES `warehouses` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `asp_net_user_claims` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `UserId` varchar(255) NOT NULL,
    `ClaimType` longtext NULL,
    `ClaimValue` longtext NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_asp_net_user_claims_asp_net_users_UserId` FOREIGN KEY (`UserId`) REFERENCES `asp_net_users` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `asp_net_user_logins` (
    `LoginProvider` varchar(255) NOT NULL,
    `ProviderKey` varchar(255) NOT NULL,
    `ProviderDisplayName` longtext NULL,
    `UserId` varchar(255) NOT NULL,
    PRIMARY KEY (`LoginProvider`, `ProviderKey`),
    CONSTRAINT `FK_asp_net_user_logins_asp_net_users_UserId` FOREIGN KEY (`UserId`) REFERENCES `asp_net_users` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `asp_net_user_roles` (
    `UserId` varchar(255) NOT NULL,
    `RoleId` varchar(255) NOT NULL,
    PRIMARY KEY (`UserId`, `RoleId`),
    CONSTRAINT `FK_asp_net_user_roles_asp_net_roles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `asp_net_roles` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_asp_net_user_roles_asp_net_users_UserId` FOREIGN KEY (`UserId`) REFERENCES `asp_net_users` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `asp_net_user_tokens` (
    `UserId` varchar(255) NOT NULL,
    `LoginProvider` varchar(255) NOT NULL,
    `Name` varchar(255) NOT NULL,
    `Value` longtext NULL,
    PRIMARY KEY (`UserId`, `LoginProvider`, `Name`),
    CONSTRAINT `FK_asp_net_user_tokens_asp_net_users_UserId` FOREIGN KEY (`UserId`) REFERENCES `asp_net_users` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `customers` (
    `Id` varchar(36) NOT NULL,
    `UserId` varchar(255) NULL,
    `Source` varchar(20) NOT NULL,
    `ExternalOwnerId` varchar(255) NULL,
    `Name` varchar(255) NOT NULL,
    `Email` varchar(255) NOT NULL,
    `Phone` varchar(255) NOT NULL,
    `IsActive` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_customers_asp_net_users_UserId` FOREIGN KEY (`UserId`) REFERENCES `asp_net_users` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `delivery_trucks` (
    `Id` varchar(36) NOT NULL,
    `PlateNumber` varchar(255) NOT NULL,
    `CapacityLitres` decimal(14,3) NOT NULL,
    `CurrentLoadLitres` decimal(14,3) NOT NULL,
    `DefaultDriverId` varchar(255) NULL,
    `IsActive` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_Truck_Capacity` CHECK (CapacityLitres > 0 AND CurrentLoadLitres >= 0 AND CurrentLoadLitres <= CapacityLitres),
    CONSTRAINT `FK_delivery_trucks_asp_net_users_DefaultDriverId` FOREIGN KEY (`DefaultDriverId`) REFERENCES `asp_net_users` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `inventory_movements` (
    `Id` varchar(36) NOT NULL,
    `TankId` varchar(255) NOT NULL,
    `WarehouseId` varchar(255) NOT NULL,
    `OrderId` varchar(255) NULL,
    `DeliveryId` varchar(255) NULL,
    `Type` varchar(255) NOT NULL,
    `QuantityLitres` decimal(14,3) NOT NULL,
    `BalanceAfter` decimal(14,3) NOT NULL,
    `UnitCost` decimal(14,4) NULL,
    `Reason` varchar(500) NOT NULL,
    `EmployeeId` varchar(255) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_inventory_movements_diesel_tanks_TankId` FOREIGN KEY (`TankId`) REFERENCES `diesel_tanks` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `customer_addresses` (
    `Id` varchar(36) NOT NULL,
    `CustomerId` varchar(255) NOT NULL,
    `Label` varchar(255) NOT NULL,
    `Address` varchar(600) NOT NULL,
    `Latitude` double NULL,
    `Longitude` double NULL,
    `IsActive` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_customer_addresses_customers_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `customers` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `diesel_orders` (
    `Id` varchar(36) NOT NULL,
    `Number` varchar(255) NOT NULL,
    `CustomerId` varchar(255) NOT NULL,
    `Source` varchar(255) NOT NULL,
    `ExternalOrderId` varchar(255) NULL,
    `ExternalOwnerId` varchar(255) NULL,
    `CustomerName` varchar(255) NOT NULL,
    `ContactNumber` varchar(255) NOT NULL,
    `DeliveryAddress` varchar(600) NOT NULL,
    `Latitude` double NULL,
    `Longitude` double NULL,
    `RequestedDate` datetime(6) NOT NULL,
    `GeneratorName` varchar(255) NULL,
    `DispatchLocation` varchar(255) NULL,
    `DistanceKm` decimal(14,3) NULL,
    `RequestedLitres` decimal(14,3) NOT NULL,
    `ApprovedLitres` decimal(14,3) NOT NULL,
    `DeliveredLitres` decimal(14,3) NOT NULL,
    `PricePerLitre` decimal(14,4) NOT NULL,
    `DeliveryFee` decimal(14,2) NOT NULL,
    `UsdToLbp` decimal(14,2) NOT NULL,
    `Total` decimal(14,2) NOT NULL,
    `Status` varchar(255) NOT NULL,
    `TankId` varchar(255) NULL,
    `WarehouseId` varchar(255) NULL,
    `DecisionReason` varchar(500) NULL,
    `DecidedAt` datetime(6) NULL,
    `AcknowledgedLitres` decimal(14,3) NOT NULL,
    `AcknowledgedAt` datetime(6) NULL,
    `CancellationRequested` tinyint(1) NOT NULL,
    `DeliveryFeeInvoiced` tinyint(1) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_Order_Amounts` CHECK (RequestedLitres > 0 AND ApprovedLitres >= 0 AND DeliveredLitres >= 0 AND DeliveredLitres <= ApprovedLitres AND PricePerLitre > 0 AND DeliveryFee >= 0 AND Total >= 0),
    CONSTRAINT `FK_diesel_orders_customers_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `customers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_diesel_orders_diesel_tanks_TankId` FOREIGN KEY (`TankId`) REFERENCES `diesel_tanks` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `deliveries` (
    `Id` varchar(36) NOT NULL,
    `OrderId` varchar(255) NOT NULL,
    `TruckId` varchar(255) NOT NULL,
    `DriverId` varchar(255) NOT NULL,
    `WarehouseId` varchar(255) NOT NULL,
    `TankId` varchar(255) NOT NULL,
    `ScheduledAt` datetime(6) NOT NULL,
    `ScheduledUntil` datetime(6) NOT NULL,
    `PlannedLitres` decimal(14,3) NOT NULL,
    `LoadedLitres` decimal(14,3) NOT NULL,
    `DeliveredLitres` decimal(14,3) NOT NULL,
    `ReturnedLitres` decimal(14,3) NOT NULL,
    `UnitCostSnapshot` decimal(14,4) NOT NULL,
    `Status` varchar(255) NOT NULL,
    `IsPrepared` tinyint(1) NOT NULL,
    `CompletedAt` datetime(6) NULL,
    `Notes` varchar(500) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_Delivery_Quantities` CHECK (PlannedLitres > 0 AND LoadedLitres >= 0 AND LoadedLitres <= PlannedLitres AND DeliveredLitres >= 0 AND DeliveredLitres <= LoadedLitres AND ReturnedLitres >= 0 AND ReturnedLitres <= LoadedLitres - DeliveredLitres),
    CONSTRAINT `FK_deliveries_asp_net_users_DriverId` FOREIGN KEY (`DriverId`) REFERENCES `asp_net_users` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_deliveries_delivery_trucks_TruckId` FOREIGN KEY (`TruckId`) REFERENCES `delivery_trucks` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_deliveries_diesel_orders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `diesel_orders` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_deliveries_diesel_tanks_TankId` FOREIGN KEY (`TankId`) REFERENCES `diesel_tanks` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `diesel_order_items` (
    `Id` varchar(36) NOT NULL,
    `OrderId` varchar(255) NOT NULL,
    `Description` varchar(255) NOT NULL,
    `QuantityLitres` decimal(14,3) NOT NULL,
    `PricePerLitre` decimal(14,4) NOT NULL,
    `Amount` decimal(14,2) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_diesel_order_items_diesel_orders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `diesel_orders` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `order_status_history` (
    `Id` varchar(36) NOT NULL,
    `OrderId` varchar(255) NOT NULL,
    `Status` varchar(255) NOT NULL,
    `EmployeeId` varchar(255) NOT NULL,
    `Note` varchar(500) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_order_status_history_diesel_orders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `diesel_orders` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `stock_reservations` (
    `Id` varchar(36) NOT NULL,
    `OrderId` varchar(255) NOT NULL,
    `TankId` varchar(255) NOT NULL,
    `RemainingLitres` decimal(14,3) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_Reservation_Positive` CHECK (RemainingLitres >= 0),
    CONSTRAINT `FK_stock_reservations_diesel_orders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `diesel_orders` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_stock_reservations_diesel_tanks_TankId` FOREIGN KEY (`TankId`) REFERENCES `diesel_tanks` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `invoices` (
    `Id` varchar(36) NOT NULL,
    `Number` varchar(255) NOT NULL,
    `OrderId` varchar(255) NOT NULL,
    `DeliveryId` varchar(255) NOT NULL,
    `CustomerId` varchar(255) NOT NULL,
    `CustomerName` varchar(255) NOT NULL,
    `DeliveryAddress` varchar(600) NOT NULL,
    `QuantityLitres` decimal(14,3) NOT NULL,
    `PricePerLitre` decimal(14,4) NOT NULL,
    `DeliveryFee` decimal(14,2) NOT NULL,
    `Total` decimal(14,2) NOT NULL,
    `PaidAmount` decimal(14,2) NOT NULL,
    `CreditedAmount` decimal(14,2) NOT NULL,
    `UsdToLbp` decimal(14,2) NOT NULL,
    `Status` varchar(255) NOT NULL,
    `DueAt` datetime(6) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_Invoice_Amounts` CHECK (Total >= 0 AND CreditedAmount >= 0 AND CreditedAmount <= Total AND PaidAmount >= 0 AND PaidAmount <= Total - CreditedAmount),
    CONSTRAINT `FK_invoices_customers_CustomerId` FOREIGN KEY (`CustomerId`) REFERENCES `customers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_invoices_deliveries_DeliveryId` FOREIGN KEY (`DeliveryId`) REFERENCES `deliveries` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_invoices_diesel_orders_OrderId` FOREIGN KEY (`OrderId`) REFERENCES `diesel_orders` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `payments` (
    `Id` varchar(36) NOT NULL,
    `InvoiceId` varchar(255) NOT NULL,
    `OrderId` varchar(255) NOT NULL,
    `CustomerId` varchar(255) NOT NULL,
    `AttemptId` varchar(255) NOT NULL,
    `Amount` decimal(14,2) NOT NULL,
    `Method` varchar(255) NOT NULL,
    `Outcome` varchar(255) NOT NULL,
    `Kind` varchar(255) NOT NULL,
    `OriginalPaymentId` varchar(255) NULL,
    `EmployeeId` varchar(255) NOT NULL,
    `Note` varchar(500) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `Version` bigint NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `CK_Payment_Positive` CHECK (Amount > 0),
    CONSTRAINT `FK_payments_invoices_InvoiceId` FOREIGN KEY (`InvoiceId`) REFERENCES `invoices` (`Id`) ON DELETE RESTRICT
);


CREATE INDEX `IX_asp_net_role_claims_RoleId` ON `asp_net_role_claims` (`RoleId`);


CREATE UNIQUE INDEX `RoleNameIndex` ON `asp_net_roles` (`NormalizedName`);


CREATE INDEX `IX_asp_net_user_claims_UserId` ON `asp_net_user_claims` (`UserId`);


CREATE INDEX `IX_asp_net_user_logins_UserId` ON `asp_net_user_logins` (`UserId`);


CREATE INDEX `IX_asp_net_user_roles_RoleId` ON `asp_net_user_roles` (`RoleId`);


CREATE INDEX `EmailIndex` ON `asp_net_users` (`NormalizedEmail`);


CREATE INDEX `IX_asp_net_users_WarehouseId` ON `asp_net_users` (`WarehouseId`);


CREATE UNIQUE INDEX `UserNameIndex` ON `asp_net_users` (`NormalizedUserName`);


CREATE INDEX `IX_customer_addresses_CustomerId` ON `customer_addresses` (`CustomerId`);


CREATE UNIQUE INDEX `IX_customers_Source_ExternalOwnerId` ON `customers` (`Source`, `ExternalOwnerId`);


CREATE UNIQUE INDEX `IX_customers_UserId` ON `customers` (`UserId`);


CREATE INDEX `IX_deliveries_DriverId_ScheduledAt` ON `deliveries` (`DriverId`, `ScheduledAt`);


CREATE INDEX `IX_deliveries_OrderId` ON `deliveries` (`OrderId`);


CREATE INDEX `IX_deliveries_TankId` ON `deliveries` (`TankId`);


CREATE INDEX `IX_deliveries_TruckId_ScheduledAt` ON `deliveries` (`TruckId`, `ScheduledAt`);


CREATE INDEX `IX_delivery_trucks_DefaultDriverId` ON `delivery_trucks` (`DefaultDriverId`);


CREATE UNIQUE INDEX `IX_delivery_trucks_PlateNumber` ON `delivery_trucks` (`PlateNumber`);


CREATE INDEX `IX_diesel_order_items_OrderId` ON `diesel_order_items` (`OrderId`);


CREATE INDEX `IX_diesel_orders_CustomerId_CreatedAt` ON `diesel_orders` (`CustomerId`, `CreatedAt`);


CREATE UNIQUE INDEX `IX_diesel_orders_Number` ON `diesel_orders` (`Number`);


CREATE UNIQUE INDEX `IX_diesel_orders_Source_ExternalOrderId` ON `diesel_orders` (`Source`, `ExternalOrderId`);


CREATE INDEX `IX_diesel_orders_TankId` ON `diesel_orders` (`TankId`);


CREATE INDEX `IX_diesel_tanks_WarehouseId` ON `diesel_tanks` (`WarehouseId`);


CREATE INDEX `IX_inventory_movements_TankId` ON `inventory_movements` (`TankId`);


CREATE INDEX `IX_inventory_movements_WarehouseId_CreatedAt` ON `inventory_movements` (`WarehouseId`, `CreatedAt`);


CREATE INDEX `IX_invoices_CustomerId` ON `invoices` (`CustomerId`);


CREATE UNIQUE INDEX `IX_invoices_DeliveryId` ON `invoices` (`DeliveryId`);


CREATE UNIQUE INDEX `IX_invoices_Number` ON `invoices` (`Number`);


CREATE INDEX `IX_invoices_OrderId` ON `invoices` (`OrderId`);


CREATE UNIQUE INDEX `IX_number_sequences_Series` ON `number_sequences` (`Series`);


CREATE INDEX `IX_order_status_history_OrderId` ON `order_status_history` (`OrderId`);


CREATE INDEX `IX_outbox_messages_PublishedAt_CreatedAt` ON `outbox_messages` (`PublishedAt`, `CreatedAt`);


CREATE UNIQUE INDEX `IX_payments_AttemptId` ON `payments` (`AttemptId`);


CREATE INDEX `IX_payments_InvoiceId` ON `payments` (`InvoiceId`);


CREATE UNIQUE INDEX `IX_stock_reservations_OrderId` ON `stock_reservations` (`OrderId`);


CREATE INDEX `IX_stock_reservations_TankId` ON `stock_reservations` (`TankId`);

CREATE TABLE IF NOT EXISTS `__EFMigrationsHistory` (`MigrationId` varchar(150) NOT NULL,`ProductVersion` varchar(32) NOT NULL,PRIMARY KEY (`MigrationId`));
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261116080310_InitialDieselSupply','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261116082049_DurableNotificationDispatch','10.0.14');
INSERT IGNORE INTO `__EFMigrationsHistory` VALUES ('20261122090529_DistancePricing','10.0.14');
