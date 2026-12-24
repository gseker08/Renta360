using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Converters;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Kiradaki aracın dönüş tarihini ileri alır.</summary>
public partial class ExtendViewModel : BaseViewModel, IQueryAttributable
{
    private int _id, _version;
    private bool _loaded, _applyingOption;

    public ExtendViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) { }

    [ObservableProperty] private RentalDetailDto? _detail;
    public IReadOnlyList<ExtendOption> Options { get; } = new[]
    {
        new ExtendOption("+1 gün", 1), new ExtendOption("+2 gün", 2), new ExtendOption("+3 gün", 3), new ExtendOption("+1 hafta", 7),
    };
    [ObservableProperty] private ExtendOption? _selectedOption;
    [ObservableProperty] private DateTime _newDate = DateTime.Today;
    [ObservableProperty] private TimeSpan _newTime;
    private DateTime NewEnd => NewDate.Date + NewTime;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAvailable), nameof(IsBlocked), nameof(AvailabilityNote), nameof(AddedTitle), nameof(AddedNote), nameof(DaysText), nameof(PrimaryText))]
    private ExtensionQuoteDto? _quote;

    public bool IsAvailable => Quote?.IsAvailable == true;
    public bool IsBlocked => Quote is { IsAvailable: false };
    public string AvailabilityNote => Quote switch
    {
        null => "",
        { IsAvailable: false } q => q.Error ?? "",
        { NextReservationStart: { } next } => $"Sonraki rezervasyonun başlangıcı: {next.ToString("d MMM HH:mm", App.Turkish)}",
        _ => "Bu araç için ileri tarihli rezervasyon yok.",
    };
    public string AddedTitle => Quote is { AddedDays: > 0 } q ? $"Eklenen {q.AddedDays} gün" : "Ek gün oluşmuyor";
    public string AddedNote => Quote is { AddedDays: > 0 } q && Detail is not null ? $"{q.AddedDays} × {MoneyConverter.Format(Detail.DailyRate)}" : "Aynı kira günü içinde";
    public string DaysText => Quote is null ? "" : $"{Quote.Days} gün";
    public string PrimaryText => Quote is { AddedDays: > 0 } q ? $"{q.AddedDays} gün uzat" : "Süreyi uzat";

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (!await RunAsync(async () => Detail = await Api.GetRentalAsync(_id)) || Detail is null) return;
        _loaded = true;
        SelectOption(Options[0]);
    }

    [RelayCommand]
    private void SelectOption(ExtendOption option)
    {
        if (Detail is null) return;
        var end = Detail.Summary.EndDate.AddDays(option.Days);
        _applyingOption = true;
        NewDate = end.Date;
        NewTime = end.TimeOfDay;
        _applyingOption = false;
        SelectedOption = option;
        _ = RefreshAsync();
    }

    partial void OnNewDateChanged(DateTime value) => OnEndChanged();
    partial void OnNewTimeChanged(TimeSpan value) => OnEndChanged();

    private void OnEndChanged()
    {
        if (!_loaded || _applyingOption) return;
        SelectedOption = Options.FirstOrDefault(o => Detail!.Summary.EndDate.AddDays(o.Days) == NewEnd);
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        var version = ++_version;
        Quote = null;
        await RunAsync(async () =>
        {
            var quote = await Api.GetExtensionQuoteAsync(_id, NewEnd);
            if (version == _version) Quote = quote; // Bu sırada tarih yeniden değiştiyse eski yanıtı yazma.
        }, showBusy: false);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!IsAvailable) return;
        if (!await RunAsync(() => Api.ExtendAsync(_id, NewEnd))) return;
        WeakReferenceMessenger.Default.Send(new RentalChangedMessage(_id));
        await Shell.Current.GoToAsync("..");
    }
}

public record ExtendOption(string Title, int Days);
