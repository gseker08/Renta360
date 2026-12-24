using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Controls;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Bir açıdaki hasarı fotoğrafta işaretleyip kaydeder; yanlış kaydı siler.</summary>
public partial class DamageViewModel : BaseViewModel, IQueryAttributable
{
    private int _id;
    private InspectionStage _stage;
    private PhotoAngle _angle;

    public DamageViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) { }

    public static Dictionary<string, object> Query(int rentalId, InspectionStage stage, PhotoAngle angle) =>
        new() { ["id"] = rentalId, ["stage"] = stage, ["angle"] = angle };

    [ObservableProperty] private string? _plate;
    [ObservableProperty] private string? _subtitle;
    [ObservableProperty] private string? _photoUrl;
    [ObservableProperty] private string? _photoLabel;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasPhoto))] private PhotoDto? _photo;
    public bool HasPhoto => Photo is not null;

    /// <summary>Hasarın fotoğraftaki yeri, 0–1 arası oran.</summary>
    [ObservableProperty] private Point? _mark;

    public IReadOnlyList<SeverityOption> Severities { get; } = new[]
    {
        new SeverityOption("Hafif", DamageSeverity.Minor), new SeverityOption("Orta", DamageSeverity.Moderate), new SeverityOption("Ağır", DamageSeverity.Severe),
    };
    [ObservableProperty] private SeverityOption? _selectedSeverity;
    [ObservableProperty] private string? _description;
    public ObservableCollection<DamageItem> Damages { get; } = new();
    [ObservableProperty] private bool _hasDamages;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (_id != 0) return;
        _id = ReadId(query);
        _stage = (InspectionStage)query["stage"];
        _angle = (PhotoAngle)query["angle"];
        SelectedSeverity = Severities[0];
        _ = RunAsync(LoadAsync);
    }

    private async Task LoadAsync()
    {
        Plate = (await Api.GetRentalAsync(_id)).Vehicle.Plate;
        await LoadDamagesAsync();
        Subtitle = $"{_angle.GetDisplayName()}, {(_stage == InspectionStage.Pickup ? "teslim" : "iade")} fotoğrafı";
        if (Photo is null) return;
        PhotoUrl = Api.AbsoluteUrl(Photo.Url);
        PhotoLabel = PhotoSlot.Label(_stage == InspectionStage.Pickup ? "Teslimde" : "İadede", Photo.TakenAt);
    }

    private async Task LoadDamagesAsync()
    {
        var item = (await Api.GetComparisonAsync(_id)).First(c => c.Angle == _angle);
        Photo = _stage == InspectionStage.Pickup ? item.PickupPhoto : item.ReturnPhoto;
        Damages.Clear();
        foreach (var d in item.Damages) Damages.Add(new DamageItem(d, d.RentalId == _id && d.DetectedAt == _stage));
        HasDamages = Damages.Count > 0;
    }

    [RelayCommand]
    private void SelectSeverity(SeverityOption option) => SelectedSeverity = option;

    [RelayCommand]
    private async Task DeleteAsync(DamageItem item)
    {
        if (!await Dialogs.ConfirmAsync("Hasarı sil", $"\"{item.Damage.Description}\" kaydı silinsin mi?", "Sil")) return;
        await RunAsync(async () =>
        {
            await Api.DeleteDamageAsync(_id, item.Damage.Id);
            WeakReferenceMessenger.Default.Send(new DamagesChangedMessage(_id));
            await LoadDamagesAsync();
        });
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(Description))
        {
            await Dialogs.AlertAsync("Hasar kaydı", "Hasarı kısaca açıklayın.");
            return;
        }
        if (HasPhoto && Mark is null && !await Dialogs.ConfirmAsync("Hasar kaydı", "Hasarın yerini fotoğrafta işaretlemediniz. Yine de kaydedilsin mi?", "Kaydet", "İşaretle"))
            return;
        var ok = await RunAsync(() => Api.AddDamageAsync(_id, new AddDamageRequest(_stage, _angle, Description.Trim(),
            SelectedSeverity!.Value, Photo?.Id, Mark?.X, Mark?.Y)));
        if (!ok) return;
        WeakReferenceMessenger.Default.Send(new DamagesChangedMessage(_id));
        await Shell.Current.GoToAsync("..");
    }
}

public record SeverityOption(string Title, DamageSeverity Value);

/// <summary>Hasar listesinin satırı. Yalnızca bu teslim veya iadede eklenen kayıt silinebilir.</summary>
public record DamageItem(DamageDto Damage, bool CanDelete)
{
    public string Note => CanDelete ? $"{(Damage.DetectedAt == InspectionStage.Return ? "Bu iadede" : "Bu teslimde")} eklendi" : "Önceden kayıtlı";
    public bool IsOld => !CanDelete;
    public string SeverityText => ShortSeverity(Damage.Severity);
    public static string ShortSeverity(DamageSeverity s) => s switch { DamageSeverity.Minor => "Hafif", DamageSeverity.Moderate => "Orta", _ => "Ağır" };
}
