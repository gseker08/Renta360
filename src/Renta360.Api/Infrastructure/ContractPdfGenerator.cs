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

/// <summary>QuestPDF ile kira sözleşmesi ve iade belgesi üretir (Community lisansı: yıllık cirosu 1 milyon $ altı işletmeler için ücretsiz).</summary>
public class ContractPdfGenerator
{
    private static readonly CultureInfo Tr = new("tr-TR");
    private readonly IFileStorage _files;

    public ContractPdfGenerator(IFileStorage files) => _files = files;

    /// <summary>
    /// Kira sözleşmesi. Uzatma, iade ve ek ücretler burada yer almaz; tutar ve dönüş tarihi müşterinin imzaladığı haliyle yazılır.
    /// </summary>
    public byte[] GenerateContract(Rental r, CompanySettings company, IReadOnlyList<DamageRecord> existingDamages)
    {
        var v = r.Vehicle!;
        var plannedEnd = r.Extensions.OrderBy(e => e.CreatedAt).FirstOrDefault()?.PreviousEndDate ?? r.EndDate;
        var days = RentalService.CalculateDays(r.StartDate, plannedEnd);
        var signature = LoadImage(r.SignaturePath);

        return Page(r, company, "ARAÇ KİRALAMA SÖZLEŞMESİ", r.CreatedAt, col =>
        {
            Parties(col, r, b =>
            {
                b.Item().Text("ARAÇ").Bold();
                b.Item().Text($"{v.Plate} · {v.Brand} {v.Model} ({v.Year})");
                b.Item().Text(string.Join(" · ", new[] { v.FuelType.GetDisplayName(), v.Transmission.GetDisplayName(), v.Color }.Where(x => !string.IsNullOrWhiteSpace(x))));
                b.Item().Text($"Çıkış km: {Km(r.PickupMileage)} · Yakıt: {r.PickupFuel?.GetDisplayName() ?? "-"}");
            });

            col.Item().Element(Box).Table(t =>
            {
                t.ColumnsDefinition(cd => { cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); cd.RelativeColumn(); });
                Cell(t, "Alış", true); Cell(t, $"{DateTime(r.StartDate)}\n{r.PickupLocation}");
                Cell(t, "Dönüş", true); Cell(t, $"{DateTime(plannedEnd)}\n{r.ReturnLocation}");
                Cell(t, "Günlük ücret", true); Cell(t, Money(r.DailyRate));
                Cell(t, "Gün", true); Cell(t, days.ToString());
                Cell(t, "İndirim", true); Cell(t, Money(r.Discount));
                Cell(t, "Depozito", true); Cell(t, Money(r.Deposit));
                Cell(t, "Toplam", true); Cell(t, Money(RentalService.CalculateTotal(r.DailyRate, days, r.Discount, 0)));
            });

            col.Item().Element(Box).Column(b =>
            {
                b.Item().Text("TESLİMDE KAYITLI HASARLAR").Bold();
                if (existingDamages.Count == 0) b.Item().Text("Araçta kayıtlı hasar yok. Araç fotoğrafları sözleşme ekidir.");
                foreach (var d in existingDamages) b.Item().Text(DamageLine(d) + (d.RentalId == r.Id ? "" : ", önceden kayıtlı"));
            });

            col.Item().Column(b =>
            {
                b.Item().Text("GENEL ŞARTLAR").Bold();
                var i = 1;
                foreach (var term in CompanySettingsService.SplitTerms(company)) b.Item().Text($"{i++}. {term}").FontSize(8.5f);
            });

            col.Item().PaddingTop(10).ShowEntire().Row(row =>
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
    }

    /// <summary>İade belgesi: gerçek dönüş, uzatmalar, ek ücret kalemleri, ödemeler ve açı açı fotoğraf karşılaştırması.</summary>
    public byte[] GenerateReturnReport(Rental r, CompanySettings company)
    {
        var v = r.Vehicle!;
        return Page(r, company, "ARAÇ İADE BELGESİ", r.ActualReturnDate ?? r.EndDate, col =>
        {
            Parties(col, r, b =>
            {
                b.Item().Text("ARAÇ").Bold();
                b.Item().Text($"{v.Plate} · {v.Brand} {v.Model} ({v.Year})");
                b.Item().Text($"Teslim: {Km(r.PickupMileage)} km · Yakıt {r.PickupFuel?.GetDisplayName() ?? "-"}");
                b.Item().Text($"İade: {Km(r.ReturnMileage)} km · Yakıt {r.ReturnFuel?.GetDisplayName() ?? "-"}");
                if (r.ReturnMileage - r.PickupMileage is { } driven) b.Item().Text($"Yapılan yol: {Km(driven)} km");
            });

            col.Item().Element(Box).Column(b =>
            {
                b.Item().Text("SÜRE").Bold();
                b.Item().Text($"Teslim: {DateTime(r.StartDate)} · Planlanan dönüş: {DateTime(r.EndDate)} · Gerçek dönüş: {DateTime(r.ActualReturnDate ?? r.EndDate)}");
                foreach (var e in r.Extensions.OrderBy(e => e.CreatedAt))
                    b.Item().Text($"• {DateTime(e.CreatedAt)} tarihinde uzatıldı: {DateTime(e.PreviousEndDate)} → {DateTime(e.NewEndDate)}, {Money(e.AddedAmount)}");
            });

            col.Item().Element(Box).Column(b =>
            {
                b.Item().Text("HESAP").Bold();
                Line(b, $"{r.Days} gün × {Money(r.DailyRate)}", Money(r.Days * r.DailyRate));
                if (r.Discount > 0) Line(b, "İndirim", "-" + Money(r.Discount));
                foreach (var c in r.Charges)
                    Line(b, c.Type.GetDisplayName() + (c.Description is null ? "" : $" ({c.Description})"), Money(c.Amount));
                Line(b, "Toplam", Money(r.TotalAmount), bold: true);
                foreach (var p in r.Payments.Where(p => p.VoidedAt is null).OrderBy(p => p.Date))
                    Line(b, $"{DateTime(p.Date)} · {p.Type.GetDisplayName()} · {p.Method.GetDisplayName()}", Money(p.Amount));
                Line(b, r.Balance < 0 ? "Müşteriye iade edilecek" : "Kalan", Money(Math.Abs(r.Balance)), bold: true);
                if (r.DepositHeld > 0) Line(b, "Tutulan depozito", Money(r.DepositHeld), bold: true);
            });

            var newDamages = r.Damages.Where(d => d.DetectedAt == InspectionStage.Return).OrderBy(d => d.Angle).ToList();
            col.Item().Element(Box).Column(b =>
            {
                b.Item().Text("İADEDE TESPİT EDİLEN YENİ HASARLAR").Bold();
                if (newDamages.Count == 0) b.Item().Text("Yeni hasar kaydı yok.");
                foreach (var d in newDamages) b.Item().Text(DamageLine(d));
            });
            if (!string.IsNullOrWhiteSpace(r.ReturnNotes))
                col.Item().Element(Box).Column(b => { b.Item().Text("İADE NOTU").Bold(); b.Item().Text(r.ReturnNotes); });

            if (r.Photos.Count == 0) return;
            col.Item().Text("TESLİM VE İADE FOTOĞRAFLARI").Bold();
            foreach (var angle in InspectionService.RequiredAngles)
            {
                var before = r.Photos.FirstOrDefault(p => p.Stage == InspectionStage.Pickup && p.Angle == angle);
                var after = r.Photos.FirstOrDefault(p => p.Stage == InspectionStage.Return && p.Angle == angle);
                if (before is null && after is null) continue;
                var result = newDamages.Any(d => d.Angle == angle) ? "yeni hasar var" : after?.NoDifferenceAt is not null ? "fark yok" : null;
                col.Item().ShowEntire().Column(b =>
                {
                    b.Item().Text(angle.GetDisplayName() + (result is null ? "" : $": {result}")).Bold();
                    b.Item().Row(row =>
                    {
                        row.Spacing(10);
                        Photo(row, "Teslim", before, Array.Empty<DamageRecord>());
                        Photo(row, "İade", after, newDamages.Where(d => d.PhotoId == after?.Id).ToList());
                    });
                });
            }
        });
    }

    private static byte[] Page(Rental r, CompanySettings company, string title, System.DateTime date, Action<ColumnDescriptor> content) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(32);
            page.DefaultTextStyle(t => t.FontSize(9.5f));

            page.Header().Row(row =>
            {
                row.RelativeItem().Column(col =>
                {
                    col.Item().Text(company.Name).FontSize(15).Bold();
                    if (!string.IsNullOrWhiteSpace(company.Address)) col.Item().Text(company.Address);
                    var line = string.Join(" · ", new[]
                    {
                        company.Phone,
                        string.IsNullOrWhiteSpace(company.TaxOffice) ? null : $"V.D.: {company.TaxOffice} {company.TaxNumber}",
                    }.Where(x => !string.IsNullOrWhiteSpace(x)));
                    if (line.Length > 0) col.Item().Text(line);
                });
                row.ConstantItem(190).AlignRight().Column(col =>
                {
                    col.Item().AlignRight().Text(title).FontSize(11).Bold();
                    col.Item().AlignRight().Text($"No: {r.ContractNumber}");
                    col.Item().AlignRight().Text($"Tarih: {date.ToString("dd.MM.yyyy", Tr)}");
                });
            });

            page.Content().PaddingVertical(12).Column(col =>
            {
                col.Spacing(10);
                content(col);
            });

            page.Footer().AlignCenter().Text(t =>
            {
                t.Span($"{r.ContractNumber} · Sayfa ").FontSize(8);
                t.CurrentPageNumber().FontSize(8);
            });
        })).GeneratePdf();

    private static void Parties(ColumnDescriptor col, Rental r, Action<ColumnDescriptor> vehicle)
    {
        var c = r.Customer!;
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
            row.RelativeItem().Element(Box).Column(vehicle);
        });
    }

    private void Photo(RowDescriptor row, string label, RentalPhoto? photo, IReadOnlyList<DamageRecord> damages)
    {
        row.RelativeItem().Column(b =>
        {
            b.Item().Text(photo is null ? $"{label}: fotoğraf yok" : $"{label}: {DateTime(photo.TakenAt)}{Place(photo)}").FontSize(8);
            var bytes = LoadImage(photo?.FilePath);
            if (bytes is null)
            {
                if (photo is not null) b.Item().Text("Fotoğraf uygulamada görüntülenebilir.").FontSize(8);
                return;
            }
            b.Item().Layers(layers =>
            {
                layers.PrimaryLayer().Image(bytes).FitWidth();
                var marked = damages.Where(d => d.MarkX is not null && d.MarkY is not null).ToList();
                if (marked.Count > 0) layers.Layer().Svg(size => MarksSvg(size, marked));
            });
            foreach (var d in damages) b.Item().Text(DamageLine(d)).FontSize(8);
        });
    }

    private static string Place(RentalPhoto p) => p is { Latitude: { } lat, Longitude: { } lon }
        ? string.Create(CultureInfo.InvariantCulture, $" · {lat:0.00000}, {lon:0.00000}") : "";

    /// <summary>Hasar yerlerini fotoğrafın üstüne halka olarak çizer.</summary>
    private static string MarksSvg(Size size, IEnumerable<DamageRecord> damages) =>
        string.Create(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {size.Width} {size.Height}\">") +
        string.Concat(damages.Select(d => string.Create(CultureInfo.InvariantCulture,
            $"<circle cx=\"{d.MarkX * size.Width}\" cy=\"{d.MarkY * size.Height}\" r=\"13\" fill=\"none\" stroke=\"#0B1437\" stroke-width=\"5\"/><circle cx=\"{d.MarkX * size.Width}\" cy=\"{d.MarkY * size.Height}\" r=\"13\" fill=\"none\" stroke=\"#FFB020\" stroke-width=\"3\"/>"))) +
        "</svg>";

    /// <summary>PDF'e konabilen görseli okur. Sunucuda çözülemeyen (HEIC, bozuk) dosyada null döner, belge yine üretilir.</summary>
    private byte[]? LoadImage(string? path)
    {
        if (path is null) return null;
        using var stream = _files.OpenRead(path);
        if (stream is null) return null;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var bytes = ms.ToArray();
        try
        {
            using var _ = Image.FromBinaryData(bytes);
            return bytes;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string DamageLine(DamageRecord d) => $"• {d.Angle.GetDisplayName()}: {d.Description} ({d.Severity.GetDisplayName()})";

    private static void Line(ColumnDescriptor col, string label, string value, bool bold = false) => col.Item().Row(row =>
    {
        var left = row.RelativeItem().Text(label);
        var right = row.ConstantItem(110).AlignRight().Text(value);
        if (bold) { left.Bold(); right.Bold(); }
    });

    private static IContainer Box(IContainer c) => c.Border(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(8);

    private static void Cell(TableDescriptor t, string text, bool header = false)
    {
        var cell = t.Cell().PaddingVertical(3).Text(text);
        if (header) cell.Bold();
    }

    private static string Money(decimal v) => v.ToString("N2", Tr) + " TL";
    private static string Km(int? v) => v?.ToString("N0", Tr) ?? "-";
    private static string Date(System.DateTime? d) => d?.ToString("dd.MM.yyyy", Tr) ?? "-";
    private static string DateTime(System.DateTime d) => d.ToString("dd.MM.yyyy HH:mm", Tr);
}
