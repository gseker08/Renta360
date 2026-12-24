using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>3 adımlı yeni kiralama: müşteri → tarih ve araç → fiyat ve özet.</summary>
public partial class NewRentalViewModel : BaseViewModel, IQueryAttributable, IRecipient<CustomerSavedMessage>
{
    public NewRentalViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs)
    {
        var start = DateTime.Now.Date.AddHours(DateTime.Now.Hour + 1);
        StartDate = start.Date; StartTime = start.TimeOfDay;
        EndDate = start.Date.AddDays(1); EndTime = start.TimeOfDay;
        WeakReferenceMessenger.Default.Register(this);
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsStep1), nameof(IsStep2), nameof(IsStep3), nameof(StepTitle), nameof(StepText))]
    private int _step = 1;

    public bool IsStep1 => Step == 1;
    public bool IsStep2 => Step == 2;
    public bool IsStep3 => Step == 3;
    public string StepTitle => Step switch { 1 => "Müşteri", 2 => "Tarih ve araç", _ => "Fiyat ve özet" };
    public string StepText => $"Adım {Step} / 3";

    // ---- Adım 1 ----
    [ObservableProperty] private string? _customerSearch;
    [ObservableProperty] private CustomerDto? _selectedCustomer;

    /// <summary>"Düşük risk, 3 kiralama". Bilgi amaçlıdır; alınamazsa telefon gösterilir.</summary>
    [ObservableProperty] private string? _customerNote;
    public ObservableCollection<CustomerDto> Customers { get; } = new();

    // ---- Adım 2 ----
    [ObservableProperty, NotifyPropertyChangedFor(nameof(DurationText), nameof(RentalDays))] private DateTime _startDate;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(DurationText), nameof(RentalDays))] private TimeSpan _startTime;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(DurationText), nameof(RentalDays))] private DateTime _endDate;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(DurationText), nameof(RentalDays))] private TimeSpan _endTime;
    [ObservableProperty] private string? _dateError;
    [ObservableProperty] private string _pickupLocation = "Merkez Ofis";
    [ObservableProperty] private string _returnLocation = "Merkez Ofis";
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasVehicle), nameof(VehicleName), nameof(VehicleSpec))] private VehicleDto? _selectedVehicle;
    [ObservableProperty] private string _availableText = "";
    [ObservableProperty] private VehicleChip? _selectedChip;
    private List<VehicleDto> _available = new();
    private int _loadVersion;
    private int _preferredVehicleId;

    /// <summary>Filtreden geçen müsait araçlar.</summary>
    public ObservableCollection<VehicleDto> Vehicles { get; } = new();
    public ObservableCollection<VehicleChip> Chips { get; } = new();
    public bool HasVehicle => SelectedVehicle is not null;
    public string VehicleName => SelectedVehicle is { } v ? $"{v.Brand} {v.Model}" : "Araç seçin";
    public string VehicleSpec => SelectedVehicle is { } v
        ? $"{v.FuelType.GetDisplayName()}, {v.Transmission.GetDisplayName().ToLower(App.Turkish)}, {v.Year}"
        : "Listeden bir araca dokunun";
    public string DurationText => RentalDays > 0 ? $"{RentalDays} gün" : "–";

    /// <summary>Başlayan her 24 saat bir gündür (sunucudaki hesapla aynı); tarih hatalıysa 0.</summary>
    public int RentalDays => End > Start ? Math.Max(1, (int)Math.Ceiling((End - Start).TotalDays - 0.0001)) : 0;
    public DateTime Start => StartDate.Date + StartTime;
    public DateTime End => EndDate.Date + EndTime;

    // ---- Adım 3 ----
    [ObservableProperty] private decimal _dailyRate;
    [ObservableProperty] private decimal _discount;
    [ObservableProperty] private decimal _deposit;
    [ObservableProperty] private string? _notes;
    [ObservableProperty] private PriceQuoteDto? _quote;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _preferredVehicleId = ReadId(query, "vehicleId");
        var customerId = ReadId(query, "customerId");
        if (customerId > 0) _ = PreselectCustomerAsync(customerId);
    }

    public void Receive(CustomerSavedMessage message)
    {
        SelectedCustomer = message.Customer;
        Customers.Insert(0, message.Customer);
    }

    partial void OnSelectedCustomerChanged(CustomerDto? value)
    {
        CustomerNote = value?.Phone;
        if (value is not null) _ = LoadCustomerNoteAsync(value.Id);
    }

    private async Task LoadCustomerNoteAsync(int id)
    {
        try
        {
            var risk = (await Api.GetCustomerAsync(id)).Risk;
            var level = risk.Level switch { RiskLevel.Low => "Düşük risk", RiskLevel.Medium => "Orta risk", _ => "Yüksek risk" };
            if (SelectedCustomer?.Id == id) CustomerNote = $"{level}, {risk.RentalCount} kiralama";
        }
        catch (ApiException) { }
    }

    [RelayCommand]
    public async Task LoadCustomersAsync()
    {
        await RunAsync(async () =>
        {
            var list = await Api.GetCustomersAsync(CustomerSearch);
            Customers.Clear();
            foreach (var c in list) Customers.Add(c);
        });
    }

    private async Task PreselectCustomerAsync(int id)
    {
        await RunAsync(async () =>
        {
            var detail = await Api.GetCustomerAsync(id);
            SelectedCustomer = detail.Customer;
        });
        if (SelectedCustomer is not null && !SelectedCustomer.IsBlacklisted) await GoToStep2Async();
    }

    [RelayCommand]
    private async Task SelectCustomerAsync(CustomerDto customer)
    {
        if (customer.IsBlacklisted)
        {
            await Dialogs.AlertAsync("Kara liste", $"{customer.FullName} kara listede olduğu için kiralama yapılamaz.");
            return;
        }
        SelectedCustomer = customer;
        await GoToStep2Async();
    }

    [RelayCommand]
    private Task NewCustomerAsync() => GoToAsync("customeredit");

    private async Task GoToStep2Async()
    {
        Step = 2;
        await LoadVehiclesAsync();
    }

    [RelayCommand]
    private async Task LoadVehiclesAsync()
    {
        var version = ++_loadVersion;
        if (End <= Start)
        {
            DateError = "Dönüş tarihi alış tarihinden sonra olmalıdır.";
            _available = new List<VehicleDto>();
            SelectedVehicle = null;
            Quote = null;
            ApplyChip();
            return;
        }
        DateError = null;
        await RunAsync(async () =>
        {
            var list = await Api.GetAvailableVehiclesAsync(Start, End);
            if (version != _loadVersion) return; // Bu sırada tarih yeniden değişti; son istek geçerli.
            _available = list;
            BuildChips();
            if (_preferredVehicleId > 0)
            {
                // Araç detayından gelindiyse o araç seçili başlar.
                var preferred = _available.FirstOrDefault(v => v.Id == _preferredVehicleId);
                _preferredVehicleId = 0;
                if (preferred is not null)
                {
                    SelectedVehicle = preferred;
                    DailyRate = preferred.DailyRate;
                }
                else await Dialogs.AlertAsync("Araç müsait değil", "Seçtiğiniz araç bu tarihlerde kiralanamıyor. Tarihleri değiştirin veya başka araç seçin.");
            }
            if (SelectedVehicle is not null && _available.All(v => v.Id != SelectedVehicle.Id)) SelectedVehicle = null;
            if (SelectedVehicle is null) Quote = null;
            else
            {
                var quote = await Api.GetQuoteAsync(SelectedVehicle.Id, Start, End, DailyRate, Discount);
                if (version == _loadVersion) Quote = quote;
            }
        }, showBusy: false);
    }

    // Tarih veya saat değişince müsait araçlar kendiliğinden yenilenir.
    partial void OnStartDateChanged(DateTime value) => OnDatesChanged();
    partial void OnStartTimeChanged(TimeSpan value) => OnDatesChanged();
    partial void OnEndDateChanged(DateTime value) => OnDatesChanged();
    partial void OnEndTimeChanged(TimeSpan value) => OnDatesChanged();

    private void OnDatesChanged()
    {
        if (IsStep2) _ = LoadVehiclesAsync();
    }

    private void BuildChips()
    {
        var all = new[]
        {
            new VehicleChip("Tümü", _ => true),
            new VehicleChip("Ekonomik", v => v.Category == VehicleCategory.Economy),
            new VehicleChip("Otomatik", v => v.Transmission == TransmissionType.Automatic),
            new VehicleChip("Dizel", v => v.FuelType == FuelType.Diesel),
            new VehicleChip("Orta sınıf", v => v.Category == VehicleCategory.Compact),
            new VehicleChip("Üst sınıf", v => v.Category == VehicleCategory.Premium),
            new VehicleChip("SUV", v => v.Category == VehicleCategory.Suv),
            new VehicleChip("Ticari", v => v.Category == VehicleCategory.Van),
        };
        var title = SelectedChip?.Title;
        Chips.Clear();
        foreach (var chip in all.Where(c => _available.Any(c.Match))) Chips.Add(chip); // Karşılığı olmayan filtre gösterilmez.
        SelectedChip = Chips.FirstOrDefault(c => c.Title == title) ?? Chips.FirstOrDefault();
        ApplyChip();
    }

    [RelayCommand]
    private void SelectChip(VehicleChip chip)
    {
        SelectedChip = chip;
        ApplyChip();
    }

    private void ApplyChip()
    {
        Vehicles.Clear();
        foreach (var v in _available.Where(v => SelectedChip?.Match(v) ?? true)) Vehicles.Add(v);
        AvailableText = _available.Count == 0 ? "Müsait araç yok" : $"{Vehicles.Count} araç müsait";
    }

    [RelayCommand]
    private async Task SelectVehicleAsync(VehicleDto vehicle)
    {
        SelectedVehicle = vehicle;
        DailyRate = vehicle.DailyRate;
        await RefreshQuoteAsync();
    }

    [RelayCommand]
    private void GoToSummary()
    {
        if (SelectedVehicle is not null && Quote is not null) Step = 3;
    }

    [RelayCommand]
    private async Task RefreshQuoteAsync()
    {
        if (SelectedVehicle is null) return;
        await RunAsync(async () =>
        {
            var vehicleId = SelectedVehicle.Id;
            var quote = await Api.GetQuoteAsync(vehicleId, Start, End, DailyRate, Discount);
            if (SelectedVehicle?.Id == vehicleId) Quote = quote; // Bu sırada başka araca dokunulduysa eski fiyatı yazma.
        }, showBusy: false);
    }

    [RelayCommand]
    private async Task BackAsync()
    {
        if (Step > 1) Step--;
        else await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private Task ReserveAsync() => CreateAsync(deliverNow: false);

    [RelayCommand]
    private Task ReserveAndDeliverAsync() => CreateAsync(deliverNow: true);

    private async Task CreateAsync(bool deliverNow)
    {
        if (SelectedCustomer is null || SelectedVehicle is null) return;
        RentalDetailDto? created = null;
        var ok = await RunAsync(async () => created = await Api.CreateRentalAsync(new CreateRentalRequest
        {
            CustomerId = SelectedCustomer.Id,
            VehicleId = SelectedVehicle.Id,
            StartDate = Start,
            EndDate = End,
            PickupLocation = PickupLocation,
            ReturnLocation = ReturnLocation,
            DailyRate = DailyRate,
            Discount = Discount,
            Deposit = Deposit,
            Notes = Notes,
        }));
        if (!ok || created is null) return;
        WeakReferenceMessenger.Default.Send(new RentalChangedMessage(created.Summary.Id));
        var route = deliverNow ? "../delivery" : "../rental";
        await GoToAsync(route, new Dictionary<string, object> { ["id"] = created.Summary.Id });
    }
}

/// <summary>Müsait araç listesindeki hızlı filtre.</summary>
public record VehicleChip(string Title, Func<VehicleDto, bool> Match);
