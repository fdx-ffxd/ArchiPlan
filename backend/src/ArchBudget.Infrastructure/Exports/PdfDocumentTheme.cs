using System.Globalization;
using System.Text;
using ArchBudget.Application.Projects;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace ArchBudget.Infrastructure.Exports;

internal enum PdfDocumentKind
{
    ClientBudget,
    ProfessionalBudget,
    WorkCertificate
}

internal static class PdfDocumentTheme
{
    public const string White = "#FFFFFF";
    public const string Surface = "#F4F4F4";
    public const string HeaderBg = "#EAEAEA";
    public const string BorderLight = "#CCCCCC";
    public const string BorderStrong = "#666666";
    public const string InkSecondary = "#333333";
    public const string InkPrimary = "#000000";
    public const string AccentDark = "#111111";

    public const string SansFont = "IBM Plex Sans";
    public const string MonoFont = "IBM Plex Mono";

    private static readonly CultureInfo ArCulture = CultureInfo.GetCultureInfo("es-AR");
    private static readonly object FontInitLock = new();
    private static bool _fontsRegistered;

    static PdfDocumentTheme()
    {
        EnsureInitialized();
    }

    public static void EnsureInitialized()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = false;

        if (_fontsRegistered)
        {
            return;
        }

        lock (FontInitLock)
        {
            if (_fontsRegistered)
            {
                return;
            }

            var assembly = typeof(PdfDocumentTheme).Assembly;
            foreach (var resourceName in assembly.GetManifestResourceNames()
                .Where(n => n.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n, StringComparer.Ordinal))
            {
                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream is not null)
                {
                    FontManager.RegisterFont(stream);
                }
            }

