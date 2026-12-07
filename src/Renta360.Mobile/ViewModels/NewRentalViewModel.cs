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

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsStep1), nameof(IsStep2), nameof(IsStep3), nameof(StepTitle))]
    private int _step = 1;

    public bool IsStep1 => Step == 1;
    public bool IsStep2 => Step == 2;
    public bool IsStep3 => Step == 3;
    public string StepTitle => Step switch { 1 => "1 · Müşteri", 2 => "2 · Tarih ve araç", _ => "3 · Fiyat ve özet" };

    // ---- Adım 1 ----
    [ObservableProperty] private string? _customerSearch;
    [ObservableProperty] private CustomerDto? _selectedCustomer;
    public ObservableCollection<CustomerDto> Customers { get; } = new();

    // ---- Adım 2 ----
    [ObservableProperty] private DateTime _startDate;
    [ObservableProperty] private TimeSpan _startTime;
    [ObservableProperty] private DateTime _endDate;
    [ObservableProperty] private TimeSpan _endTime;
    [ObservableProperty] private string _pickupLocation = "Merkez Ofis";
    [ObservableProperty] private string _returnLocation = "Merkez Ofis";
    [ObservableProperty] private VehicleDto? _selectedVehicle;
    public ObservableCollection<VehicleDto> Vehicles { get; } = new();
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
        var customerId = ReadId(query, "customerId");
        if (customerId > 0) _ = PreselectCustomerAsync(customerId);
    }

    public void Receive(CustomerSavedMessage message)
    {
        SelectedCustomer = message.Customer;
        Customers.Insert(0, message.Customer);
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
        if (End <= Start)
        {
            await Dialogs.AlertAsync("Tarih", "Dönüş tarihi alış tarihinden sonra olmalıdır.");
            return;
        }
        await RunAsync(async () =>
        {
            var list = await Api.GetAvailableVehiclesAsync(Start, End);
            Vehicles.Clear();
            foreach (var v in list) Vehicles.Add(v);
            if (SelectedVehicle is not null && Vehicles.All(v => v.Id != SelectedVehicle.Id)) SelectedVehicle = null;
        });
    }

    [RelayCommand]
    private async Task SelectVehicleAsync(VehicleDto vehicle)
    {
        SelectedVehicle = vehicle;
        DailyRate = vehicle.DailyRate;
        Step = 3;
        await RefreshQuoteAsync();
    }

    [RelayCommand]
    private async Task RefreshQuoteAsync()
    {
        if (SelectedVehicle is null) return;
        await RunAsync(async () => Quote = await Api.GetQuoteAsync(SelectedVehicle.Id, Start, End, DailyRate, Discount), showBusy: false);
    }

    [RelayCommand]
    private void Back()
    {
        if (Step > 1) Step--;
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
