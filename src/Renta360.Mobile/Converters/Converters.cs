using System.Globalization;
using Renta360.Contracts;

namespace Renta360.Mobile.Converters;

/// <summary>Enum → [Display(Name)] Türkçe adı.</summary>
public class EnumDisplayConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Enum e ? e.GetDisplayName() : value?.ToString();

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Kiralama/araç durumu ve risk seviyesi için rozet arka plan rengi.</summary>
public class StatusColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        RentalStatus.Reserved => Color.FromArgb("#DBEAFE"),
        RentalStatus.Active => Color.FromArgb("#E0E7FF"),
        RentalStatus.Completed => Color.FromArgb("#DCFCE7"),
        RentalStatus.Cancelled => Color.FromArgb("#E5E7EB"),
        VehicleStatus.Available => Color.FromArgb("#DCFCE7"),
        VehicleStatus.Rented => Color.FromArgb("#E0E7FF"),
        VehicleStatus.Maintenance => Color.FromArgb("#FEF3C7"),
        VehicleStatus.OutOfService => Color.FromArgb("#E5E7EB"),
        RiskLevel.Low => Color.FromArgb("#DCFCE7"),
        RiskLevel.Medium => Color.FromArgb("#FEF3C7"),
        RiskLevel.High => Color.FromArgb("#FEE2E2"),
        _ => Color.FromArgb("#E5E7EB"),
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>decimal → "₺1.250" (tam sayıysa kuruşsuz).</summary>
public class MoneyConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not decimal d) return value;
        var tr = App.Turkish;
        return "₺" + (d == Math.Round(d) ? d.ToString("N0", tr) : d.ToString("N2", tr));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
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
        values.Length == 2 && Equals(values[0], values[1]) ? Color.FromArgb("#12213A") : Colors.White;

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

public class SelectedTextColorConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Length == 2 && Equals(values[0], values[1]) ? Colors.White : Color.FromArgb("#111827");

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Adım numarası → ilerleme çubuğu (3 adım).</summary>
public class StepProgressConverter : IValueConverter
{
    public double Steps { get; set; } = 3;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int step ? step / Steps : 0d;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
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