            _fontsRegistered = true;
        }
    }

    public static string FormatMoney(decimal amount, string currencyCode) =>
        $"{currencyCode} {amount.ToString("N2", ArCulture)}";

    public static string FormatQty(decimal quantity) =>
        quantity.ToString("N2", ArCulture);

    public static string FormatRate(decimal rate) =>
        rate.ToString("N4", ArCulture);

    public static string FormatFactor(decimal factor) =>
        factor.ToString("N6", ArCulture);

    public static string FormatPercent(decimal percent) =>
        $"{percent.ToString("N2", ArCulture)} %";

    public static void ComposeHeader(
        IContainer container,
        StudioProfileDto? studio,
        StoredLogoContent? logo,
        string documentTitle,
        string documentCode,
        string versionCode,
        DateTimeOffset generatedAtUtc,
        string? rightStampText = null,
        string? rightStampSubtext = null)
    {
        container.BorderBottom(1).BorderColor(InkPrimary).PaddingBottom(6).Column(col =>
        {
            col.Item().Row(row =>
            {
                if (logo is not null && logo.Bytes.Length > 0)
                {
                    row.ConstantItem(52).PaddingRight(8).AlignMiddle().Element(logoBox =>
                    {
                        RenderLogo(logoBox, logo);
                    });
                }

                row.RelativeItem().Column(left =>
                {
                    left.Item().Text(studio?.StudioName ?? "Estudio de Arquitectura")
                        .FontFamily(SansFont).FontSize(12).Bold().FontColor(InkPrimary);

                    var metaParts = new List<string>();
                    if (!string.IsNullOrWhiteSpace(studio?.ProfessionalLicense))
                    {
                        metaParts.Add($"Mat. {studio.ProfessionalLicense}");
                    }
                    if (!string.IsNullOrWhiteSpace(studio?.Address))
                    {
                        metaParts.Add(studio.Address);
                    }
                    if (!string.IsNullOrWhiteSpace(studio?.Phone))
                    {
                        metaParts.Add(studio.Phone);
                    }
                    if (!string.IsNullOrWhiteSpace(studio?.Email))
                    {
                        metaParts.Add(studio.Email);
                    }

                    if (metaParts.Count > 0)
                    {
                        left.Item().Text(string.Join("  ·  ", metaParts))
                            .FontFamily(SansFont).FontSize(7.5f).FontColor(InkSecondary);
                    }
                });

                if (!string.IsNullOrWhiteSpace(rightStampText))
                {
                    row.ConstantItem(145).Border(1.5f).BorderColor(InkPrimary).Background(Surface)
                        .Padding(5).AlignCenter().Column(stamp =>
                        {
                            stamp.Item().AlignCenter().Text(rightStampText)
                                .FontFamily(MonoFont).FontSize(11).Bold().FontColor(InkPrimary);
                            if (!string.IsNullOrWhiteSpace(rightStampSubtext))
                            {
                                stamp.Item().AlignCenter().Text(rightStampSubtext)
                                    .FontFamily(SansFont).FontSize(7).FontColor(InkSecondary);
                            }
                        });
                }
                else
                {
                    row.ConstantItem(150).AlignRight().Column(right =>
                    {
                        right.Item().AlignRight().Text(documentCode)
                            .FontFamily(MonoFont).FontSize(8.5f).Bold().FontColor(InkPrimary);
                        right.Item().AlignRight().Text($"Versión: {versionCode}")
                            .FontFamily(MonoFont).FontSize(7.5f).FontColor(InkSecondary);
                        right.Item().AlignRight().Text($"Emisión: {generatedAtUtc:yyyy-MM-dd}")
                            .FontFamily(MonoFont).FontSize(7.5f).FontColor(InkSecondary);
                    });
                }
            });

            col.Item().PaddingTop(4).Background(AccentDark).PaddingVertical(3).PaddingHorizontal(6).Row(bar =>
            {
                bar.RelativeItem().Text(documentTitle.ToUpperInvariant())
                    .FontFamily(SansFont).FontSize(9).Bold().FontColor(White);
                bar.ConstantItem(120).AlignRight().Text($"{documentCode} · {versionCode}")
                    .FontFamily(MonoFont).FontSize(8).FontColor(White);
            });
        });
    }

    public static void ComposeFooter(
        IContainer container,
        StudioProfileDto? studio,
        string versionCode,
        DateTimeOffset generatedAtUtc,
        PdfDocumentKind documentKind = PdfDocumentKind.ClientBudget)
    {
        var footerLegend = documentKind switch
        {
            PdfDocumentKind.ClientBudget => !string.IsNullOrWhiteSpace(studio?.DefaultFooterText)
                ? studio.DefaultFooterText
                : "Presupuesto técnico sujeto a condiciones comerciales y vigencia indicada.",
            PdfDocumentKind.ProfessionalBudget =>
                "Legajo técnico interno — Uso exclusivo del estudio de arquitectura y dirección de obra.",
            PdfDocumentKind.WorkCertificate =>
                "Certificado de obra emitido conforme a medición verificada y contrato vigente.",
            _ => "ArchiPlan · Documento técnico determinista."
        };

        container.BorderTop(0.5f).BorderColor(BorderStrong).PaddingTop(4).Row(row =>
        {
            row.RelativeItem().Text($"{footerLegend} · Versión {versionCode} · {generatedAtUtc:yyyy-MM-dd HH:mm} UTC")
                .FontFamily(SansFont).FontSize(7).FontColor(InkSecondary);

            row.ConstantItem(110).AlignRight().Text(text =>
            {
                text.DefaultTextStyle(s => s.FontFamily(MonoFont).FontSize(7.5f).FontColor(InkPrimary));
                text.Span("Página ");
                text.CurrentPageNumber();
                text.Span(" de ");
                text.TotalPages();
            });
        });
    }

    public static void ComposeSectionTitle(IContainer container, string code, string title)
    {
        container.PaddingTop(8).PaddingBottom(4).BorderBottom(1).BorderColor(InkPrimary).Row(row =>
        {
            row.ConstantItem(58).Background(InkPrimary).PaddingVertical(2).PaddingHorizontal(4)
                .AlignCenter().Text(code).FontFamily(MonoFont).FontSize(7.5f).Bold().FontColor(White);
            row.RelativeItem().PaddingLeft(6).AlignMiddle().Text(title.ToUpperInvariant())
                .FontFamily(SansFont).FontSize(9).Bold().FontColor(InkPrimary);
        });
    }

    public static IContainer TableHeaderCell(IContainer container) =>
        container.Border(0.5f).BorderColor(InkPrimary).Background(HeaderBg)
            .PaddingVertical(3).PaddingHorizontal(4);

    public static IContainer TableBodyCell(IContainer container) =>
        container.Border(0.5f).BorderColor(BorderLight).Background(White)
            .PaddingVertical(2.5f).PaddingHorizontal(4);

    public static IContainer TableSubtotalCell(IContainer container) =>
        container.Border(0.5f).BorderColor(BorderStrong).Background(Surface)
            .PaddingVertical(3).PaddingHorizontal(4);

    public static IContainer TableTotalCell(IContainer container) =>
        container.Border(1).BorderColor(InkPrimary).Background(AccentDark)
            .PaddingVertical(4).PaddingHorizontal(5);

    private static void RenderLogo(IContainer container, StoredLogoContent logo)
    {
        try
        {
            if (string.Equals(logo.ContentType, "image/svg+xml", StringComparison.OrdinalIgnoreCase))
            {
                var svgText = Encoding.UTF8.GetString(logo.Bytes);
                container.Height(36).Svg(svgText);
            }
            else
            {
                container.Height(36).Image(logo.Bytes).FitArea();
            }
        }
        catch (Exception)
        {
            // Fallback silently to monochrome studio text header if image stream cannot be decoded
        }
    }
}
