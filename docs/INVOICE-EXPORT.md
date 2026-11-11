# Invoice presentation and PDF export

Both MVC applications show the same paper invoice layout: supplier and invoice reference, resident contact details, billing period and dates, plan, a table of electricity and Maintenance charges, invoice total, amount paid, and remaining balance. The English layout follows the table and payment-summary structure of the supplied generator-platform reference. It includes only amounts stored by GenPower; it does not introduce VAT, exchange rates, or carried-forward balances.

Download PDF calls the authenticated `GET /Invoices/Download/{id}` action and receives an `application/pdf` attachment with a safe filename. Client checks the resident identity when retrieving the invoice; Admin uses its existing owner-filtered repository and role authorization. Missing and inaccessible invoices return 404. Downloads disable response caching and never change invoice or payment records.

Each app's `InvoiceDocumentService` maps local data into `GenPower.Documents.InvoiceDocument`. Financial fields, readings, plan name and Maintenance always come from the issued invoice, not the current plan catalogue. Contact details come from the current local resident profile. On Client, generator labels are shown only when a local subscription with the invoice's subscription ID is available. Older invoice amounts remain exportable after the resident changes connections.

`GenPower.Documents` is a class library, not another application or database. It uses [QuestPDF 2026.9.1](https://www.nuget.org/packages/QuestPDF/2026.9.1) with the [Community license for this learning project](https://www.questpdf.com/license/guide.html). It embeds an OFL-licensed Noto Sans Arabic font alongside QuestPDF's bundled Latin font, so Arabic names do not depend on installed Windows fonts. The font license is in `src/GenPower.Documents/Fonts/OFL.txt`. No API key, browser automation, external PDF service, or invoice database migration is needed.

# Direct plan submission

Review your choice offers Submit for approval as its main action, with Save draft as an alternative. Direct submission validates the selected plan and generator, saves a new request or updates the owned draft, marks it submitted, and writes the existing PlanChangeRequested outbox message in one database transaction. The customer profile row lock and unique active-submission key prevent repeated or concurrent clicks from creating multiple pending requests. Activation still requires the generator owner's approval.
