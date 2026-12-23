using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public partial class VehiclesViewModel : BaseViewModel
{
    private readonly AuthService _auth;

    public VehiclesViewModel(ApiClient api, IDialogService dialogs, AuthService auth) : base(api, dialogs) => _auth = auth;

    public IReadOnlyList<VehicleFilter> Filters { get; } = new[]
    {
        new VehicleFilter("Tümü", null),
        new VehicleFilter("Müsait", VehicleStatus.Available),
        new VehicleFilter("Kirada", VehicleStatus.Rented),
        new VehicleFilter("Bakımda", VehicleStatus.Maintenance),
    };

    [ObservableProperty] private VehicleFilter? _selectedFilter;
    [ObservableProperty] private string? _search;
    [ObservableProperty] private bool _isRefreshing;
    public ObservableCollection<VehicleDto> Items { get; } = new();
    public bool CanEdit => _auth.IsAdminOrOffice;

    partial void OnSelectedFilterChanged(VehicleFilter? value) => _ = LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        OnPropertyChanged(nameof(CanEdit));
        SelectedFilter ??= Filters[0];
        await RunAsync(async () =>
        {
            var list = await Api.GetVehiclesAsync(Search, SelectedFilter.Status);
            Items.Clear();
            foreach (var v in list) Items.Add(v);
        }, showBusy: !IsRefreshing);
        IsRefreshing = false;
    }

    [RelayCommand] private void SelectFilter(VehicleFilter f) => SelectedFilter = f;

    [RelayCommand]
    private Task OpenAsync(VehicleDto v) => GoToAsync("vehicle", new Dictionary<string, object> { ["id"] = v.Id });

    [RelayCommand]
    private Task AddAsync() => GoToAsync("vehicleedit");
}

public partial class VehicleDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly AuthService _auth;
    private int _id;

    public VehicleDetailViewModel(ApiClient api, IDialogService dialogs, AuthService auth) : base(api, dialogs) => _auth = auth;

    [ObservableProperty] private VehicleDetailDto? _detail;
    public bool CanEdit => _auth.IsAdminOrOffice;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        _ = LoadAsync();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_id == 0) return;
        await RunAsync(async () =>
        {
            Detail = await Api.GetVehicleAsync(_id);
            Title = Detail.Vehicle.Plate;
        });
    }

    [RelayCommand]
    private Task EditAsync() => GoToAsync("vehicleedit", new Dictionary<string, object> { ["id"] = _id });

    [RelayCommand]
    private Task OpenDamagesAsync() => GoToAsync("vehicledamages", new Dictionary<string, object> { ["id"] = _id });

    [RelayCommand]
    private Task RentAsync() => GoToAsync("newrental", new Dictionary<string, object> { ["vehicleId"] = _id });

    [RelayCommand]
    private Task OpenRentalAsync(RentalSummaryDto r) => GoToAsync("rental", new Dictionary<string, object> { ["id"] = r.Id });

    [RelayCommand]
    private async Task AddMaintenanceAsync()
    {
        var page = Shell.Current.CurrentPage;
        var description = await page.DisplayPromptAsync("Bakım kaydı", "Yapılan işlem", "Devam", "Vazgeç");
        if (string.IsNullOrWhiteSpace(description)) return;
        var costText = await page.DisplayPromptAsync("Bakım kaydı", "Maliyet (TL)", "Kaydet", "Vazgeç", keyboard: Keyboard.Numeric);
        if (costText is null) return;
        decimal.TryParse(costText, System.Globalization.NumberStyles.Number, App.Turkish, out var cost);
        await RunAsync(async () =>
        {
            await Api.AddMaintenanceAsync(_id, new AddMaintenanceRequest(DateTime.Today, description, Detail?.Vehicle.Mileage, cost));
            Detail = await Api.GetVehicleAsync(_id);
        });
    }
}

public partial class VehicleEditViewModel : BaseViewModel, IQueryAttributable
{
    private int _id;

    public VehicleEditViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) => Title = "Yeni araç";

    public VehicleUpsertRequest Form { get; private set; } = new();
    public IReadOnlyList<VehicleCategory> Categories { get; } = Enum.GetValues<VehicleCategory>();
    public IReadOnlyList<FuelType> FuelTypes { get; } = Enum.GetValues<FuelType>();
    public IReadOnlyList<TransmissionType> Transmissions { get; } = Enum.GetValues<TransmissionType>();
    public IReadOnlyList<VehicleStatus> Statuses { get; } = Enum.GetValues<VehicleStatus>();

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        if (_id == 0) return;
        Title = "Aracı düzenle";
        _ = RunAsync(async () =>
        {
            var v = (await Api.GetVehicleAsync(_id)).Vehicle;
            Form = new VehicleUpsertRequest
            {
                Plate = v.Plate, Brand = v.Brand, Model = v.Model, Year = v.Year, Color = v.Color, Category = v.Category,
                FuelType = v.FuelType, Transmission = v.Transmission, Mileage = v.Mileage, DailyRate = v.DailyRate, Status = v.Status,
                ChassisNumber = v.ChassisNumber, InsuranceExpiry = v.InsuranceExpiry, CascoExpiry = v.CascoExpiry,
                InspectionExpiry = v.InspectionExpiry, Notes = v.Notes,
            };
            OnPropertyChanged(nameof(Form));
        });
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        var ok = await RunAsync(async () =>
        {
            if (_id == 0) await Api.CreateVehicleAsync(Form);
            else await Api.UpdateVehicleAsync(_id, Form);
        });
        if (ok) await Shell.Current.GoToAsync("..");
    }
}

public record VehicleFilter(string Title, VehicleStatus? Status);
