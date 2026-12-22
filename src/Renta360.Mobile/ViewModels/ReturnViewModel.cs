using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>İade sihirbazı: açı açı teslim/iade fotoğraf karşılaştırması → km, yakıt, ek ücretler → tamamla.</summary>
public partial class ReturnViewModel : BaseViewModel, IQueryAttributable
{
    private readonly PhotoService _photos;
    private int _id;

    public ReturnViewModel(ApiClient api, IDialogService dialogs, PhotoService photos) : base(api, dialogs) => _photos = photos;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsStep1), nameof(IsStep2), nameof(StepText), nameof(StepTitle), nameof(PrimaryText))]
    private int _step = 1;

    public bool IsStep1 => Step == 1;
    public bool IsStep2 => Step == 2;
    public string StepText => $"İade, adım {Step} / 2";
    public string StepTitle => Step == 1 ? "Karşılaştırma" : "Km ve ek ücretler";

    /// <summary>Karşılaştırılan açı.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PrimaryText))] private PhotoSlot? _selected;

    /// <summary>Alt düğme sıradaki işi söyler: çek, sonraki açıya geç ya da ücretlere geç.</summary>
    public string PrimaryText => Step == 2 ? "İadeyi tamamla"
        : Selected is { IsMissing: true } s ? $"{s.Name} fotoğrafını çek"
        : NextMissing is { } n ? $"Sonraki açı: {n.Name}"
        : "Km ve ücretlere geç";

    private PhotoSlot? NextMissing => Slots.FirstOrDefault(s => s.IsMissing);

    [ObservableProperty] private RentalDetailDto? _detail;
    public ObservableCollection<PhotoSlot> Slots { get; } = new(Enum.GetValues<PhotoAngle>().Select(a => new PhotoSlot(a)));
    [ObservableProperty] private string _photoProgress = "0/9";
    [ObservableProperty] private bool _allPhotosTaken;
    [ObservableProperty] private int _newDamageCount;

    [ObservableProperty] private DateTime _returnDate = DateTime.Today;
    [ObservableProperty] private TimeSpan _returnTime = DateTime.Now.TimeOfDay;
    [ObservableProperty] private int _returnMileage;
    [ObservableProperty] private FuelLevel _returnFuel = FuelLevel.Full;
    public IReadOnlyList<FuelLevel> FuelLevels => InspectionHelpers.FuelLevels;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(ExtraTotal))] private decimal _fuelCharge;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ExtraTotal))] private decimal _cleaningCharge;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ExtraTotal))] private decimal _damageCharge;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ExtraTotal))] private decimal _otherCharge;
    [ObservableProperty] private string? _returnNotes;
    [ObservableProperty] private bool _kabisReported;

    public decimal ExtraTotal => FuelCharge + CleaningCharge + DamageCharge + OtherCharge;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            Detail = await Api.GetRentalAsync(_id);
            if (Detail.Summary.Status != RentalStatus.Active)
            {
                await Dialogs.AlertAsync("İade", "Yalnızca kiradaki araçlar iade alınabilir.");
                await Shell.Current.GoToAsync("..");
                return;
            }
            ReturnMileage = Detail.PickupMileage ?? Detail.Vehicle.Mileage;
            var comparison = await Api.GetComparisonAsync(_id);
            foreach (var item in comparison)
            {
                var slot = Slots.First(s => s.Angle == item.Angle);
                slot.PickupUrl = item.PickupPhoto is null ? null : Api.AbsoluteUrl(item.PickupPhoto.Url);
                slot.PhotoUrl = item.ReturnPhoto is null ? null : Api.AbsoluteUrl(item.ReturnPhoto.Url);
                ApplyDamages(slot, item.Damages);
            }
            UpdateProgress();
            SelectSlot(NextMissing ?? Slots[0]);
        });
    }

    private void ApplyDamages(PhotoSlot slot, IEnumerable<DamageDto> damages)
    {
        var list = damages.ToList();
        var lines = list.Select(d => (d.DetectedAt == InspectionStage.Return && d.RentalId == _id ? "YENİ: " : "Önceden: ") + d.Description);
        slot.DamageText = list.Count == 0 ? null : string.Join("\n", lines);
        slot.HasNewDamage = list.Any(d => d.DetectedAt == InspectionStage.Return && d.RentalId == _id);
    }

    private void UpdateProgress()
    {
        var done = Slots.Count(s => s.IsDone);
        PhotoProgress = $"{done}/{Slots.Count}";
        AllPhotosTaken = done == Slots.Count;
        NewDamageCount = Slots.Count(s => s.HasNewDamage);
        InspectionHelpers.MarkNext(Slots);
        OnPropertyChanged(nameof(PrimaryText));
    }

    [RelayCommand]
    private async Task CaptureAsync(PhotoSlot? slot)
    {
        if (slot is null) return;
        await RunAsync(async () =>
        {
            await InspectionHelpers.CaptureAndUploadAsync(Api, _photos, _id, InspectionStage.Return, slot);
            UpdateProgress();
        }, showBusy: false);
    }

    [RelayCommand]
    private async Task MarkDamageAsync(PhotoSlot? slot)
    {
        if (slot is null) return;
        var description = await Shell.Current.CurrentPage.DisplayPromptAsync(
            $"Yeni hasar: {slot.Name}", "Teslim fotoğrafında olmayan hasarı tarif edin", "Devam", "Vazgeç");
        if (string.IsNullOrWhiteSpace(description)) return;
        var severityName = await Dialogs.ActionSheetAsync("Hasar derecesi", InspectionHelpers.Severities.Select(s => s.GetDisplayName()).ToArray());
        if (severityName is null) return;
        var severity = InspectionHelpers.Severities.First(s => s.GetDisplayName() == severityName);
        await RunAsync(async () =>
        {
            await Api.AddDamageAsync(_id, new AddDamageRequest(InspectionStage.Return, slot.Angle, description, severity, null));
            var comparison = await Api.GetComparisonAsync(_id);
            ApplyDamages(slot, comparison.First(c => c.Angle == slot.Angle).Damages);
            UpdateProgress();
        });
    }

    [RelayCommand]
    private void SelectSlot(PhotoSlot slot)
    {
        foreach (var s in Slots) s.IsSelected = ReferenceEquals(s, slot);
        Selected = slot;
    }

    /// <summary>"Fark yok": sıradaki eksik açıya, eksik yoksa listedeki sonraki açıya geçer.</summary>
    [RelayCommand]
    private void NoDifference()
    {
        if (Selected is null) return;
        SelectSlot(NextMissing ?? Slots[(Slots.IndexOf(Selected) + 1) % Slots.Count]);
    }

    [RelayCommand]
    private void SelectFuel(FuelLevel level) => ReturnFuel = level;

    [RelayCommand]
    private async Task PrimaryAsync()
    {
        if (Step == 2) await CompleteAsync();
        else if (Selected is { IsMissing: true } s) await CaptureAsync(s);
        else if (NextMissing is { } n) SelectSlot(n);
        else await NextAsync();
    }

    private async Task NextAsync()
    {
        if (!AllPhotosTaken)
        {
            await Dialogs.AlertAsync("Fotoğraflar", $"Tüm açıların iade fotoğrafı zorunlu. Çekilen: {PhotoProgress}.");
            return;
        }
        Step = 2;
    }

    [RelayCommand]
    private async Task BackAsync()
    {
        if (Step > 1) Step--;
        else await Shell.Current.GoToAsync("..");
    }

    private async Task CompleteAsync()
    {
        if (Detail is null) return;
        if (ReturnMileage < (Detail.PickupMileage ?? 0))
        {
            await Dialogs.AlertAsync("Kilometre", $"Dönüş km, çıkış km'sinden ({Detail.PickupMileage:N0}) küçük olamaz.");
            return;
        }
        var notes = string.Join(" · ", new[]
        {
            FuelCharge > 0 ? $"Yakıt farkı {FuelCharge:N2} TL" : null,
            CleaningCharge > 0 ? $"Temizlik {CleaningCharge:N2} TL" : null,
            DamageCharge > 0 ? $"Hasar {DamageCharge:N2} TL" : null,
            OtherCharge > 0 ? $"Diğer {OtherCharge:N2} TL" : null,
            string.IsNullOrWhiteSpace(ReturnNotes) ? null : ReturnNotes,
        }.Where(x => x is not null));

        RentalDetailDto? result = null;
        var ok = await RunAsync(async () => result = await Api.ReturnAsync(_id,
            new ReturnRequest(ReturnDate.Date + ReturnTime, ReturnMileage, ReturnFuel, ExtraTotal, notes, KabisReported)));
        if (!ok || result is null) return;
        WeakReferenceMessenger.Default.Send(new RentalChangedMessage(_id));

        var message = result.Summary.Balance > 0
            ? $"Kalan tahsilat: {result.Summary.Balance:N2} TL. Depozito: {result.DepositHeld:N2} TL."
            : $"Ödeme tamam. Depozito iadesi: {result.DepositHeld:N2} TL.";
        await Dialogs.AlertAsync("Araç iade alındı", message);
        await Shell.Current.GoToAsync("..");
    }
}
