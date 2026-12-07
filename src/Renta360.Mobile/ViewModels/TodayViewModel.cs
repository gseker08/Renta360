using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public partial class TodayViewModel : BaseViewModel
{
    private readonly AuthService _auth;

    public TodayViewModel(ApiClient api, IDialogService dialogs, AuthService auth) : base(api, dialogs) => _auth = auth;

    [ObservableProperty] private DashboardDto? _dashboard;
    [ObservableProperty] private bool _isRefreshing;

    public string Greeting
    {
        get
        {
            var name = _auth.CurrentUser?.FullName.Split(' ')[0] ?? "";
            var h = DateTime.Now.Hour;
            var g = h < 12 ? "Günaydın" : h < 18 ? "İyi günler" : "İyi akşamlar";
            return $"{g}, {name}";
        }
    }

    public string TodayText => DateTime.Now.ToString("dddd, d MMMM", App.Turkish);

    public ObservableCollection<RentalSummaryDto> Overdue { get; } = new();
    public ObservableCollection<RentalSummaryDto> Pickups { get; } = new();
    public ObservableCollection<RentalSummaryDto> Returns { get; } = new();
    public ObservableCollection<ExpiryAlertDto> Alerts { get; } = new();

    public bool HasOverdue => Overdue.Count > 0;
    public bool CanCreateRental => _auth.IsAdminOrOffice;

    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            Dashboard = await Api.GetDashboardAsync();
            Fill(Overdue, Dashboard.OverdueRentals);
            Fill(Pickups, Dashboard.TodayPickups);
            Fill(Returns, Dashboard.TodayReturns);
            Fill(Alerts, Dashboard.ExpiryAlerts);
            OnPropertyChanged(nameof(HasOverdue));
            OnPropertyChanged(nameof(Greeting));
        }, showBusy: !IsRefreshing);
        IsRefreshing = false;
    }

    [RelayCommand]
    private Task OpenRentalAsync(RentalSummaryDto rental) =>
        GoToAsync("rental", new Dictionary<string, object> { ["id"] = rental.Id });

    [RelayCommand]
    private Task DeliverAsync(RentalSummaryDto rental) =>
        GoToAsync("delivery", new Dictionary<string, object> { ["id"] = rental.Id });

    [RelayCommand]
    private Task ReturnAsync(RentalSummaryDto rental) =>
        GoToAsync("return", new Dictionary<string, object> { ["id"] = rental.Id });

    [RelayCommand]
    private Task OpenVehicleAsync(ExpiryAlertDto alert) =>
        GoToAsync("vehicle", new Dictionary<string, object> { ["id"] = alert.VehicleId });

    [RelayCommand]
    private async Task CallAsync(RentalSummaryDto rental)
    {
        if (PhoneDialer.Default.IsSupported && !string.IsNullOrWhiteSpace(rental.CustomerPhone))
            PhoneDialer.Default.Open(rental.CustomerPhone);
        else
            await Dialogs.AlertAsync("Arama", rental.CustomerPhone);
    }

    [RelayCommand]
    private Task NewRentalAsync() => GoToAsync("newrental");

    private static void Fill<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var i in items) target.Add(i);
    }
}
