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

    [ObservableProperty, NotifyPropertyChangedFor(nameof(FleetLegend))] private DashboardDto? _dashboard;
    [ObservableProperty] private FlowTab? _selectedTab;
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
    public ObservableCollection<FlowTab> Tabs { get; } = new();

    /// <summary>Günün teslim ve iadeleri, saat sırasıyla.</summary>
    public ObservableCollection<FlowItem> Flow { get; } = new();
    public ObservableCollection<AlertItem> Alerts { get; } = new();

    public bool HasOverdue => Overdue.Count > 0;
    public bool HasAlerts => Alerts.Count > 0;
    /// <summary>Zil üzerindeki sayı; Bildirimler ekranındaki satır sayısıyla aynıdır.</summary>
    public string NotificationCount => Dashboard is null ? "" : NotificationItem.From(Dashboard).Count is var n and > 0 ? n > 99 ? "99+" : $"{n}" : "";
    public bool HasNotifications => NotificationCount.Length > 0;
    public string NotificationLabel => HasNotifications ? $"Bildirimler, {NotificationCount} bekleyen" : "Bildirimler";
    public bool HasKabis => Dashboard?.KabisReminders.Count > 0;
    public string KabisText => $"{Dashboard?.KabisReminders.Count ?? 0} KABİS bildirimi bekliyor";
    public string Initials => string.Concat((_auth.CurrentUser?.FullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => w[0]));

    public string FleetLegend
    {
        get
        {
            if (Dashboard is not { } d) return "";
            var parts = new List<string> { $"{d.RentedVehicles} kirada", $"{d.AvailableVehicles} müsait" };
            if (d.MaintenanceVehicles > 0) parts.Add($"{d.MaintenanceVehicles} bakımda");
            return string.Join(", ", parts);
        }
    }

    public bool CanCreateRental => _auth.IsAdminOrOffice;

    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            Dashboard = await Api.GetDashboardAsync();
            Fill(Overdue, Dashboard.OverdueRentals);
            Fill(Alerts, Dashboard.ExpiryAlerts.Select(a => new AlertItem(a)));
            BuildFlow(Dashboard);
            OnPropertyChanged(nameof(HasOverdue));
            OnPropertyChanged(nameof(HasAlerts));
            OnPropertyChanged(nameof(HasKabis));
            OnPropertyChanged(nameof(NotificationCount));
            OnPropertyChanged(nameof(HasNotifications));
            OnPropertyChanged(nameof(NotificationLabel));
            OnPropertyChanged(nameof(KabisText));
            OnPropertyChanged(nameof(CanCreateRental));
            OnPropertyChanged(nameof(Initials));
            OnPropertyChanged(nameof(TodayText));
            OnPropertyChanged(nameof(Greeting));
        }, showBusy: !IsRefreshing);
        IsRefreshing = false;
    }

    [RelayCommand]
    private Task OpenRentalAsync(RentalSummaryDto rental) =>
        GoToAsync("rental", new Dictionary<string, object> { ["id"] = rental.Id });

    private void BuildFlow(DashboardDto d)
    {
        int pickups = d.TodayPickups.Count, returns = d.TodayReturns.Count;
        var kind = SelectedTab?.IsPickup;
        Fill(Tabs, new[] { new FlowTab($"Tümü {pickups + returns}", null), new FlowTab($"Teslim {pickups}", true), new FlowTab($"İade {returns}", false) });
        SelectedTab = Tabs.First(t => t.IsPickup == kind);
        ApplyTab();
    }

    [RelayCommand]
    private void SelectTab(FlowTab tab)
    {
        SelectedTab = tab;
        ApplyTab();
    }

    private void ApplyTab()
    {
        if (Dashboard is null) return;
        var items = Dashboard.TodayPickups.Select(r => new FlowItem(r, true))
            .Concat(Dashboard.TodayReturns.Select(r => new FlowItem(r, false)))
            .Where(i => SelectedTab?.IsPickup is null || i.IsPickup == SelectedTab.IsPickup)
            .OrderBy(i => i.At);
        Fill(Flow, items);
    }

    [RelayCommand]
    private Task RunFlowAsync(FlowItem item) =>
        GoToAsync(item.IsPickup ? "delivery" : "return", new Dictionary<string, object> { ["id"] = item.Rental.Id });

    [RelayCommand]
    private Task OpenKabisAsync() => GoToAsync("kabis");

    [RelayCommand]
    private Task OpenNotificationsAsync() => GoToAsync("notifications");

    [RelayCommand]
    private Task OpenSettingsAsync() => GoToAsync("settings");

    [RelayCommand]
    private Task OpenVehicleAsync(AlertItem item) =>
        GoToAsync("vehicle", new Dictionary<string, object> { ["id"] = item.Alert.VehicleId });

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

/// <summary>Belge uyarısı satırı.</summary>
public record AlertItem(ExpiryAlertDto Alert)
{
    public int Days => Math.Abs(Alert.DaysLeft);
    public string Note => $"{(Alert.DaysLeft < 0 ? "gün geçti" : "gün kaldı")}, bitiş {Alert.Date.ToString("d MMMM", App.Turkish)}";
}

public record FlowTab(string Title, bool? IsPickup);

/// <summary>Günün akışında tek bir teslim veya iade.</summary>
public record FlowItem(RentalSummaryDto Rental, bool IsPickup)
{
    public DateTime At => IsPickup ? Rental.StartDate : Rental.EndDate;

    /// <summary>Önceki günlerden kalan teslimlerde saat yerine tarih gösterilir.</summary>
    public string TimeText => At.Date == DateTime.Today ? At.ToString("HH:mm") : At.ToString("d MMM", App.Turkish);
    public string ActionText => IsPickup ? "Teslim et" : "İade al";
    public Color DotColor => IsPickup ? Controls.Palette.Blue : Controls.Palette.Amber;

    public string Place
    {
        get
        {
            var place = IsPickup ? Rental.PickupLocation : Rental.ReturnLocation;
            return string.IsNullOrWhiteSpace(place) ? Rental.CustomerName : $"{Rental.CustomerName}, {place}";
        }
    }
}
