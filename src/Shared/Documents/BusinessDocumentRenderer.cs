using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
namespace GenPower.Documents;

public sealed record BusinessInvoice(string Supplier, string Number, string Customer, string Address, string Phone, DateTime Issued, DateTime Due, string Status, decimal Litres, decimal Rate, decimal Fee, decimal Total, decimal Credit, decimal Paid, decimal UsdToLbp, string OrderNumber);
public sealed class BusinessDocumentRenderer
{
    static BusinessDocumentRenderer() => PdfFonts.EnsureRegistered();
    public byte[] Invoice(BusinessInvoice i) => Document.Create(doc => doc.Page(p =>
    {
        p.Size(PageSizes.A4);
        p.Margin(40);
        p.DefaultTextStyle(s => s.FontFamily("Lato", "Noto Sans Arabic").FontSize(10).FontColor("#14213D"));
        p.Content().Column(c =>
        {
            c.Spacing(22);
            c.Item().BorderBottom(3).BorderColor("#FCA311").PaddingBottom(18).Row(r => { r.RelativeItem().Column(x => { x.Item().Text(i.Supplier).FontSize(26).Bold(); x.Item().Text("Diesel supply · Lebanon"); }); r.RelativeItem().AlignRight().Column(x => { x.Item().Text("INVOICE").FontSize(22).Bold(); x.Item().Text(i.Number); x.Item().Text(i.Status.ToUpperInvariant()).SemiBold(); }); });
            c.Item().Row(r => { r.RelativeItem().Column(x => { x.Item().Text("BILL TO").FontSize(8); x.Item().Text(i.Customer).FontSize(13).Bold(); x.Item().Text(i.Address); x.Item().Text(i.Phone); }); r.RelativeItem().AlignRight().Column(x => { x.Item().Text($"Issued: {i.Issued:dd MMM yyyy}"); x.Item().Text($"Due: {i.Due:dd MMM yyyy}"); x.Item().Text("Order: " + i.OrderNumber); }); });
            c.Item().Table(t => { t.ColumnsDefinition(x => { x.RelativeColumn(3); x.RelativeColumn(); x.RelativeColumn(); x.RelativeColumn(); }); t.Header(x => { foreach (var h in new[] { "Description", "Litres", "Rate USD", "Amount USD" }) x.Cell().Background("#14213D").Padding(9).Text(h).FontColor(Colors.White).FontSize(9); }); foreach (var value in new[] { "Delivered diesel", i.Litres.ToString("#,##0.###"), i.Rate.ToString("0.####"), (i.Total - i.Fee).ToString("N2"), "Delivery fee", "—", "—", i.Fee.ToString("N2") }) t.Cell().BorderBottom(1).BorderColor("#E5E7EB").Padding(10).Text(value); });
            c.Item().AlignRight().Width(240).Column(x => { Amount(x, "Invoice total", i.Total); Amount(x, "Credits / refunds", i.Credit); Amount(x, "Net amount paid", i.Paid); x.Item().PaddingTop(8).BorderTop(2).BorderColor("#14213D").PaddingTop(8).Text($"Balance due     {Math.Max(0, i.Total - i.Credit - i.Paid):N2} USD").FontSize(15).Bold(); if (i.UsdToLbp > 0) x.Item().Text($"Indicative balance: {Math.Max(0, i.Total - i.Credit - i.Paid) * i.UsdToLbp:N0} LBP").FontSize(9); });
            c.Item().Text("This invoice records the actual quantity delivered. The agreed unit price and exchange rate are preserved. Payment simulation is for testing and does not charge a bank card.").FontSize(9).FontColor("#64748B");
        });
        p.Footer().AlignCenter().Text("DieselFlow · " + i.Number).FontSize(8);
    })).GeneratePdf();
    private static void Amount(ColumnDescriptor c, string label, decimal value) => c.Item().PaddingBottom(7).Row(r => { r.RelativeItem().Text(label); r.ConstantItem(100).AlignRight().Text(value.ToString("N2") + " USD"); });
    public byte[] Report(string title, string period, string[] headers, object[][] rows, string note, string brand = "DieselFlow") =>
        Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(28);
            page.DefaultTextStyle(style => style.FontFamily("Lato", "Noto Sans Arabic").FontSize(8));
            page.Header().PaddingBottom(15).Column(header =>
            {
                header.Item().Text($"{brand} / {title}").FontSize(20).Bold();
                header.Item().Text(period);
            });
            page.Content().Column(content =>
            {
                content.Item().PaddingBottom(12).Text(note);
                content.Item().Table(table =>
                {
                    table.ColumnsDefinition(columns => { foreach (var _ in headers) columns.RelativeColumn(); });
                    table.Header(header =>
                    {
                        foreach (var text in headers)
                            header.Cell().Background("#14213D").Padding(5).Text(text).FontColor(Colors.White);
                    });
                    foreach (var row in rows)
                        foreach (var value in row)
                            table.Cell().BorderBottom(.5f).BorderColor("#D5DAE3").Padding(4)
                                .Text(value is decimal number ? number.ToString("N2") : value?.ToString() ?? "");
                });
            });
            page.Footer().AlignRight().Text(text => { text.Span("Page "); text.CurrentPageNumber(); });
        })).GeneratePdf();
}
