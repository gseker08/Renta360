using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Teslim sihirbazı: kimlik → 9 açı fotoğraf ve mevcut hasarlar → km ve yakıt → imza ve teslim.</summary>
public partial class DeliveryViewModel : BaseViewModel, IQueryAttributable
{
    private readonly PhotoService _photos;
    private int _id;

    public DeliveryViewModel(ApiClient api, IDialogService dialogs, PhotoService photos) : base(api, dialogs) => _photos = photos;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsStep1), nameof(IsStep2), nameof(IsStep3), nameof(IsStep4), nameof(StepText), nameof(StepTitle), nameof(PrimaryText))]
    private int _step = 1;

    public bool IsStep1 => Step == 1;
    public bool IsStep2 => Step == 2;
    public bool IsStep3 => Step == 3;
    public bool IsStep4 => Step == 4;
    public string StepText => $"Teslim, adım {Step} / 4";
    public string StepTitle => Step switch
    {
        1 => "Kimlik ve ehliyet",
        2 => "Araç fotoğrafları",
        3 => "Km ve yakıt",
        _ => "İmza ve teslim",
    };

    /// <summary>Alt düğme o adımda sıradaki işi söyler.</summary>
    public string PrimaryText => Step switch
    {
        1 => "Fotoğraflara geç",
        2 => NextSlot is { } s ? $"{s.Name} fotoğrafını çek" : "Km ve yakıta geç",
        3 => "İmzaya geç",
        _ => "Teslimi tamamla",
    };

    private PhotoSlot? NextSlot => Slots.FirstOrDefault(s => s.IsMissing);
    public string NextSlotText => NextSlot?.Name ?? "Km ve yakıt";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(LicenseText), nameof(LicenseWarning))]
    private RentalDetailDto? _detail;

    [ObservableProperty] private bool _identityChecked;
    [ObservableProperty] private bool _licenseChecked;

    public ObservableCollection<PhotoSlot> Slots { get; } = new(Enum.GetValues<PhotoAngle>().Select(a => new PhotoSlot(a)));
    public ObservableCollection<DamageDto> ExistingDamages { get; } = new();

    [ObservableProperty] private string _photoProgress = "0/9";
    [ObservableProperty] private bool _allPhotosTaken;

    [ObservableProperty] private int _pickupMileage;
    [ObservableProperty] private FuelLevel _pickupFuel = FuelLevel.Full;
    public IReadOnlyList<FuelLevel> FuelLevels => InspectionHelpers.FuelLevels;

    [ObservableProperty] private bool _hasSignature;
    [ObservableProperty] private bool _kabisReported;

    public string LicenseText
    {
        get
        {
            var c = Detail?.Customer;
            if (c is null) return "";
            if (c.DriverLicenseDate is null) return $"Ehliyet: {c.DriverLicenseNumber ?? "kayıtlı değil"}";
            var years = (int)((DateTime.Today - c.DriverLicenseDate.Value).TotalDays / 365.25);
            return $"Ehliyet: {c.DriverLicenseNumber} · {years} yıllık";
        }
    }

    public bool LicenseWarning => Detail?.Customer.DriverLicenseDate is { } d && (DateTime.Today - d).TotalDays < 365 * 2;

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
            if (Detail.Summary.Status != RentalStatus.Reserved)
            {
                await Dialogs.AlertAsync("Teslim", "Bu kiralama teslim için uygun değil.");
                await Shell.Current.GoToAsync("..");
                return;
            }
            PickupMileage = Detail.Vehicle.Mileage;
            HasSignature = Detail.HasSignature;
            foreach (var p in Detail.Photos.Where(p => p.Stage == InspectionStage.Pickup))
                Slots.First(s => s.Angle == p.Angle).PhotoUrl = Api.AbsoluteUrl(p.Url);
            var vehicle = await Api.GetVehicleAsync(Detail.Vehicle.Id);
            ExistingDamages.Clear();
            foreach (var d in vehicle.OpenDamages) ExistingDamages.Add(d);
            UpdateProgress();
        });
    }

    private void UpdateProgress()
    {
        var done = Slots.Count(s => s.IsDone);
        PhotoProgress = $"{done}/{Slots.Count}";
        AllPhotosTaken = done == Slots.Count;
        InspectionHelpers.MarkNext(Slots);
        OnPropertyChanged(nameof(PrimaryText));
        OnPropertyChanged(nameof(NextSlotText));
    }

    [RelayCommand]
    private async Task PrimaryAsync()
    {
        if (Step == 2 && NextSlot is { } slot) await CaptureAsync(slot);
        else if (Step == 4) await CompleteAsync();
        else await NextAsync();
    }

    [RelayCommand]
    private void SelectFuel(FuelLevel level) => PickupFuel = level;

    private async Task NextAsync()
    {
        switch (Step)
        {
            case 1 when !(IdentityChecked && LicenseChecked):
                await Dialogs.AlertAsync("Kimlik kontrolü", "Kimlik ve ehliyetin aslını gördüğünüzü onaylayın.");
                return;
            case 2 when !AllPhotosTaken:
                await Dialogs.AlertAsync("Fotoğraflar", $"Tüm açıların fotoğrafı zorunlu. Çekilen: {PhotoProgress}.");
                return;
            case 3 when Detail is not null && PickupMileage < Detail.Vehicle.Mileage:
                await Dialogs.AlertAsync("Kilometre", $"Çıkış km, aracın kayıtlı km'sinden ({Detail.Vehicle.Mileage:N0}) küçük olamaz.");
                return;
        }
        if (Step < 4) Step++;
    }

    [RelayCommand]
    private async Task BackAsync()
    {
        if (Step > 1) Step--;
        else await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task CaptureAsync(PhotoSlot slot)
    {
        await RunAsync(async () =>
        {
            await InspectionHelpers.CaptureAndUploadAsync(Api, _photos, _id, InspectionStage.Pickup, slot);
            UpdateProgress();
        }, showBusy: false);
    }

    [RelayCommand]
    private async Task AddDamageAsync()
    {
        var angleName = await Dialogs.ActionSheetAsync("Hasar hangi açıda?", Slots.Select(s => s.Name).ToArray());
        if (angleName is null) return;
        var slot = Slots.First(s => s.Name == angleName);
        var description = await Shell.Current.CurrentPage.DisplayPromptAsync("Mevcut hasar", "Kısa açıklama (ör. tampon çizik 4 cm)", "Kaydet", "Vazgeç");
        if (string.IsNullOrWhiteSpace(description)) return;
        await RunAsync(async () =>
        {
            var damage = await Api.AddDamageAsync(_id, new AddDamageRequest(InspectionStage.Pickup, slot.Angle, description, DamageSeverity.Minor, null));
            ExistingDamages.Add(damage);
        });
    }

    /// <summary>Sayfadaki imza alanından gelen PNG'yi yükler.</summary>
    public async Task SaveSignatureAsync(Stream png)
    {
        await RunAsync(async () =>
        {
            await Api.UploadSignatureAsync(_id, png);
            HasSignature = true;
        });
    }

    private async Task CompleteAsync()
    {
        if (!HasSignature)
        {
            await Dialogs.AlertAsync("İmza", "Teslim için müşterinin imzası gerekli. İmzayı alıp 'İmzayı kaydet'e dokunun.");
            return;
        }
        RentalDetailDto? delivered = null;
        var ok = await RunAsync(async () => delivered = await Api.DeliverAsync(_id, new DeliverRequest(PickupMileage, PickupFuel, KabisReported)));
        if (!ok || delivered is null) return;
        WeakReferenceMessenger.Default.Send(new RentalChangedMessage(_id));

        if (await Dialogs.ConfirmAsync("Araç teslim edildi", "Sözleşmeyi müşteriye şimdi göndermek ister misiniz?", "Gönder", "Daha sonra"))
        {
            await RunAsync(async () =>
            {
                var path = await Api.DownloadContractAsync(_id, delivered.Summary.ContractNumber);
                await Share.Default.RequestAsync(new ShareFileRequest
                {
                    Title = $"Kira sözleşmesi {delivered.Summary.ContractNumber}",
                    File = new ShareFile(path, "application/pdf"),
                });
            });
        }
        await Shell.Current.GoToAsync("..");
    }
}
