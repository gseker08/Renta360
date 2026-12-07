using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class CustomerDetailPage : ContentPage
{
    public CustomerDetailPage(CustomerDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
        if (!vm.CanEdit) ToolbarItems.Clear();
    }
}
