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


CREATE TABLE `fuel_orders` (
    `Id` varchar(36) NOT NULL,
    `OwnerId` varchar(36) NOT NULL,
    `GeneratorId` varchar(36) NULL,
    `GeneratorName` varchar(255) NULL,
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
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_fuel_payments_fuel_invoices_InvoiceId` FOREIGN KEY (`InvoiceId`) REFERENCES `fuel_invoices` (`Id`) ON DELETE RESTRICT
);


CREATE INDEX `IX_fuel_history_OrderId` ON `fuel_history` (`OrderId`);


CREATE UNIQUE INDEX `IX_fuel_invoices_Number` ON `fuel_invoices` (`Number`);


CREATE INDEX `IX_fuel_invoices_OrderId` ON `fuel_invoices` (`OrderId`);


CREATE INDEX `IX_fuel_orders_OwnerId_CreatedAt` ON `fuel_orders` (`OwnerId`, `CreatedAt`);


CREATE INDEX `IX_fuel_payments_InvoiceId` ON `fuel_payments` (`InvoiceId`);
