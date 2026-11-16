> Structure update requested by the project owner: use one MVC project named `Genpower.clientapp` for all GenPower features and one MVC project named `diesel.adminapp` for the supplier. The layered project names in the original brief below are superseded; those classes are included in the single supplier MVC project.

# Diesel system brief

The project owner clarified on 16 November 2026 that both systems use MySQL, EF Core and MySQL Workbench. This overrides the SQL Server references in the supplied brief.

Project: Diesel Supply Management System in Lebanon

1. Project Overview

Develop a complete, modern, professional web application called Diesel Supply Management System in Lebanon.

The application represents an independent diesel distribution company that sells diesel to individual customers and generator owners throughout Lebanon.

The system must manage diesel inventory, customer orders, pricing, deliveries, invoices, payments, employees, notifications and reports.

It must also communicate asynchronously with a separate Generator Management Platform in Lebanon through RabbitMQ.

Both applications must operate independently, have separate databases and exchange information exclusively through RabbitMQ.

The system must be fully functional, responsive, secure and suitable for real-world business operations.
1. Technologies Used

Use the exact same technologies, frameworks, libraries, architecture, and development standards already used in the Client Application (Generator Management Platform in Lebanon).

Maintain consistency between both applications in terms of frontend design, backend development, database integration, authentication, authorization, project structure, and coding practices.

Both applications must have independent databases and operate separately, while communicating asynchronously through RabbitMQ using shared message contracts.

Do not introduce different technologies unless they are necessary for a specific required feature.

Role 3: Warehouse Employee

The Warehouse Employee manages physical diesel inventory.

Features:

* View assigned warehouse dashboard
* View diesel storage tanks
* Record incoming diesel quantities
* Record outgoing diesel quantities
* Update measured tank levels
* View approved orders awaiting preparation
* Prepare diesel quantities for delivery
* Record stock adjustments with reasons
* View stock movement history
* Receive low-stock alerts

The Warehouse Employee cannot change selling prices, approve customer orders or manage users.

Role 4: Delivery Driver

The Delivery Driver handles assigned diesel deliveries.

Features:

* View personal dashboard
* View assigned deliveries
* View customer information and delivery address
* View assigned truck
* View scheduled delivery dates
* Update delivery status:
    * Assigned
    * In Transit
    * Arrived
    * Delivered
    * Failed
* Record actual delivered quantity
* Add delivery notes
* Confirm completed deliveries
* View delivery history

Drivers must only access deliveries assigned to them.

Role 5: Client (Customer)

The Client is an individual or business purchasing diesel directly from the supplier.

Features:

* Register an account
* Log in and log out
* Manage personal information
* Add and manage delivery addresses
* View current diesel prices
* Place diesel orders
* Select required quantity in liters
* Select delivery address
* View estimated total cost
* View order status
* View scheduled delivery date
* View previous orders
* View and download invoices
* Make simulated online payments
* View payment history
* Confirm delivery receipt
* Receive real-time notifications

Customers can access only their own information.

1. Main Application Features

4.1 Dashboard

Provide a dashboard appropriate to each role.

Admin and Manager dashboards should include:

* Total available diesel stock
* Total customers
* Total orders
* Pending orders
* Approved orders
* Rejected orders
* Completed deliveries
* Total sales
* Monthly revenue
* Outstanding payments
* Low-stock alerts
* Sales charts
* Inventory charts
* Recent activities

4.2 Diesel Inventory Management

Implement complete inventory management.

Features:

* Add, edit and deactivate diesel storage tanks
* Define tank capacity in liters
* Track current diesel quantity
* Record incoming stock
* Record outgoing stock
* Track available and reserved quantities
* Record stock adjustments
* Set minimum stock thresholds
* Generate low-stock alerts
* View stock movement history
* Prevent negative inventory
* Prevent quantities from exceeding tank capacity

Every stock movement must be recorded with its quantity, type, timestamp and responsible employee.

4.3 Diesel Order Management

Manage orders placed by both direct customers and generator owners.

Features:

* Create diesel orders
* Receive external orders through RabbitMQ
* View order details
* View requested diesel quantity
* View delivery address
* Calculate order cost
* Approve orders
* Reject orders with a reason
* Reserve inventory for approved orders
* Cancel eligible orders
* Track order history
* Search and filter orders

Order statuses:

* Pending
* Approved
* Rejected
* Scheduled
* In Transit
* Delivered
* Cancelled

All status changes must be recorded.

4.4 Delivery Management

Features:

* Register delivery trucks
* Manage driver information
* Assign trucks to drivers
* Assign orders to drivers
* Schedule delivery dates
* View scheduled deliveries
* Track delivery status
* Record delivered quantities
* Confirm delivery completion
* Handle failed deliveries
* View delivery history

Ensure that assigned trucks have sufficient capacity for their delivery loads.

4.5 Customer Management

Features:

* Manage direct customer accounts
* Maintain external generator owner customer records
* View customer profiles
* Manage delivery addresses
* View customer orders
* View purchase history
* View invoices
* View outstanding balances
* View payment history
* Search and filter customers

