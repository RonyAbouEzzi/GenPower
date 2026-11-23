using QuestPDF.Infrastructure;
namespace GenPower.Documents;

internal static class PdfFonts
{
    static PdfFonts()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        using var font = typeof(PdfFonts).Assembly.GetManifestResourceStream("GenPower.Documents.Fonts.NotoSansArabic.ttf");
        if (font is not null)
            QuestPDF.Drawing.FontManager.RegisterFontFromStream(font);
    }
    public static void EnsureRegistered()
    {
    }
}
