using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Controls;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Yapılmamış KABİS bildirimleri.</summary>
public partial class KabisViewModel : BaseViewModel
{
    public KabisViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) { }

    public ObservableCollection<KabisItem> Items { get; } = new();
    [ObservableProperty] private string? _subtitle;

    [RelayCommand]
    public Task LoadAsync() => RunAsync(async () =>
    {
        var list = (await Api.GetDashboardAsync()).KabisReminders;
        Items.Clear();
        foreach (var k in list) Items.Add(new KabisItem(k));
        UpdateSubtitle();
    });

    private void UpdateSubtitle() => Subtitle = Items.Count == 0 ? "Bekleyen bildirim yok" : $"{Items.Count} bildirim bekliyor";

    [RelayCommand]
    private Task OpenAsync(KabisItem item) => GoToAsync("rental", new Dictionary<string, object> { ["id"] = item.Reminder.RentalId });

    [RelayCommand]
    private async Task MarkAsync(KabisItem item)
    {
        if (!await RunAsync(() => Api.MarkKabisAsync(item.Reminder.RentalId, item.Reminder.Stage))) return;
        Items.Remove(item);
        UpdateSubtitle();
        WeakReferenceMessenger.Default.Send(new RentalChangedMessage(item.Reminder.RentalId));
    }
}

public record KabisItem(KabisReminderDto Reminder)
{
    private bool IsPickup => Reminder.Stage == InspectionStage.Pickup;
    private bool IsLate => Reminder.EventDate.Date < DateTime.Today;

    public string EventText
    {
        get
        {
            var date = Reminder.EventDate;
            var day = date.Date == DateTime.Today ? "bugün" : date.Date == DateTime.Today.AddDays(-1) ? "dün" : date.ToString("d MMM", App.Turkish);
            return $"{Reminder.Stage.GetDisplayName()}, {day} {date:HH:mm}";
        }
    }

    public string BadgeText => IsLate ? "Gecikti" : Reminder.Stage.GetDisplayName();
    public Color BadgeColor => IsLate ? Palette.DangerBg : IsPickup ? Palette.Tint : Palette.WarningBg;
    public Color BadgeTextColor => IsLate ? Palette.DangerDark : IsPickup ? Palette.Deep : Palette.WarningText;
}
