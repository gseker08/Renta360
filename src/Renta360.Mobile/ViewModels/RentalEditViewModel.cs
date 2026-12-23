using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Converters;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Teslim edilmemiş rezervasyonun tarihini, aracını ve ücretini değiştirir.</summary>
public partial class RentalEditViewModel : BaseViewModel, IQueryAttributable
{
    private int _id, _version;
    private bool _loaded;
    private List<VehicleDto> _available = new();

    public RentalEditViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) { }

    [ObservableProperty] private RentalDetailDto? _detail;
    [ObservableProperty] private string? _subtitle;
    [ObservableProperty] private DateTime _startDate = DateTime.Today;
    [ObservableProperty] private TimeSpan _startTime;
    [ObservableProperty] private DateTime _endDate = DateTime.Today;
    [ObservableProperty] private TimeSpan _endTime;
    [ObservableProperty] private string? _pickupLocation;
    [ObservableProperty] private string? _returnLocation;
    [ObservableProperty] private decimal _dailyRate;
    [ObservableProperty] private decimal _discount;
    [ObservableProperty] private decimal _deposit;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(VehicleName), nameof(VehicleNote))] private VehicleDto? _vehicle;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(QuoteText))] private PriceQuoteDto? _quote;

    /// <summary>null: henüz sorulmadı ya da tarih hatalı.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(AvailabilityText), nameof(IsUnavailable))] private bool? _isAvailable;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(AvailabilityText), nameof(IsUnavailable))] private string? _dateError;

    private DateTime Start => StartDate.Date + StartTime;
    private DateTime End => EndDate.Date + EndTime;
    public string VehicleName => Vehicle is null ? "" : $"{Vehicle.Brand} {Vehicle.Model}";
    public string VehicleNote => Vehicle is null ? "" : $"{Vehicle.FuelType.GetDisplayName()}, {Vehicle.Transmission.GetDisplayName().ToLower(App.Turkish)}";
    public bool IsUnavailable => DateError is not null || IsAvailable == false;
    public string AvailabilityText => DateError ?? IsAvailable switch { true => "Bu tarihlerde müsait", false => "Bu tarihlerde müsait değil", _ => "Müsaitlik kontrol ediliyor" };
    public string QuoteText => Quote is null ? "" : $"{Quote.Days} gün × {MoneyConverter.Format(Quote.DailyRate)}";
    public string PreviousText => Detail is null ? "" : $"Önceki tutar {MoneyConverter.Format(Detail.Summary.TotalAmount)}";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var d = await Api.GetRentalAsync(_id);
            Detail = d;
            Subtitle = $"{d.Summary.ContractNumber}, {d.Customer.FullName}";
            (StartDate, StartTime) = (d.Summary.StartDate.Date, d.Summary.StartDate.TimeOfDay);
            (EndDate, EndTime) = (d.Summary.EndDate.Date, d.Summary.EndDate.TimeOfDay);
            (PickupLocation, ReturnLocation) = (d.Summary.PickupLocation, d.Summary.ReturnLocation);
            (DailyRate, Discount, Deposit, Vehicle) = (d.DailyRate, d.Discount, d.Deposit, d.Vehicle);
            OnPropertyChanged(nameof(PreviousText));
            _loaded = true;
        });
        if (_loaded) await RefreshAsync();
    }

    partial void OnStartDateChanged(DateTime value) => OnChanged();
    partial void OnStartTimeChanged(TimeSpan value) => OnChanged();
    partial void OnEndDateChanged(DateTime value) => OnChanged();
    partial void OnEndTimeChanged(TimeSpan value) => OnChanged();

    private void OnChanged()
    {
        if (_loaded) _ = RefreshAsync();
    }

    /// <summary>Müsait araçları ve tutarı yeniler. Ücret alanından çıkınca da çağrılır.</summary>
    public async Task RefreshAsync()
    {
        if (!_loaded || Vehicle is null) return;
        var version = ++_version;
        IsAvailable = null;
        if (End <= Start)
        {
            DateError = "Dönüş, alıştan sonra olmalıdır.";
            Quote = null;
            return;
        }
        DateError = null;
        await RunAsync(async () =>
        {
            var vehicleId = Vehicle.Id;
            var available = await Api.GetAvailableVehiclesAsync(Start, End, _id);
            var quote = await Api.GetQuoteAsync(vehicleId, Start, End, DailyRate, Discount);
            if (version != _version) return; // Bu sırada alanlar yeniden değişti; son istek geçerli.
            _available = available;
            Quote = quote;
            IsAvailable = available.Any(v => v.Id == vehicleId);
        }, showBusy: false);
    }

    [RelayCommand]
    private async Task ChangeVehicleAsync()
    {
        var others = _available.Where(v => v.Id != Vehicle?.Id).ToList();
        if (others.Count == 0)
        {
            await Dialogs.AlertAsync("Araç değiştir", "Bu tarihlerde müsait başka araç yok.");
            return;
        }
        string Text(VehicleDto v) => $"{v.DisplayName}, {MoneyConverter.Format(v.DailyRate)}";
        var choice = await Dialogs.ActionSheetAsync("Müsait araçlar", others.Select(Text).ToArray());
        if (others.FirstOrDefault(v => Text(v) == choice) is not { } vehicle) return;
        Vehicle = vehicle;
        DailyRate = vehicle.DailyRate;
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (Vehicle is null || Detail is null) return;
        if (End <= Start)
        {
            await Dialogs.AlertAsync("Tarih", "Dönüş, alıştan sonra olmalıdır.");
            return;
        }
        var ok = await RunAsync(() => Api.UpdateRentalAsync(_id, new UpdateRentalRequest
        {
            VehicleId = Vehicle.Id, StartDate = Start, EndDate = End, PickupLocation = PickupLocation, ReturnLocation = ReturnLocation,
            DailyRate = DailyRate, Discount = Discount, Deposit = Deposit, Notes = Detail.Notes,
        }));
        if (!ok) return;
        WeakReferenceMessenger.Default.Send(new RentalChangedMessage(_id));
        await Shell.Current.GoToAsync("..");
    }
}
