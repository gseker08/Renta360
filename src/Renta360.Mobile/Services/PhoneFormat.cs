namespace Renta360.Mobile.Services;

public static class PhoneFormat
{
    /// <summary>"0532 111 22 33" → "https://wa.me/905321112233".</summary>
    public static string WhatsAppUrl(string phone, string? text = null)
    {
        var digits = new string((phone ?? "").Where(char.IsDigit).ToArray());
        if (digits.StartsWith("0")) digits = "90" + digits[1..];
        else if (digits.Length == 10) digits = "90" + digits;
        var url = $"https://wa.me/{digits}";
        return text is null ? url : $"{url}?text={Uri.EscapeDataString(text)}";
    }
}
