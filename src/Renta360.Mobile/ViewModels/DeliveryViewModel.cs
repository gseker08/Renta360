using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Teslim sihirbazı: kimlik → 9 açı fotoğraf ve mevcut hasarlar → km ve yakıt → imza ve teslim.</summary>
public partial class DeliveryViewModel : BaseViewModel, IQueryAttributable, IRecipient<DamagesChangedMessage>
{
    private readonly PhotoService _photos;
    private int _id;

    public DeliveryViewModel(ApiClient api, IDialogService dialogs, PhotoService photos) : base(api, dialogs)
    {
        _photos = photos;
        WeakReferenceMessenger.Default.Register(this);
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsStep1), nameof(IsStep2), nameof(IsStep3), nameof(IsStep4), nameof(StepText), nameof(StepTitle), nameof(PrimaryText), nameof(IsCapture))]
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
        1 => RequireDocuments && NextDocument is { } d ? $"{DocumentAccusative(d.Type)} çek" : "Fotoğraflara geç",
        2 => NextSlot is { } s ? $"{s.Name} fotoğrafını çek" : "Km ve yakıta geç",
        3 => "İmzaya geç",
        _ => "Teslimi tamamla",
    };

    /// <summary>Alt düğme kamerayı mı açacak?</summary>
    public bool IsCapture => (Step == 1 && RequireDocuments && NextDocument is not null) || (Step == 2 && NextSlot is not null);

    private PhotoSlot? NextSlot => Slots.FirstOrDefault(s => s.IsMissing);
    public string NextSlotText => NextSlot?.Name ?? "Km ve yakıt";

    [ObservableProperty, NotifyPropertyChangedFor(nameof(LicenseText), nameof(LicenseBadge), nameof(LicenseWarning))]
    private RentalDetailDto? _detail;

    [ObservableProperty] private bool _originalsChecked;

    /// <summary>İşletme ayarı: kapalıysa belge fotoğrafı çekilmeden devam edilebilir.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PrimaryText), nameof(IsCapture))] private bool _requireDocuments = true;

    public IReadOnlyList<DocumentSlot> Documents { get; } = Enum.GetValues<DocumentType>().Select(t => new DocumentSlot(t)).ToList();
    private DocumentSlot? NextDocument => Documents.FirstOrDefault(d => !d.IsDone);
    public string DocumentProgress => $"{Documents.Count(d => d.IsDone)} / {Documents.Count}";

    private static string DocumentAccusative(DocumentType type) => type switch
    {
        DocumentType.IdentityFront => "Kimlik önünü",
        DocumentType.LicenseFront => "Ehliyet önünü",
        _ => "Ehliyet arkasını",
    };

    public ObservableCollection<PhotoSlot> Slots { get; } = new(Enum.GetValues<PhotoAngle>().Select(a => new PhotoSlot(a)));
    public ObservableCollection<DeliveryDamage> ExistingDamages { get; } = new();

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
            var identity = c.IdentityNumber is { Length: > 6 } n ? $"T.C. {n[..3]}{new string('•', n.Length - 6)}{n[^3..]}" : "T.C. kayıtlı değil";
            var license = c.DriverLicenseNumber is null ? "ehliyet kayıtlı değil"
                : c.DriverLicenseDate is { } d ? $"ehliyet {c.DriverLicenseNumber}, {d.Year}" : $"ehliyet {c.DriverLicenseNumber}";
            return $"{identity}, {license}";
        }
    }

    public string? LicenseBadge => Detail?.Customer.DriverLicenseDate is { } d
        ? (DateTime.Today - d).TotalDays < 365 ? "Ehliyet 1 yıldan yeni" : $"Ehliyet {(int)((DateTime.Today - d).TotalDays / 365.25)} yıllık"
        : null;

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
            foreach (var d in Detail.Documents)
            {
                var slot = Documents.First(s => s.Type == d.Type);
                slot.ImageUrl = Api.AbsoluteUrl(d.Url);
                slot.TakenAt = d.TakenAt;
            }
            RequireDocuments = (await Api.GetCompanySettingsAsync()).RequireDocumentPhotos;
            await LoadDamagesAsync();
            UpdateProgress();
        });
    }

    private async Task LoadDamagesAsync()
    {
        var vehicle = await Api.GetVehicleAsync(Detail!.Vehicle.Id);
        ExistingDamages.Clear();
        foreach (var d in vehicle.OpenDamages) ExistingDamages.Add(new DeliveryDamage(d, _id));
    }

    public void Receive(DamagesChangedMessage message)
    {
        if (message.RentalId == _id) _ = RunAsync(LoadDamagesAsync, showBusy: false);
    }

    private void UpdateProgress()
    {
        var done = Slots.Count(s => s.IsDone);
        PhotoProgress = $"{done}/{Slots.Count}";
        AllPhotosTaken = done == Slots.Count;
        InspectionHelpers.MarkNext(Slots);
        OnPropertyChanged(nameof(PrimaryText));
        OnPropertyChanged(nameof(IsCapture));
        OnPropertyChanged(nameof(NextSlotText));
        OnPropertyChanged(nameof(DocumentProgress));
    }

    [RelayCommand]
    private async Task CaptureDocumentAsync(DocumentSlot slot)
    {
        if (slot.IsUploading) return;
        await RunAsync(async () =>
        {
            var file = await _photos.CaptureAsync();
            if (file is null) return;
            slot.IsUploading = true;
            try
            {
                await using var stream = await file.OpenReadAsync();
                var type = string.IsNullOrWhiteSpace(file.ContentType) ? "image/jpeg" : file.ContentType;
                var saved = await Api.UploadDocumentAsync(_id, slot.Type, stream, type, DateTime.Now);
                slot.ImageUrl = Api.AbsoluteUrl(saved.Url);
                slot.TakenAt = saved.TakenAt;
            }
            finally
            {
                slot.IsUploading = false;
            }
            UpdateProgress();
        }, showBusy: false);
    }

    [RelayCommand]
    private async Task PrimaryAsync()
    {
        if (Step == 1 && RequireDocuments && NextDocument is { } document) await CaptureDocumentAsync(document);
        else if (Step == 2 && NextSlot is { } slot) await CaptureAsync(slot);
        else if (Step == 4) await CompleteAsync();
        else await NextAsync();
    }

    [RelayCommand]
    private void SelectFuel(FuelLevel level) => PickupFuel = level;

    private async Task NextAsync()
    {
        switch (Step)
        {
            case 1 when !OriginalsChecked:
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
        await GoToAsync("damage", DamageViewModel.Query(_id, InspectionStage.Pickup, slot.Angle));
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
        var ok = await RunAsync(async () => delivered = await Api.DeliverAsync(_id, new DeliverRequest(PickupMileage, PickupFuel, KabisReported, OriginalsChecked)));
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

/// <summary>Teslimin ilk adımındaki belge fotoğrafı.</summary>
public partial class DocumentSlot : ObservableObject
{
    public DocumentSlot(DocumentType type) => Type = type;

    public DocumentType Type { get; }
    public string Name => Type.GetDisplayName();

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsDone), nameof(StatusText))] private string? _imageUrl;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(StatusText))] private DateTime? _takenAt;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(StatusText))] private bool _isUploading;

    public bool IsDone => ImageUrl is not null;
    public string StatusText => IsUploading ? "Yükleniyor" : IsDone ? $"{TakenAt:HH:mm}" : "Çekilmedi";
}

/// <summary>Teslimde görünen açık hasar; önceki kiralamadan mı kaldı, bu teslimde mi eklendi yazar.</summary>
public record DeliveryDamage(DamageDto Damage, int RentalId)
{
    public string Note => $"{Damage.Angle.GetDisplayName()}, {(Damage.RentalId == RentalId ? "bu teslimde eklendi" : Damage.RentalId is null ? "önceden kayıtlı" : "önceki kiralamadan")}";
}
