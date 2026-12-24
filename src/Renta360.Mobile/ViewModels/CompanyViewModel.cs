using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Sözleşmede yazan işletme bilgileri ve şartlar (yalnızca yönetici).</summary>
public partial class CompanyViewModel : BaseViewModel
{
    public CompanyViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) { }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsLoaded), nameof(AlertText))] private CompanySettingsDto? _form;
    public bool IsLoaded => Form is not null;
    public ObservableCollection<TermItem> Terms { get; } = new();
    public string AlertText => $"{Form?.AlertDays ?? 30} gün önce";

    public async Task LoadAsync()
    {
        if (Form is not null) return;
        await RunAsync(async () =>
        {
            var settings = await Api.GetCompanySettingsAsync();
            SetTerms(settings.Terms);
            Form = settings;
        });
    }

    private void SetTerms(IEnumerable<string> terms)
    {
        var items = terms.Select((t, i) => new TermItem(i, t)).ToList();
        Terms.Clear();
        foreach (var t in items) Terms.Add(t);
    }

    private static Task<string?> AskTermAsync(string title, string? value = null) =>
        Shell.Current.CurrentPage.DisplayPromptAsync(title, "Sözleşmede yazacak metin", "Tamam", "Vazgeç", initialValue: value ?? "")!;

    [RelayCommand]
    private async Task AddTermAsync()
    {
        var text = await AskTermAsync("Yeni madde");
        if (!string.IsNullOrWhiteSpace(text)) SetTerms(Terms.Select(t => t.Text).Append(text.Trim()));
    }

    [RelayCommand]
    private async Task EditTermAsync(TermItem item)
    {
        var action = await Dialogs.ActionSheetAsync($"{item.Index + 1}. madde", "Düzenle", "Sil");
        var list = Terms.Select(t => t.Text).ToList();
        if (action == "Sil") list.RemoveAt(item.Index);
        else if (action == "Düzenle" && await AskTermAsync($"{item.Index + 1}. madde", item.Text) is { } text && !string.IsNullOrWhiteSpace(text)) list[item.Index] = text.Trim();
        else return;
        SetTerms(list);
    }

    [RelayCommand]
    private async Task ChangeAlertDaysAsync()
    {
        if (Form is null) return;
        var days = new[] { 7, 15, 30, 45, 60 };
        var choice = await Dialogs.ActionSheetAsync("Belge bitmeden kaç gün önce uyarılsın?", days.Select(d => $"{d} gün").ToArray());
        if (choice is null) return;
        Form.AlertDays = days.First(d => $"{d} gün" == choice);
        OnPropertyChanged(nameof(AlertText));
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (Form is null) return;
        Form.Terms = Terms.Select(t => t.Text).ToList();
        if (await RunAsync(() => Api.SaveCompanySettingsAsync(Form))) await Shell.Current.GoToAsync("..");
    }
}

public record TermItem(int Index, string Text)
{
    public string Display => $"{Index + 1}. {Text}";
}
