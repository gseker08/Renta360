using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Aracın açık ve onarılmış hasarları.</summary>
public partial class VehicleDamagesViewModel : BaseViewModel, IQueryAttributable
{
    private readonly AuthService _auth;
    private int _id;

    public VehicleDamagesViewModel(ApiClient api, IDialogService dialogs, AuthService auth) : base(api, dialogs) => _auth = auth;

    [ObservableProperty] private VehicleDetailDto? _detail;
    [ObservableProperty] private string? _subtitle;
    public ObservableCollection<VehicleDamageItem> Open { get; } = new();
    public ObservableCollection<VehicleDamageItem> Repaired { get; } = new();

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        _ = LoadAsync();
    }

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        var d = await Api.GetVehicleAsync(_id);
        Detail = d;
        Subtitle = $"{d.Vehicle.Brand} {d.Vehicle.Model}";
        Open.Clear();
        foreach (var x in d.OpenDamages) Open.Add(Item(d, x));
        Repaired.Clear();
        foreach (var x in d.RepairedDamages) Repaired.Add(Item(d, x));
    });

    private VehicleDamageItem Item(VehicleDetailDto v, DamageDto d)
    {
        var customer = v.Rentals.FirstOrDefault(r => r.Id == d.RentalId)?.CustomerName;
        var note = d.RepairedAt is { } at ? $"Onarım {at.ToString("d MMM yyyy", App.Turkish)}"
            : string.Join(", ", new[] { DamageItem.ShortSeverity(d.Severity), d.CreatedAt.ToString("d MMM", App.Turkish), customer }.Where(x => x is not null));
        return new VehicleDamageItem(d, note, d.PhotoUrl is null ? null : Api.AbsoluteUrl(d.PhotoUrl), d.RepairedAt is null && _auth.IsAdminOrOffice);
    }

    [RelayCommand]
    private async Task RepairAsync(VehicleDamageItem item)
    {
        if (!await Dialogs.ConfirmAsync("Onarıldı", $"\"{item.Damage.Description}\" onarıldı olarak işaretlensin mi? Yeni sözleşmelere artık yazılmaz.", "Onarıldı")) return;
        if (await RunAsync(() => Api.MarkDamageRepairedAsync(_id, item.Damage.Id))) await LoadAsync();
    }
}

public record VehicleDamageItem(DamageDto Damage, string Note, string? PhotoUrl, bool CanRepair)
{
    public bool HasNoPhoto => PhotoUrl is null;
}
