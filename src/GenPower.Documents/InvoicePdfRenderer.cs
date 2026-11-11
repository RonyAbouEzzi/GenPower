using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace GenPower.Documents;

public sealed class InvoicePdfRenderer
{
    private const string Ink = "#172727";
    private const string Muted = "#596666";
    private const string Line = "#B8C4C0";
    static InvoicePdfRenderer()
    {
        // This university learning project uses QuestPDF's Community license.
        QuestPDF.Settings.License = LicenseType.Community;
        using var font = typeof(InvoicePdfRenderer).Assembly.GetManifestResourceStream("GenPower.Documents.Fonts.NotoSansArabic.ttf");
        if (font is not null) QuestPDF.Drawing.FontManager.RegisterFontFromStream(font);
    }
    public byte[] Render(InvoiceDocument invoice)
    {
        var document = Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(36);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(s => s.FontFamily("Lato", "Noto Sans Arabic").FontSize(10).FontColor(Ink));
            page.Content().Border(1).BorderColor(Line).Padding(22).Column(column =>
            {
                column.Spacing(18);
                column.Item().BorderBottom(2).BorderColor(Ink).PaddingBottom(14).Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text("GenPower").FontSize(24).Bold();
                        c.Item().Text(invoice.GeneratorName ?? "Energy subscription").FontSize(10);
                        if (!string.IsNullOrWhiteSpace(invoice.ManagerName)) c.Item().Text(invoice.ManagerName).FontSize(9).FontColor(Muted);
                    });
                    row.RelativeItem().AlignRight().Column(c =>
                    {
                        c.Item().AlignRight().Text("INVOICE").FontSize(22).Bold();
                        c.Item().AlignRight().Text(invoice.Number).FontSize(9);
                        c.Item().PaddingTop(5).AlignRight().Text(invoice.Status.ToUpperInvariant()).FontSize(9).SemiBold().FontColor(invoice.Status == "Paid" ? "#176040" : Muted);
                    });
                });
                column.Item().Row(row =>
                {
                    row.RelativeItem().PaddingRight(16).Column(c =>
                    {
                        c.Spacing(4);
                        c.Item().Text("BILL TO").FontSize(8).FontColor(Muted).SemiBold();
                        c.Item().Text(invoice.CustomerName).FontSize(13).SemiBold();
                        if (!string.IsNullOrWhiteSpace(invoice.Address)) c.Item().Text(invoice.Address).FontSize(9);
                        if (!string.IsNullOrWhiteSpace(invoice.Phone)) c.Item().Text(invoice.Phone).FontSize(9);
                    });
                    row.RelativeItem().Column(c =>
                    {
                        c.Spacing(5);
                        Meta(c, "Billing period", invoice.PeriodLabel);
                        Meta(c, "Issue date", invoice.IssuedAt.ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture));
                        Meta(c, "Due date", invoice.DueDate.ToString("dd MMM yyyy", System.Globalization.CultureInfo.InvariantCulture));
                        if (invoice.IsMetered) Meta(c, "Meter number", invoice.MeterNumber ?? "-");
                    });
                });
                column.Item().Background("#F3F6F4").Padding(10).Column(c =>
                {
                    c.Item().Text(invoice.PlanName).SemiBold();
                    c.Item().Text($"{invoice.Amps} A  |  {(invoice.IsMetered ? "Metered" : "Fixed monthly")}" ).FontSize(9).FontColor(Muted);
                });
                column.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { c.RelativeColumn(1.9f); c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(1.1f); });
                    table.Header(header =>
                    {
                        foreach (var text in new[] { "Description", "Previous\nkWh", "Current\nkWh", "Usage\nkWh", "Rate\n" + invoice.Currency, "Amount\n" + invoice.Currency })
                            header.Cell().Element(HeaderCell).Text(text).FontSize(8).SemiBold();
                    });
                    table.Cell().Element(Cell).Text(invoice.IsMetered ? "Electricity" : "Fixed subscription");
                    table.Cell().Element(Cell).AlignRight().Text(invoice.IsMetered ? InvoiceDocument.Reading(invoice.PreviousReading) : "-");
                    table.Cell().Element(Cell).AlignRight().Text(invoice.IsMetered ? InvoiceDocument.Reading(invoice.CurrentReading) : "-");
                    table.Cell().Element(Cell).AlignRight().Text(invoice.IsMetered ? InvoiceDocument.Reading(invoice.Consumption) : "-");
                    table.Cell().Element(Cell).AlignRight().Text(invoice.IsMetered ? InvoiceDocument.Rate(invoice.UnitPrice) : InvoiceDocument.Money(invoice.FixedAmount ?? invoice.EnergyAmount));
                    table.Cell().Element(Cell).AlignRight().Text(InvoiceDocument.Money(invoice.EnergyAmount)).SemiBold();
                    table.Cell().Element(Cell).Text("Maintenance");
                    for (var i = 0; i < 3; i++) table.Cell().Element(Cell).AlignRight().Text("-");
                    table.Cell().Element(Cell).AlignRight().Text(InvoiceDocument.Money(invoice.Maintenance));
                    table.Cell().Element(Cell).AlignRight().Text(InvoiceDocument.Money(invoice.Maintenance)).SemiBold();
                });
                column.Item().AlignRight().Width(245).Column(c =>
                {
                    c.Spacing(7);
                    Amount(c, "Invoice total", invoice.Total, invoice.Currency, true);
                    Amount(c, "Amount paid", invoice.PaidAmount, invoice.Currency);
                    c.Item().BorderTop(1).BorderColor(Ink).PaddingTop(9).Row(row =>
                    {
                        row.RelativeItem().Text("Balance due").SemiBold();
                        row.RelativeItem().AlignRight().Text(InvoiceDocument.Money(invoice.BalanceDue) + " " + invoice.Currency).FontSize(14).Bold();
                    });
                });
                column.Item().BorderTop(1).BorderColor(Line).PaddingTop(10).Column(c =>
                {
                    c.Spacing(4);
                    c.Item().Text("The charges above use the rates recorded when this invoice was issued.").FontSize(8).FontColor(Muted);
                    c.Item().Text("Reference: " + invoice.Id).FontSize(7).FontColor(Muted);
                });
            });
            page.Footer().PaddingTop(10).AlignCenter().Text(text =>
            {
                text.DefaultTextStyle(s => s.FontSize(8).FontColor(Muted));
                text.Span("GenPower  |  Page "); text.CurrentPageNumber(); text.Span(" of "); text.TotalPages();
            });
        }));
        return document.GeneratePdf();
    }
    private static IContainer HeaderCell(IContainer c) => c.Background("#F3F6F4").Border(0.5f).BorderColor(Line).PaddingHorizontal(6).PaddingVertical(8);
    private static IContainer Cell(IContainer c) => c.Border(0.5f).BorderColor(Line).PaddingHorizontal(6).PaddingVertical(10).DefaultTextStyle(s => s.FontSize(9));
    private static void Meta(ColumnDescriptor c, string label, string value) => c.Item().Row(row =>
    { row.RelativeItem().Text(label).FontSize(9).FontColor(Muted); row.RelativeItem().AlignRight().Text(value).FontSize(9); });
    private static void Amount(ColumnDescriptor c, string label, decimal value, string currency, bool bold = false) => c.Item().Row(row =>
    {
        row.RelativeItem().Text(label).Style(bold ? TextStyle.Default.SemiBold() : TextStyle.Default);
        row.RelativeItem().AlignRight().Text(InvoiceDocument.Money(value) + " " + currency).Style(bold ? TextStyle.Default.SemiBold() : TextStyle.Default);
    });
}
