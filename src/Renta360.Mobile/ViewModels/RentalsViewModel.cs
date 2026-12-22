using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public partial class RentalsViewModel : BaseViewModel
{
    private readonly AuthService _auth;

    public RentalsViewModel(ApiClient api, IDialogService dialogs, AuthService auth) : base(api, dialogs) => _auth = auth;

    public IReadOnlyList<RentalTab> Tabs { get; } = new[]
    {
        new RentalTab("Rezervasyon", RentalStatus.Reserved, false),
        new RentalTab("Kirada", RentalStatus.Active, false),
        new RentalTab("Geciken", null, true),
        new RentalTab("Tamamlanan", RentalStatus.Completed, false),
        new RentalTab("Tümü", null, false),
    };

    [ObservableProperty] private RentalTab? _selectedTab;
    [ObservableProperty] private string? _search;
    [ObservableProperty] private bool _isRefreshing;

    public ObservableCollection<RentalSummaryDto> Items { get; } = new();
    public bool CanCreateRental => _auth.IsAdminOrOffice;

    partial void OnSelectedTabChanged(RentalTab? value) => _ = LoadAsync();

    [RelayCommand]
    public async Task LoadAsync()
    {
        OnPropertyChanged(nameof(CanCreateRental));
        SelectedTab ??= Tabs[1];
        await RunAsync(async () =>
        {
            var list = await Api.GetRentalsAsync(Search, SelectedTab.Status, SelectedTab.Overdue);
            Items.Clear();
            foreach (var r in list) Items.Add(r);
        }, showBusy: !IsRefreshing);
        IsRefreshing = false;
    }

    [RelayCommand]
    private void SelectTab(RentalTab tab) => SelectedTab = tab;

    [RelayCommand]
    private Task OpenAsync(RentalSummaryDto rental) =>
        GoToAsync("rental", new Dictionary<string, object> { ["id"] = rental.Id });

    [RelayCommand]
    private Task NewRentalAsync() => GoToAsync("newrental");
}

public record RentalTab(string Title, RentalStatus? Status, bool Overdue);
