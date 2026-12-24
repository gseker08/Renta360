using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class DeliveryPage : ContentPage
{
    private readonly DeliveryViewModel _vm;

    public DeliveryPage(DeliveryViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override bool OnBackButtonPressed()
    {
        _vm.BackCommand.Execute(null);
        return true;
    }

    private void OnClearSignature(object? sender, EventArgs e) => SignaturePad.Clear();

    private async void OnSaveSignature(object? sender, EventArgs e)
    {
        if (SignaturePad.Lines.Count == 0)
        {
            await DisplayAlertAsync("İmza", "Lütfen önce müşteriye imza attırın.", "Tamam");
            return;
        }
        await using var png = await SignaturePad.GetImageStream(600, 300);
        await _vm.SaveSignatureAsync(png);
    }
}
