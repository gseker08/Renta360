using Renta360.Contracts;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Renta360.Core.Domain;

namespace Renta360.Web.Infrastructure;

public static class UiHelpers
{
    private static readonly CultureInfo Tr = new("tr-TR");

    public static string Money(decimal value) => value.ToString("N2", Tr) + " ₺";

    public static string Date(DateTime? value) => value?.ToString("dd.MM.yyyy", Tr) ?? "-";

    public static string DateTimeText(DateTime? value) => value?.ToString("dd.MM.yyyy HH:mm", Tr) ?? "-";

    public static string BadgeClass(VehicleStatus s) => s switch
    {
        VehicleStatus.Available => "bg-success",
        VehicleStatus.Rented => "bg-primary",
        VehicleStatus.Maintenance => "bg-warning text-dark",
        _ => "bg-secondary"
    };

    public static string BadgeClass(RentalStatus s) => s switch
    {
        RentalStatus.Reserved => "bg-info text-dark",
        RentalStatus.Active => "bg-primary",
        RentalStatus.Completed => "bg-success",
        _ => "bg-secondary"
    };

    public static IEnumerable<SelectListItem> EnumOptions<TEnum>(TEnum? selected = null, bool includeEmpty = false, string emptyText = "Tümü")
        where TEnum : struct, Enum
    {
        if (includeEmpty)
            yield return new SelectListItem(emptyText, "", selected is null);
        foreach (var v in Enum.GetValues<TEnum>())
            yield return new SelectListItem(((Enum)(object)v).GetDisplayName(), v.ToString(), selected.HasValue && selected.Value.Equals(v));
    }
}
