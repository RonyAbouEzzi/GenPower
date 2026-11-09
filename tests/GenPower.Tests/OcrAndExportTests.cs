using GenPower.Admin.Integrations;
using GenPower.Admin.Reporting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using System.IO.Compression;
using System.Net;
using System.Text.Json;
using System.Xml.Linq;

namespace GenPower.Tests;

public sealed class OcrAndExportTests
{
    private const string Response = """{"readResult":{"blocks":[{"lines":[{"words":[{"text":"001100.5","confidence":0.98},{"text":"12345","confidence":0.8}]}]}]}}""";

    [Fact]
    public async Task Ocr_sends_binary_image_and_keeps_ambiguous_readings_as_suggestions()
    {
        var handler = new CaptureHandler();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ocr:Endpoint"] = "https://example.cognitiveservices.azure.com", ["Ocr:ApiKey"] = "test-key" }).Build();
        var service = new AzureMeterOcrService(new HttpClient(handler), config, NullLogger<AzureMeterOcrService>.Instance);
        var result = await service.ReadAsync([1, 2, 3], "image/png", default);
        Assert.Null(result.SuggestedValue);
        Assert.Contains("Multiple numbers", result.Status);
        Assert.Equal("test-key", handler.Key);
        Assert.Equal(new byte[] { 1, 2, 3 }, handler.Image);
        Assert.Contains("features=read", handler.Uri);
    }

    [Fact]
    public async Task Missing_api_configuration_does_not_fabricate_a_reading()
    {
        var service = new AzureMeterOcrService(new HttpClient(), new ConfigurationBuilder().Build(), NullLogger<AzureMeterOcrService>.Instance);
        var result = await service.ReadAsync([1], "image/png", default);
        Assert.Null(result.SuggestedValue);
        Assert.Contains("not configured", result.Status);
    }

    [Fact]
    public void Empty_ocr_response_requires_manual_entry()
    {
        using var json = JsonDocument.Parse("{}");
        Assert.Null(AzureMeterOcrService.Parse(json.RootElement).SuggestedValue);
    }

    [Fact]
    public void Excel_export_keeps_filtered_values_numeric_and_text_safe()
    {
        var report = new ReportResult("2026-11", "one-generator", "USD", [new("=2+2 & station", 35.17m, 10m, 25.17m, 5, 100)]);
        using var archive = new ZipArchive(new MemoryStream(ExcelReportExporter.Export(report)));
        using var stream = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var sheet = XDocument.Load(stream);
        XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        Assert.Empty(sheet.Descendants(ns + "f"));
        Assert.Contains(sheet.Descendants(ns + "v"), x => x.Value == "35.17");
        Assert.Contains(sheet.Descendants(ns + "t"), x => x.Value == "=2+2 & station");
        Assert.Equal(4, sheet.Descendants(ns + "row").Count());
    }

    private sealed class CaptureHandler : HttpMessageHandler
    {
        public string? Key
        {
            get; private set;
        }
        public string? Uri
        {
            get; private set;
        }
        public byte[]? Image
        {
            get; private set;
        }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Key = request.Headers.GetValues("Ocp-Apim-Subscription-Key").Single();
            Uri = request.RequestUri!.ToString();
            Image = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Response) };
        }
    }
}
