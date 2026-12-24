using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Contracts;
using Renta360.Mobile.Controls;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>İlgilenilmesi gereken işler. Okundu bilgisi tutulmaz; iş bitince satır kendiliğinden kalkar.</summary>
public partial class NotificationsViewModel : BaseViewModel
{
    public NotificationsViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) { }

    public ObservableCollection<NotificationItem> Urgent { get; } = new();
    public ObservableCollection<NotificationItem> Upcoming { get; } = new();

    [ObservableProperty] private string? _subtitle;
    [ObservableProperty] private bool _isEmpty;
    public bool HasUrgent => Urgent.Count > 0;
    public bool HasUpcoming => Upcoming.Count > 0;

    [RelayCommand]
    public Task LoadAsync() => RunAsync(async () =>
    {
        var items = NotificationItem.From(await Api.GetDashboardAsync());
        Urgent.Clear();
        Upcoming.Clear();
        foreach (var i in items) (i.IsUrgent ? Urgent : Upcoming).Add(i);
        IsEmpty = items.Count == 0;
        Subtitle = IsEmpty ? "Bekleyen iş yok" : $"{items.Count} iş bekliyor";
        OnPropertyChanged(nameof(HasUrgent));
        OnPropertyChanged(nameof(HasUpcoming));
    });

    [RelayCommand]
    private Task OpenAsync(NotificationItem item) => item.Id is { } id
        ? GoToAsync(item.Route, new Dictionary<string, object> { ["id"] = id })
        : GoToAsync(item.Route);
}

/// <summary>Bildirim satırı ve dokununca açılacak ekran.</summary>
public record NotificationItem(string Title, string Note, string? Plate, string Icon, bool IsUrgent, string Route, int? Id)
{
    public Color TitleColor => IsUrgent ? Palette.DangerDark : Palette.Ink;
    public bool HasPlate => Plate is not null;

    public static IReadOnlyList<NotificationItem> From(DashboardDto d)
    {
        var now = DateTime.Now;
        var items = new List<NotificationItem>();
        items.AddRange(d.OverdueRentals.OrderBy(r => r.EndDate).Select(r =>
            new NotificationItem("İadesi gecikti", $"{r.CustomerName}, {When(r.EndDate)}", r.Plate, "ic_car_blue.png", true, "rental", r.Id)));
        items.AddRange(d.TodayPickups.Where(r => r.StartDate < now).OrderBy(r => r.StartDate).Select(r =>
            new NotificationItem("Teslim saati geçti", $"{r.CustomerName}, {When(r.StartDate)}", r.Plate, "ic_key_ink.png", true, "rental", r.Id)));
        if (d.KabisReminders.Count > 0)
            items.Add(new NotificationItem($"{d.KabisReminders.Count} KABİS bildirimi bekliyor", "Yapılanları işaretlemek için dokunun", null, "ic_link_deep.png",
                d.KabisReminders.Any(k => k.EventDate.Date < now.Date), "kabis", null));
        items.AddRange(d.ExpiryAlerts.OrderBy(a => a.Date).Select(a =>
            new NotificationItem(a.DaysLeft < 0 ? $"{a.Kind} süresi doldu" : a.DaysLeft == 0 ? $"{a.Kind} bugün bitiyor" : $"{a.Kind} bitişine {a.DaysLeft} gün",
                $"{a.VehicleName}, {a.Date.ToString("d MMMM yyyy", App.Turkish)}", a.Plate, "ic_doc_blue.png", a.DaysLeft <= 0, "vehicle", a.VehicleId)));
        return items;
    }

    private static string When(DateTime d) => d.Date == DateTime.Today ? $"bugün {d:HH:mm}" : d.ToString("d MMM HH:mm", App.Turkish);
}
