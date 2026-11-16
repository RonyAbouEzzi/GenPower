using GenPower.Documents;
namespace DieselManagement.Tests;
public sealed class DocumentTests
{
    [Fact]public void Delivered_invoice_with_credit_renders_as_a_pdf(){var data=new BusinessInvoice("DieselFlow","DF-000001","شركة الطاقة","Beirut, Lebanon","+96170123456",DateTime.UtcNow,DateTime.UtcNow.AddDays(15),"Paid",600,1.2m,20,740,40,700,89500,"ORD-000001");var pdf=new BusinessDocumentRenderer().Invoice(data);Assert.True(pdf.Length>2000);Assert.Equal("%PDF",System.Text.Encoding.ASCII.GetString(pdf,0,4));}
    [Fact]public void Multi_row_operational_report_renders_as_a_pdf(){var rows=Enumerable.Range(1,100).Select(i=>new object[]{"2026-11",$"ORD-{i}","Customer",1000m,1200m}).ToArray();var pdf=new BusinessDocumentRenderer().Report("Monthly sales","November 2026",["Month","Order","Customer","Litres","USD"],rows,"Recorded transactions");Assert.True(pdf.Length>2000);}
}