Generator owners ordering through the Generator Management Platform must not be required to create another login in the Diesel Management System.

External customer records should be created or linked automatically when orders arrive through RabbitMQ.

4.6 Pricing Management

Features:

* Set diesel price per liter
* Update diesel selling prices
* Configure delivery charges
* Calculate order totals
* View price history
* Apply approved price changes to new orders
* Preserve the agreed price on existing orders
* Allow only authorized employees to change prices

Order total:

Total = (Diesel Quantity × Price per Liter) + Delivery Fee

Support USD as the primary currency and optional LBP display using a configurable exchange rate.

4.7 Billing & Payment Management

Features:

* Generate invoices
* Assign unique invoice numbers
* Calculate invoice totals
* View invoice details
* Download PDF invoices
* Record cash payments
* Process simulated online payments
* Track partial payments
* Track unpaid balances
* View customer payment history
* Generate payment reports

Payment statuses:

* Unpaid
* Partially Paid
* Paid
* Refunded

Avoid duplicate invoices or payments when RabbitMQ messages are delivered more than once.

4.8 Reports & Analytics

Implement reports including:

* Daily diesel sales
* Monthly diesel sales
* Revenue reports
* Profit estimates based on recorded inventory costs
* Diesel inventory reports
* Stock movement reports
* Customer purchase reports
* Pending orders reports
* Delivery performance reports
* Outstanding payments reports
* Diesel demand forecasts

Include:

* Date filters
* Customer filters
* Status filters
* Charts using Chart.js
* Export to PDF
* Export to Excel

4.9 User & Role Management

Features:

* Secure login
* Customer registration
* Admin-managed employee accounts
* Role-based authorization
* Password hashing
* Password validation
* Account activation and deactivation
* Profile management
* Unauthorized access protection
* Secure session management
* Audit logs

Enforce permissions on the backend, not only by hiding frontend buttons.

1. RabbitMQ Integration

The Diesel Management System must communicate with the separate Generator Management Platform.

Architecture

Application 1:
Generator Management Platform

* Its own ASP.NET Core backend
* Its own database
* Roles: Admin, Generator Owner, Collector, Subscriber

Application 2:
Diesel Supply Management System

* Its own ASP.NET Core backend
* Its own database
* Roles: Admin, Manager, Warehouse Employee, Delivery Driver, Client

Communication:

* RabbitMQ
* Shared .NET message contracts library
* Topic exchange
* Durable queues
* Routing keys
* BackgroundService consumers

The applications must never share a database or communicate directly through HTTP APIs.

Messages: Generator Platform → Diesel System

DieselOrderPlaced

* MessageId
* OrderId
* GeneratorOwnerId
* CustomerName
* ContactNumber
* QuantityLiters
* DeliveryAddress
* RequestedDate
* Timestamp

DieselOrderCancellationRequested

* MessageId
* OrderId
* CancellationReason
* Timestamp

DieselPaymentRecorded

* MessageId
* OrderId
* PaymentId
* Amount
* PaymentMethod
* Timestamp

DieselDeliveryAcknowledged

* MessageId
* OrderId
* ReceivedQuantity
* ConfirmationTimestamp

Messages: Diesel System → Generator Platform

DieselOrderApproved

* MessageId
* OrderId
* ApprovedQuantity
* PricePerLiter
* DeliveryFee
* TotalAmount
* Timestamp

DieselOrderRejected

* MessageId
* OrderId
* RejectionReason
* Timestamp

DieselDeliveryScheduled

* MessageId
* OrderId
* ScheduledDate
* DeliveryStatus
* Timestamp

DieselDelivered

* MessageId
* OrderId
* DeliveredQuantity
* DeliveryTimestamp

DieselOrderCancelled

* MessageId
* OrderId
* CancellationStatus
* Timestamp

RabbitMQ Reliability

Implement:

* Durable queues
* Persistent messages
* Manual acknowledgements
* Retry handling
* Dead-letter queues
* Duplicate message detection
* Idempotent message processing
* Message logging
* Background consumers
* Transactional Outbox pattern where appropriate

When one application is offline, messages must remain queued and be processed after it becomes available again.

Full Integration Example

1. A generator owner places an order for 1,000 liters through the Generator Platform.
2. The Generator Platform saves the order locally.
3. It publishes a DieselOrderPlaced message.
4. RabbitMQ routes the message to the Diesel System.
5. The Diesel System creates the order in its database.
6. The Manager reviews and approves the order.
7. The Diesel System publishes DieselOrderApproved.
8. The Generator Platform updates the order status.
9. The Manager schedules delivery and assigns a driver.
10. The Diesel System publishes DieselDeliveryScheduled.
11. The driver delivers the diesel.
12. The Diesel System records the actual delivered quantity and publishes DieselDelivered.
13. The Generator Platform updates the owner’s order information.
14. The generator owner confirms receipt.
15. The Generator Platform publishes DieselDeliveryAcknowledged.
16. Both applications update their respective business records.

