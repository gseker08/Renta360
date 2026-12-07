namespace Renta360.Mobile.Services;

public interface IDialogService
{
    Task AlertAsync(string title, string message);
    Task<bool> ConfirmAsync(string title, string message, string accept = "Evet", string cancel = "Vazgeç");
    Task<string?> ActionSheetAsync(string title, params string[] options);
}

public class DialogService : IDialogService
{
    private static Page? Current => Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;

    public Task AlertAsync(string title, string message) =>
        Current?.DisplayAlertAsync(title, message, "Tamam") ?? Task.CompletedTask;

    public Task<bool> ConfirmAsync(string title, string message, string accept = "Evet", string cancel = "Vazgeç") =>
        Current?.DisplayAlertAsync(title, message, accept, cancel) ?? Task.FromResult(false);

    public async Task<string?> ActionSheetAsync(string title, params string[] options)
    {
        if (Current is null) return null;
        var result = await Current.DisplayActionSheetAsync(title, "Vazgeç", null, options);
        return result == "Vazgeç" ? null : result;
    }
}
