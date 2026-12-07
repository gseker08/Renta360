using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using Renta360.Contracts;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Api.Infrastructure;

public class CompanyOptions
{
    public string Name { get; set; } = "Renta360 Rent a Car";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? TaxOffice { get; set; }
    public string? TaxNumber { get; set; }

    /// <summary>Sözleşmenin genel şartları. Her madde ayrı satır.</summary>
    public List<string> Terms { get; set; } = new()
    {
        "Kiracı aracı teslim aldığı durumda, belirtilen tarih ve saatte iade etmeyi kabul eder.",
        "Geç iadede başlayan her 24 saat için günlük kira bedeli uygulanır.",
        "Araç teslim edildiği yakıt seviyesinde iade edilmelidir; eksik yakıt bedeli kiracıya yansıtılır.",
        "Kiralama süresince oluşan HGS/OGS geçiş ücretleri ve trafik cezaları kiracıya aittir.",
        "Teslim ve iade fotoğrafları bu sözleşmenin ekidir; iadede tespit edilen yeni hasarlar kiracıya bildirilir.",
        "Kiracı aracı alkollü veya ehliyetsiz kullanamaz, üçüncü kişilere kullandıramaz.",
    };
}

/// <summary>QuestPDF ile kira sözleşmesi PDF'i üretir (Community lisansı: yıllık cirosu 1 milyon $ altı işletmeler için ücretsiz).</summary>
public class ContractPdfGenerator
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private readonly CompanyOptions _company;
    private readonly IFileStorage _files;

    public ContractPdfGenerator(CompanyOptions company, IFileStorage files)
    {
        _company = company;
        _files = files;
    }

    public byte[] Generate(Rental r)
    {
        var v = r.Vehicle!;
        var c = r.Customer!;
        byte[]? signature = null;
        if (r.SignaturePath is not null)
        {
            using var s = _files.OpenRead(r.SignaturePath);
            if (s is not null) { using var ms = new MemoryStream(); s.CopyTo(ms); signature = ms.ToArray(); }
            if (signature is not null && InspectionService.DetectImageType(signature) != "image/png") signature = null;
        }

        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(32);
            page.DefaultTextStyle(t => t.FontSize(9.5f));

            page.Header().Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text(_company.Name).FontSize(15).Bold();
                    if (!string.IsNullOrWhiteSpace(_company.Address)) col.Item().Text(_company.Address);
                    var line = string.Join(" · ", new[]
                    {
                        _company.Phone,
                        string.IsNullOrWhiteSpace(_company.TaxOffice) ? null : $"V.D.: {_company.TaxOffice} {_company.TaxNumber}",
                    }.Where(x => !string.IsNullOrWhiteSpace(x)));
                    if (line.Length > 0) col.Item().Text(line);
                });
                row.ConstantItem(190).AlignRight().Column(col =>
                {
                    col.Item().AlignRight().Text("ARAÇ KİRALAMA SÖZLEŞMESİ").FontSize(11).Bold();
                    col.Item().AlignRight().Text($"No: {r.ContractNumber}");
                    col.Item().AlignRight().Text($"Tarih: {r.CreatedAt.ToString("dd.MM.yyyy", Tr)}");
                });
            });

            page.Content().PaddingVertical(12).Column(col =>
            {
                col.Spacing(10);
                col.Item().Row(row =>
                {
                    row.Spacing(10);
                    row.RelativeItem().Element(Box).Column(b =>
                    {
                        b.Item().Text("KİRACI").Bold();
                        b.Item().Text(c.FullName);
                        b.Item().Text(c.Type == CustomerType.Corporate ? $"Vergi No: {c.TaxNumber} ({c.TaxOffice})" : $"T.C. Kimlik No: {c.IdentityNumber}");
                        b.Item().Text($"Telefon: {c.Phone}");
                        if (c.DriverLicenseNumber is not null) b.Item().Text($"Ehliyet: {c.DriverLicenseNumber} ({Date(c.DriverLicenseDate)})");
                        if (c.Address is not null) b.Item().Text($"Adres: {c.Address}");
                    });
                    row.RelativeItem().Element(Box).Column(b =>
                    {
                        b.Item().Text("ARAÇ").Bold();
                        b.Item().Text($"{v.Plate} · {v.Brand} {v.Model} ({v.Year})");
                        b.Item().Text($"{v.FuelType.GetDisplayName()} · {v.Transmission.GetDisplayName()} · {v.Color}");
                        b.Item().Text($"Çıkış km: {r.PickupMileage?.ToString("N0", Tr) ?? "-"} · Yakıt: {r.PickupFuel?.GetDisplayName() ?? "-"}");
                        if (r.ReturnMileage is not null) b.Item().Text($"Dönüş km: {r.ReturnMileage?.ToString("N0", Tr)} · Yakıt: {r.ReturnFuel?.GetDisplayName()}");
                    });
                });

                col.Item().Element(Box).Table(t =>
                {
                    t.ColumnsDefinition(cd => { cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); });
                    Cell(t, "Alış", true); Cell(t, $"{DateTime(r.StartDate)}\n{r.PickupLocation}");
                    Cell(t, "Dönüş", true); Cell(t, $"{DateTime(r.ActualReturnDate ?? r.EndDate)}\n{r.ReturnLocation}");
                    Cell(t, "Günlük ücret", true); Cell(t, Money(r.DailyRate));
                    Cell(t, "Gün", true); Cell(t, r.Days.ToString());
                    Cell(t, "İndirim", true); Cell(t, Money(r.Discount));
                    Cell(t, "Ek ücretler", true); Cell(t, Money(r.ExtraCharges));
                    Cell(t, "Toplam", true); Cell(t, Money(r.TotalAmount));
                    Cell(t, "Depozito", true); Cell(t, Money(r.Deposit));
                });

                var existing = r.Damages.Where(d => d.DetectedAt == InspectionStage.Pickup).ToList();
                col.Item().Element(Box).Column(b =>
                {
                    b.Item().Text("TESLİMDE KAYITLI HASARLAR").Bold();
                    if (existing.Count == 0) b.Item().Text("Teslimde ek hasar kaydı yok. Araç fotoğrafları sözleşme ekidir.");
                    foreach (var d in existing) b.Item().Text($"• {d.Angle.GetDisplayName()}: {d.Description} ({d.Severity.GetDisplayName()})");
                });

                col.Item().Column(b =>
                {
                    b.Item().Text("GENEL ŞARTLAR").Bold();
                    var i = 1;
                    foreach (var term in _company.Terms) b.Item().Text($"{i++}. {term}").FontSize(8.5f);
                });

                col.Item().PaddingTop(10).Row(row =>
                {
                    row.RelativeItem().Column(b =>
                    {
                        b.Item().Text("KİRAYA VEREN").Bold();
                        b.Item().Height(60);
                    });
                    row.RelativeItem().Column(b =>
                    {
                        b.Item().Text("KİRACI").Bold();
                        if (signature is not null) b.Item().Height(60).Image(signature).FitArea();
                        else b.Item().Height(60).AlignMiddle().Text("(imza alınmadı)").FontColor(Colors.Grey.Medium);
                        if (r.SignedAt is not null) b.Item().Text($"İmza: {DateTime(r.SignedAt.Value)}").FontSize(8);
                    });
                });
            });

            page.Footer().AlignCenter().Text(t =>
            {
                t.Span($"{r.ContractNumber} · Sayfa ").FontSize(8);
                t.CurrentPageNumber().FontSize(8);
            });
        })).GeneratePdf();
    }

    private static IContainer Box(IContainer c) => c.Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(8);

    private static void Cell(TableDescriptor t, string text, bool header = false)
    {
        var cell = t.Cell().PaddingVertical(3).Text(text);
        if (header) cell.Bold();
    }

    private static string Money(decimal v) => v.ToString("N2", Tr) + " TL";
    private static string Date(DateTime? d) => d?.ToString("dd.MM.yyyy", Tr) ?? "-";
    private static string DateTime(DateTime d) => d.ToString("dd.MM.yyyy HH:mm", Tr);
}
