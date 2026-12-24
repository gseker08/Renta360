using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>İade sihirbazı: açı açı teslim/iade fotoğraf karşılaştırması → km, yakıt, ek ücretler → tahsilat ve depozito.</summary>
public partial class ReturnViewModel : BaseViewModel, IQueryAttributable, IRecipient<DamagesChangedMessage>
{
    private readonly PhotoService _photos;
    private int _id;
    private string? _suggestedFuelNote;

    public ReturnViewModel(ApiClient api, IDialogService dialogs, PhotoService photos) : base(api, dialogs)
    {
        _photos = photos;
        WeakReferenceMessenger.Default.Register(this);
        foreach (var line in ChargeLines)
            line.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ChargeLine.Amount)) OnPropertyChanged(nameof(ExtraTotal)); };
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsStep1), nameof(IsStep2), nameof(IsStep3), nameof(StepText), nameof(StepTitle), nameof(PrimaryText))]
    private int _step = 1;

    public bool IsStep1 => Step == 1;
    public bool IsStep2 => Step == 2;
    public bool IsStep3 => Step == 3;
    public string StepText => $"İade, adım {Step} / 3";
    public string StepTitle => Step switch { 1 => "Karşılaştırma", 2 => "Km ve ek ücretler", _ => "Tahsilat" };

    /// <summary>Karşılaştırılan açı.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PrimaryText))] private PhotoSlot? _selected;

    /// <summary>Alt düğme sıradaki işi söyler: çek, sonraki açıya geç ya da ücretlere geç.</summary>
    public string PrimaryText => Step == 3 ? "İadeyi tamamla"
        : Step == 2 ? "Tahsilata geç"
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

    /// <summary>Ek ücret kalemleri; not, belgelerde kalemin yanında yazar.</summary>
    public IReadOnlyList<ChargeLine> ChargeLines { get; } = new[]
    {
        new ChargeLine(ChargeType.Fuel, "Not, ör. 1/4 depo"),
        new ChargeLine(ChargeType.Cleaning, "Not, ör. iç yıkama"),
        new ChargeLine(ChargeType.Damage, "Not, ör. kapı boyası"),
        new ChargeLine(ChargeType.Toll, "Not, ör. 3 geçiş"),
        new ChargeLine(ChargeType.Other, "Not"),
    };
    [ObservableProperty] private string? _returnNotes;
    [ObservableProperty] private bool _kabisReported;

    public decimal ExtraTotal => ChargeLines.Sum(c => c.Amount);

    partial void OnReturnFuelChanged(FuelLevel value) => SuggestFuelNote();

    /// <summary>Eksik yakıtı not olarak yazar. Kullanıcının yazdığı nota dokunmaz.</summary>
    private void SuggestFuelNote()
    {
        var line = ChargeLines[0];
        if (!string.IsNullOrEmpty(line.Note) && line.Note != _suggestedFuelNote) return;
        var missing = (int)(Detail?.PickupFuel ?? ReturnFuel) - (int)ReturnFuel;
        line.Note = _suggestedFuelNote = missing <= 0 ? null : missing == (int)FuelLevel.Full ? "1 depo" : $"{((FuelLevel)missing).GetDisplayName()} depo";
    }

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
                slot.PickupTakenAt = item.PickupPhoto?.TakenAt;
                slot.TakenAt = item.ReturnPhoto?.TakenAt;
                slot.IsNoDifference = item.ReturnPhoto?.NoDifferenceAt is not null;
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
        await GoToAsync("damage", DamageViewModel.Query(_id, InspectionStage.Return, slot.Angle));
    }

    public void Receive(DamagesChangedMessage message)
    {
        if (message.RentalId != _id) return;
        _ = RunAsync(async () =>
        {
            foreach (var item in await Api.GetComparisonAsync(_id))
            {
                var slot = Slots.First(s => s.Angle == item.Angle);
                slot.IsNoDifference = item.ReturnPhoto?.NoDifferenceAt is not null;
                ApplyDamages(slot, item.Damages);
            }
            UpdateProgress();
        }, showBusy: false);
    }

    [RelayCommand]
    private void SelectSlot(PhotoSlot slot)
    {
        foreach (var s in Slots) s.IsSelected = ReferenceEquals(s, slot);
        Selected = slot;
    }

    /// <summary>"Fark yok": kontrolü kaydeder, sıradaki eksik açıya, eksik yoksa listedeki sonraki açıya geçer.</summary>
    [RelayCommand]
    private async Task NoDifferenceAsync()
    {
        if (Selected is not { } slot) return;
        if (!slot.IsNoDifference)
        {
            if (!await RunAsync(() => Api.MarkNoDifferenceAsync(_id, slot.Angle))) return;
            slot.IsNoDifference = true;
        }
        if (Selected != slot) return;
        SelectSlot(NextMissing ?? Slots[(Slots.IndexOf(Selected) + 1) % Slots.Count]);
    }

    [RelayCommand]
    private void SelectFuel(FuelLevel level) => ReturnFuel = level;

    [RelayCommand]
    private async Task PrimaryAsync()
    {
        if (Step == 3) await CompleteAsync();
        else if (Step == 2) await GoToSettlementAsync();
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

    // ---- Adım 3: tahsilat ve depozito ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Balance), nameof(HasBalance), nameof(HasDeposit), nameof(OverpaidText))]
    private ReturnQuoteDto? _quote;

    public ObservableCollection<SettlementLine> Lines { get; } = new();
    [ObservableProperty] private IReadOnlyList<SettlementOption> _options = Array.Empty<SettlementOption>();

    /// <summary>Kalan tutarın nasıl kapanacağı. Seçilmezse tutar açık bakiye kalır.</summary>
    [ObservableProperty] private SettlementOption? _selectedOption;

    /// <summary>Depozitonun geri verileceği yöntem; null ise depozito tutulmaya devam eder.</summary>
    [ObservableProperty] private PaymentMethod? _refundMethod = PaymentMethod.Cash;

    public decimal Balance => Math.Max(0, Quote?.Balance ?? 0);
    public bool HasBalance => Balance > 0;
    public bool HasDeposit => Quote?.DepositHeld > 0;
    public string? OverpaidText => Quote?.Balance < 0
        ? $"Müşteri {Converters.MoneyConverter.Format(-Quote.Balance)} fazla ödemiş. İade tamamlanınca kiralama detayındaki Tahsilat düğmesinden \"Kira İadesi\" olarak girin."
        : null;

    public decimal DepositOffset => SelectedOption?.Method == PaymentMethod.DepositOffset ? Math.Min(Balance, Quote?.DepositHeld ?? 0) : 0;
    private decimal Collected => SelectedOption is { } o && o.Method != PaymentMethod.DepositOffset ? Balance : 0;
    private decimal Remaining => Balance - DepositOffset - Collected;

    // Borç açık kalıyorsa depozito güvence olarak tutulur.
    public decimal DepositRefund => RefundMethod is null || Remaining > 0 ? 0 : (Quote?.DepositHeld ?? 0) - DepositOffset;
    public bool HasOffset => DepositOffset > 0;
    public string DepositOffsetText => "− " + Converters.MoneyConverter.Format(DepositOffset);

    public string RefundText => Remaining > 0 ? "Borç kapanmadığı için depozito tutuluyor"
        : RefundMethod is { } m ? $"{m.GetDisplayName()} ile, değiştirmek için dokunun"
        : "Şimdi iade edilmeyecek, değiştirmek için dokunun";

    public string? RemainingText => Remaining <= 0 ? null
        : SelectedOption is null ? $"Yöntem seçilmezse {Converters.MoneyConverter.Format(Remaining)} açık bakiye kalır."
        : $"Depozito yetmiyor, {Converters.MoneyConverter.Format(Remaining)} açık bakiye kalır.";

    partial void OnSelectedOptionChanged(SettlementOption? value) => NotifySettlement();
    partial void OnRefundMethodChanged(PaymentMethod? value) => NotifySettlement();

    private void NotifySettlement()
    {
        OnPropertyChanged(nameof(DepositOffset));
        OnPropertyChanged(nameof(DepositOffsetText));
        OnPropertyChanged(nameof(HasOffset));
        OnPropertyChanged(nameof(DepositRefund));
        OnPropertyChanged(nameof(RefundText));
        OnPropertyChanged(nameof(RemainingText));
    }

    private List<ChargeDto> Charges => ChargeLines.Where(c => c.Amount != 0)
        .Select(c => new ChargeDto(c.Type, c.Amount, string.IsNullOrWhiteSpace(c.Note) ? null : c.Note.Trim())).ToList();

    private async Task GoToSettlementAsync()
    {
        if (Detail is null) return;
        if (ReturnMileage < (Detail.PickupMileage ?? 0))
        {
            await Dialogs.AlertAsync("Kilometre", $"Dönüş km, çıkış km'sinden ({Detail.PickupMileage:N0}) küçük olamaz.");
            return;
        }
        if (Charges.Any(c => c.Amount < 0))
        {
            await Dialogs.AlertAsync("Ek ücretler", "Ek ücret negatif olamaz.");
            return;
        }
        ReturnQuoteDto? quote = null;
        var ok = await RunAsync(async () => quote = await Api.GetReturnQuoteAsync(_id, ReturnDate.Date + ReturnTime, ExtraTotal));
        if (!ok || quote is null) return;

        Quote = quote;
        Lines.Clear();
        Lines.Add(new SettlementLine($"{quote.Days} gün kira", Converters.MoneyConverter.Format(quote.RentAmount)));
        if (quote.Discount > 0) Lines.Add(new SettlementLine("İndirim", "− " + Converters.MoneyConverter.Format(quote.Discount)));
        foreach (var c in Charges) Lines.Add(new SettlementLine(c.Type.GetDisplayName(), Converters.MoneyConverter.Format(c.Amount), c.Description));
        if (quote.PaidAmount > 0) Lines.Add(new SettlementLine("Ödenen", "− " + Converters.MoneyConverter.Format(quote.PaidAmount)));

        var options = new List<SettlementOption>
        {
            new("Kart", PaymentMethod.CreditCard), new("Nakit", PaymentMethod.Cash), new("Havale", PaymentMethod.BankTransfer),
        };
        if (quote.DepositHeld > 0) options.Add(new SettlementOption("Depozito", PaymentMethod.DepositOffset));
        Options = options;
        SelectedOption = null;
        // Depozito alındığı yolla geri verilir.
        RefundMethod = Detail.Payments.LastOrDefault(p => p.Type == PaymentType.Deposit && p.VoidedAt is null)?.Method ?? PaymentMethod.Cash;
        NotifySettlement();
        Step = 3;
    }

    /// <summary>Seçili yönteme yeniden dokunmak seçimi kaldırır.</summary>
    [RelayCommand]
    private void SelectOption(SettlementOption option) => SelectedOption = SelectedOption == option ? null : option;

    [RelayCommand]
    private async Task ChangeRefundMethodAsync()
    {
        if (!HasDeposit || Remaining > 0) return;
        const string keep = "Şimdi iade etme";
        var methods = new[] { PaymentMethod.CreditCard, PaymentMethod.Cash, PaymentMethod.BankTransfer };
        var choice = await Dialogs.ActionSheetAsync("Depozito nasıl iade edilsin?", methods.Select(m => m.GetDisplayName()).Append(keep).ToArray());
        if (choice is null) return;
        RefundMethod = choice == keep ? null : methods.First(m => m.GetDisplayName() == choice);
    }

    private async Task CompleteAsync()
    {
        if (Quote is null) return;
        if (Remaining > 0 && !await Dialogs.ConfirmAsync("Açık bakiye",
                $"{Converters.MoneyConverter.Format(Remaining)} tahsil edilmeden iade tamamlansın mı?{(HasDeposit && !HasOffset ? " Depozito tutulmaya devam eder." : "")}", "Tamamla"))
            return;

        var settlement = new SettlementRequest(DepositOffset, Collected, Collected > 0 ? SelectedOption!.Method : PaymentMethod.Cash,
            DepositRefund, RefundMethod ?? PaymentMethod.Cash);
        RentalDetailDto? result = null;
        var ok = await RunAsync(async () => result = await Api.ReturnAsync(_id,
            new ReturnRequest(ReturnDate.Date + ReturnTime, ReturnMileage, ReturnFuel, ExtraTotal, ReturnNotes, KabisReported, Charges, settlement)));
        if (!ok || result is null) return;
        WeakReferenceMessenger.Default.Send(new RentalChangedMessage(_id));

        var message = result.Summary.Balance > 0 ? $"Açık bakiye: {Converters.MoneyConverter.Format(result.Summary.Balance)}." : "Hesap kapandı.";
        if (result.DepositHeld > 0) message += $" Tutulan depozito: {Converters.MoneyConverter.Format(result.DepositHeld)}.";
        await Dialogs.AlertAsync("Araç iade alındı", message);
        await Shell.Current.GoToAsync("..");
    }
}

/// <summary>İade hesabının bir satırı.</summary>
public record SettlementLine(string Title, string Amount, string? Note = null);

/// <summary>İadede girilen ek ücret kalemi.</summary>
public partial class ChargeLine(ChargeType type, string placeholder) : ObservableObject
{
    public ChargeType Type { get; } = type;
    public string Title { get; } = type.GetDisplayName();
    public string Placeholder { get; } = placeholder;
    public string NoteLabel => $"{Title} notu";
    [ObservableProperty] private decimal _amount;
    [ObservableProperty] private string? _note;
}

/// <summary>Kalan tutarı kapatma yolu.</summary>
public record SettlementOption(string Title, PaymentMethod Method);
