using CommunityToolkit.Mvvm.ComponentModel;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public abstract partial class BaseViewModel : ObservableObject
{
    protected readonly ApiClient Api;
    protected readonly IDialogService Dialogs;

    protected BaseViewModel(ApiClient api, IDialogService dialogs)
    {
        Api = api;
        Dialogs = dialogs;
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    private string? _title;

    public bool IsNotBusy => !IsBusy;

    /// <summary>İşlemi meşgul göstergesiyle çalıştırır; hataları kullanıcıya Türkçe gösterir.</summary>
    protected async Task<bool> RunAsync(Func<Task> action, bool showBusy = true)
    {
        if (showBusy && IsBusy) return false;
        try
        {
            if (showBusy) IsBusy = true;
            await action();
            return true;
        }
        catch (ApiException ex)
        {
            await Dialogs.AlertAsync("İşlem yapılamadı", ex.Message);
            return false;
        }
        catch (Exception ex)
        {
            await Dialogs.AlertAsync("Beklenmeyen hata", ex.Message);
            return false;
        }
        finally
        {
            if (showBusy) IsBusy = false;
        }
    }

    protected static Task GoToAsync(string route, IDictionary<string, object>? parameters = null) =>
        parameters is null ? Shell.Current.GoToAsync(route) : Shell.Current.GoToAsync(route, parameters);

    protected static int ReadId(IDictionary<string, object> query, string key = "id") =>
        query.TryGetValue(key, out var v) && int.TryParse(v?.ToString(), out var id) ? id : 0;
}
