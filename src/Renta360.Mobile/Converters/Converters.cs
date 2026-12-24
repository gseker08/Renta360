using System.Globalization;
using Renta360.Contracts;
using Renta360.Mobile.Controls;

namespace Renta360.Mobile.Converters;

/// <summary>Enum → [Display(Name)] Türkçe adı.</summary>
public class EnumDisplayConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Enum e ? e.GetDisplayName() : value?.ToString();

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Durum, risk ve rol rozetlerinin rengi. Parametre "text" ise yazı, değilse zemin rengi.</summary>
public class StatusColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var (background, text) = Pick(value);
        return parameter as string == "text" ? text : background;
    }

    private static (Color Background, Color Text) Pick(object? value) => value switch
    {
        RentalStatus.Reserved or VehicleStatus.Rented or UserRole.Office => (Palette.Tint, Palette.Deep),
        RentalStatus.Active or VehicleStatus.Maintenance or RiskLevel.Medium or UserRole.Admin => (Palette.WarningBg, Palette.WarningText),
        RentalStatus.Completed or VehicleStatus.Available or RiskLevel.Low or UserRole.Field => (Palette.SuccessBg, Palette.SuccessDark),
        RiskLevel.High => (Palette.DangerBg, Palette.DangerDark),
        _ => (Palette.Line, Palette.Muted),
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>decimal → "₺1.250" (tam sayıysa kuruşsuz).</summary>
public class MoneyConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not decimal d) return value;
        return parameter as string == "short" ? Short(d) : Format(d);
    }

    public static string Format(decimal d) =>
        "₺" + (d == Math.Round(d) ? d.ToString("N0", App.Turkish) : d.ToString("N2", App.Turkish));

    /// <summary>Dar alanlar için: ₺184K, ₺1,2M. 100 bin altı tam yazılır.</summary>
    private static string Short(decimal d) => d switch
    {
        >= 1_000_000 => "₺" + (d / 1_000_000).ToString("0.#", App.Turkish) + "M",
        >= 100_000 => "₺" + (d / 1_000).ToString("0", App.Turkish) + "K",
        _ => Format(Math.Round(d)),
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Günlük ücret ve gün sayısı → toplam kira.</summary>
public class RentTotalConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length == 2 && values[0] is decimal rate && values[1] is int days ? MoneyConverter.Format(rate * Math.Max(1, days)) : "";

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Sayı 0'dan büyükse true.</summary>
public class PositiveConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        decimal d => d > 0,
        int i => i > 0,
        _ => false,
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Seçili sekme/filtre vurgusu: değer parametreyle aynıysa koyu, değilse açık renk.</summary>
public class SelectedBackgroundConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length == 2 && Equals(values[0], values[1]) ? Palette.Ink : parameter is "tint" ? Palette.Track : Colors.White;

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public class SelectedTextColorConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length == 2 && Equals(values[0], values[1]) ? Colors.White : Palette.Ink;

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Boş bırakılabilen tarih alanları için "gg.aa.yyyy" metni ↔ DateTime?.</summary>
public class NullableDateConverter : IValueConverter
{
    private const string Format = "dd.MM.yyyy";

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is DateTime d ? d.ToString(Format, CultureInfo.InvariantCulture) : "";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var text = value as string;
        if (string.IsNullOrWhiteSpace(text)) return null;
        return DateTime.TryParseExact(text.Trim(), new[] { Format, "d.M.yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : Binding.DoNothing;
    }
}

/// <summary>Planlanan dönüş → "1 gün 10 saat gecikti".</summary>
public class OverdueConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not DateTime end) return "";
        var late = DateTime.Now - end;
        if (late.TotalMinutes < 1) return "Az önce gecikti";
        if (late.TotalHours < 1) return $"{late.Minutes} dakika gecikti";
        if (late.TotalDays < 1) return $"{(int)late.TotalHours} saat gecikti";
        return late.Hours == 0 ? $"{(int)late.TotalDays} gün gecikti" : $"{(int)late.TotalDays} gün {late.Hours} saat gecikti";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Rozet için kısa rol adı.</summary>
public class RoleShortConverter : IValueConverter
{
    public static string Name(UserRole role) => role switch { UserRole.Admin => "Yönetici", UserRole.Office => "Ofis", _ => "Saha" };

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is UserRole r ? Name(r) : "";

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Ad soyad → baş harfler.</summary>
public class InitialsConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var words = (value as string ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var text = words.Length switch { 0 => "", 1 => words[0][..Math.Min(2, words[0].Length)], _ => $"{words[0][0]}{words[^1].TrimStart('(')[..1]}" };
        return text.ToUpper(App.Turkish);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Listede seçili kartın mavi çerçevesi.</summary>
public class SelectedStrokeConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        new SolidColorBrush(values.Length == 2 && values[0] is not null && Equals(values[0], values[1]) ? Palette.Blue : Colors.Transparent);

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Bool → iki renkten biri. Örnek parametre: "#FFB020|#1229C4".</summary>
public class BoolColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var parts = ((string)parameter!).Split('|');
        return Color.FromArgb(value is true ? parts[0] : parts[1]);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