Handle failures, cancellations, duplicate messages and partial deliveries correctly.

1. Advanced Features

6.1 SignalR Notifications

Implement real-time notifications for:

* New diesel orders
* Order approvals
* Order rejections
* Delivery scheduling
* Delivery status changes
* Completed deliveries
* Low inventory
* Payment confirmations

Notifications must appear without refreshing the page.

6.2 AI Diesel Demand Forecasting

Integrate an external AI or forecasting API.

Features:

* Analyze historical diesel sales
* Estimate future diesel demand
* Predict inventory shortages
* Suggest inventory replenishment quantities
* Display forecast charts

Show forecasts as estimates, not guaranteed predictions. Provide sensible behavior when the external API is unavailable.

6.3 Simulated Payment Gateway

Implement a payment simulation supporting:

* Successful payments
* Failed payments
* Pending payments
* Payment confirmation
* Payment history

Payment results must update the correct invoices and orders.

For generator-platform orders, relevant payment events must also be communicated through RabbitMQ.

6.4 Audit Logs

Track:

* User logins
* Order approvals and rejections
* Inventory modifications
* Price changes
* Payment updates
* Delivery changes
* RabbitMQ message failures

1. Database Design

Use SQL Server and Entity Framework Core.

Create appropriate tables for:

* Users
* Roles
* Customers
* CustomerAddresses
* DieselTanks
* InventoryMovements
* DieselOrders
* DieselOrderItems
* OrderStatusHistory
* Deliveries
* DeliveryTrucks
* Invoices
* Payments
* DieselPrices
* Notifications
* AuditLogs
* IncomingMessages
* OutboxMessages

Define proper relationships, primary keys, foreign keys, indexes and constraints.

Use database transactions for critical inventory, order and payment operations.

1. User Interface Requirements

Build a modern, responsive business application.

Design requirements:

* Professional admin dashboard
* Sidebar navigation
* Top navigation bar
* Responsive desktop and mobile layouts
* Consistent colors and typography
* Tables with search, sorting and pagination
* Clear forms and validation messages
* Confirmation dialogs
* Loading indicators
* Status badges
* Real-time notifications
* Charts and statistics
* Accessible interface components

Use a visual identity inspired by industrial energy and diesel logistics.

Suggested palette:

* Dark Navy: #14213D
* Amber: #FCA311
* White: #FFFFFF
* Light Gray: #F5F6FA

The Client dashboard should be simpler than the employee dashboards and optimized for ordering diesel and tracking deliveries.

1. Project Structure

Organize the Visual Studio solution using:

* DieselManagement.Web
* DieselManagement.Application
* DieselManagement.Domain
* DieselManagement.Infrastructure
* Shared.Contracts

Include:

* Controllers
* Models
* Views
* ViewModels
* DTOs
* Services
* Repositories
* DbContext
* Entity Framework Core migrations
* RabbitMQ publishers
* RabbitMQ consumers
* SignalR hubs
* Authorization policies
* Validation
* Logging
* Configuration

Use dependency injection and asynchronous methods where appropriate.

1. Testing Requirements

Test:

* Authentication and authorization
* CRUD operations
* Inventory calculations
* Order approval and rejection
* Delivery workflows
* Invoice generation
* Payment processing
* RabbitMQ publishing and consuming
* Duplicate message handling
* Failed message retries
* Offline application scenarios
* SignalR notifications
* Report generation

Include unit tests for important business logic and message handlers.

1. Expected Deliverables

Provide:

* Complete Visual Studio solution
* Working ASP.NET Core MVC application
* SQL Server database with migrations
* Five functional user roles
* Role-specific dashboards
* Complete diesel inventory management
* Complete order and delivery workflows
* Customer ordering interface
* Invoice and payment management
* Reports and analytics
* RabbitMQ publishers and consumers
* Shared message contracts
* SignalR notifications
* External AI API integration
* Simulated payment gateway
* Docker Compose configuration where practical
* Setup and execution instructions
* Architecture diagram
* RabbitMQ message catalogue
* Testing instructions

1. Important Development Rules

* Implement real functionality, not static demonstration pages.
* All buttons, forms, filters and actions must work.
* Use the database for persistent business information.
* Apply proper backend authorization.
* Never expose sensitive configuration values.
* Avoid duplicate orders, invoices and payments.
* Handle insufficient diesel stock correctly.
* Prevent unauthorized inventory changes.
* Maintain consistent order and inventory states.
* Use RabbitMQ for all communication between the two applications.
* Keep the Diesel System fully functional even when the Generator Platform is offline.
* Ensure direct customers can order without using the Generator Platform.
* Provide clean, maintainable and well-organized code.

Final Objective: Build a complete Diesel Supply Management System that operates independently as a real diesel distribution business in Lebanon, while integrating asynchronously with the Generator Management Platform through RabbitMQ. The architecture must clearly demonstrate distributed systems, ASP.NET Core MVC, Entity Framework Core, role-based access control, reliable messaging, real-time notifications and reporting.
