using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public partial class RentalDetailViewModel : BaseViewModel, IQueryAttributable, IRecipient<RentalChangedMessage>
{
    private readonly AuthService _auth;
    private int _id;

    public RentalDetailViewModel(ApiClient api, IDialogService dialogs, AuthService auth) : base(api, dialogs)
    {
        _auth = auth;
        WeakReferenceMessenger.Default.Register(this);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanDeliver), nameof(CanReturn), nameof(CanCancel), nameof(StatusText),
        nameof(IsReservedOrLater), nameof(IsActiveOrLater), nameof(IsCompleted), nameof(KabisText), nameof(HasBalance), nameof(HasAction),
        nameof(PaidRatio), nameof(VehicleText), nameof(DepositText), nameof(DurationText), nameof(ReturnDate), nameof(CanEdit), nameof(CanExtend), nameof(CanMarkKabis), nameof(HasExtensions), nameof(DocumentsText))]
    private RentalDetailDto? _detail;

    public bool CanDeliver => Detail?.Summary.Status == RentalStatus.Reserved;
    public bool CanReturn => Detail?.Summary.Status == RentalStatus.Active;
    public bool CanCancel => Detail?.Summary.Status == RentalStatus.Reserved && _auth.IsAdminOrOffice;
    public bool CanEdit => CanDeliver && _auth.IsAdminOrOffice;
    public bool CanExtend => CanReturn && _auth.IsAdminOrOffice;
    public bool HasExtensions => Detail?.Extensions.Count > 0;

    /// <summary>Sıradaki yapılmamış KABİS bildirimi.</summary>
    private InspectionStage? PendingKabis => Detail switch
    {
        null => null,
        { KabisPickupReported: false, Summary.Status: RentalStatus.Active or RentalStatus.Completed } => InspectionStage.Pickup,
        { KabisReturnReported: false, Summary.Status: RentalStatus.Completed } => InspectionStage.Return,
        _ => null,
    };
    public bool CanMarkKabis => PendingKabis is not null;

    public string DocumentsText => Detail?.DocumentsCheckedAt is { } at
        ? $"Kimlik ve ehliyetin aslı görüldü: {at:dd.MM.yyyy HH:mm}{(Detail.DocumentsCheckedBy is { } by ? $", {by}" : "")}"
        : "Kimlik kontrolü kaydı yok";

    public bool IsReservedOrLater => Detail is not null && Detail.Summary.Status != RentalStatus.Cancelled;
    public bool IsActiveOrLater => Detail?.Summary.Status is RentalStatus.Active or RentalStatus.Completed;
    public bool IsCompleted => Detail?.Summary.Status == RentalStatus.Completed;
    public bool HasBalance => Detail?.Summary.Balance > 0;
    public bool HasAction => CanDeliver || CanReturn || IsCompleted;
    public double PaidRatio => Detail is { Summary.TotalAmount: > 0 } d ? (double)(d.PaidAmount / d.Summary.TotalAmount) : 0;
    public string VehicleText => Detail?.Vehicle is { } v ? $"{v.Mileage.ToString("N0", App.Turkish)} km, {v.FuelType.GetDisplayName().ToLower(App.Turkish)}, {v.Transmission.GetDisplayName().ToLower(App.Turkish)}" : "";
    public string DurationText => Detail is null ? "" : $"{Detail.Days} gün";
    public DateTime? ReturnDate => Detail?.Summary.ActualReturnDate ?? Detail?.Summary.EndDate;

    public string DepositText => Detail switch
    {
        null => "",
        { DepositHeld: > 0 } => "Tutulan depozito",
        { Summary.Status: RentalStatus.Reserved } => "Depozito, teslimde alınacak",
        _ => "Depozito",
    };

    public string StatusText => Detail?.Summary.Status.GetDisplayName() ?? "";

    public string KabisText => Detail is null ? "" :
        $"Teslim: {(Detail.KabisPickupReported ? "bildirildi" : "bekliyor")} · İade: {(Detail.KabisReturnReported ? "bildirildi" : "bekliyor")}";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        _ = LoadAsync();
    }

    public void Receive(RentalChangedMessage message)
    {
        if (message.RentalId == _id) _ = LoadAsync();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_id == 0) return;
        await RunAsync(async () =>
        {
            var d = await Api.GetRentalAsync(_id);
            // Fotoğraf adresleri sunucuda göreli; Image için mutlak adrese çevir.
            Detail = d with { Photos = d.Photos.Select(p => p with { Url = Api.AbsoluteUrl(p.Url) }).ToList(),
                Documents = d.Documents.Select(x => x with { Url = Api.AbsoluteUrl(x.Url) }).ToList() };
            Title = Detail.Summary.ContractNumber;
        });
    }

    [RelayCommand]
    private Task EditAsync() => GoToAsync("rentaledit", new Dictionary<string, object> { ["id"] = _id });

    [RelayCommand]
    private Task ExtendAsync() => GoToAsync("extend", new Dictionary<string, object> { ["id"] = _id });

    [RelayCommand]
    private async Task MarkKabisAsync()
    {
        if (PendingKabis is not { } stage) return;
        if (await RunAsync(() => Api.MarkKabisAsync(_id, stage))) await LoadAsync();
    }

    /// <summary>Yanlış girilen ödemeyi nedeniyle iptal eder; kayıt listede üstü çizili kalır.</summary>
    [RelayCommand]
    private async Task VoidPaymentAsync(PaymentDto payment)
    {
        if (!_auth.IsAdminOrOffice || payment.VoidedAt is not null || payment.Method == PaymentMethod.DepositOffset) return;
        var reason = await Shell.Current.CurrentPage.DisplayPromptAsync("Ödemeyi iptal et",
            $"{payment.Type.GetDisplayName()}, {Converters.MoneyConverter.Format(payment.Amount)}. Kayıt silinmez, hesaptan çıkar. İptal nedeni:", "İptal et", "Vazgeç", maxLength: 300);
        if (string.IsNullOrWhiteSpace(reason)) return;
        if (await RunAsync(() => Api.VoidPaymentAsync(_id, payment.Id, reason))) WeakReferenceMessenger.Default.Send(new RentalChangedMessage(_id));
    }

    [RelayCommand]
    private Task DeliverAsync() => GoToAsync("delivery", new Dictionary<string, object> { ["id"] = _id });

    [RelayCommand]
    private Task ReturnAsync() => GoToAsync("return", new Dictionary<string, object> { ["id"] = _id });

    [RelayCommand]
    private Task AddPaymentAsync() => GoToAsync("payment", new Dictionary<string, object> { ["id"] = _id });

    [RelayCommand]
    private Task OpenCustomerAsync() =>
        Detail is null ? Task.CompletedTask : GoToAsync("customer", new Dictionary<string, object> { ["id"] = Detail.Customer.Id });

    [RelayCommand]
    private Task OpenVehicleAsync() =>
        Detail is null ? Task.CompletedTask : GoToAsync("vehicle", new Dictionary<string, object> { ["id"] = Detail.Vehicle.Id });

    [RelayCommand]
    private async Task CancelAsync()
    {
        if (!await Dialogs.ConfirmAsync("Rezervasyonu iptal et", "Bu rezervasyon iptal edilsin mi?", "İptal et", "Vazgeç")) return;
        RentalDetailDto? cancelled = null;
        await RunAsync(async () => cancelled = await Api.CancelAsync(_id));
        if (cancelled is null) return;
        WeakReferenceMessenger.Default.Send(new RentalChangedMessage(_id));
        var held = cancelled.DepositHeld + cancelled.PaidAmount;
        if (held > 0 && await Dialogs.ConfirmAsync("Müşteriye iade", $"Bu rezervasyon için {Converters.MoneyConverter.Format(held)} alınmış. İadesini şimdi girmek ister misiniz?", "İadeyi gir", "Daha sonra"))
            await AddPaymentAsync();
    }

    [RelayCommand]
    private async Task ShareContractAsync()
    {
        if (Detail is null) return;
        await RunAsync(async () =>
        {
            var path = await Api.DownloadContractAsync(_id, Detail.Summary.ContractNumber);
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = $"Kira sözleşmesi {Detail.Summary.ContractNumber}",
                File = new ShareFile(path, "application/pdf"),
            });
        });
    }

    /// <summary>Sözleşmeyi telefondaki PDF görüntüleyicide açar.</summary>
    [RelayCommand]
    private Task PreviewContractAsync() => OpenPdfAsync("Kira sözleşmesi", n => Api.DownloadContractAsync(_id, n));

    [RelayCommand]
    private Task PreviewReturnReportAsync() => OpenPdfAsync("İade belgesi", n => Api.DownloadReturnReportAsync(_id, n));

    private async Task OpenPdfAsync(string title, Func<string, Task<string>> download)
    {
        if (Detail is null) return;
        await RunAsync(async () =>
        {
            var path = await download(Detail.Summary.ContractNumber);
            var opened = await Launcher.Default.OpenAsync(new OpenFileRequest(title, new ReadOnlyFile(path, "application/pdf")));
            if (!opened) throw new ApiException("Bu cihazda PDF açacak bir uygulama yok. Belgeyi Paylaş ile gönderebilirsiniz.");
        });
    }

    [RelayCommand]
    private void Call()
    {
        if (Detail is not null && PhoneDialer.Default.IsSupported) PhoneDialer.Default.Open(Detail.Customer.Phone);
    }

    [RelayCommand]
    private async Task WhatsAppAsync()
    {
        if (Detail is null) return;
        await Launcher.Default.OpenAsync(PhoneFormat.WhatsAppUrl(Detail.Customer.Phone));
    }
}
