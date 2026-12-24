using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public partial class PaymentViewModel : BaseViewModel, IQueryAttributable
{
    private int _id;

    public PaymentViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) { }

    [ObservableProperty] private IReadOnlyList<PaymentType> _types = Enum.GetValues<PaymentType>();
    public IReadOnlyList<PaymentMethod> Methods { get; } = Enum.GetValues<PaymentMethod>().Where(m => m != PaymentMethod.DepositOffset).ToList();

    [ObservableProperty] private RentalDetailDto? _detail;
    [ObservableProperty] private decimal _amount;
    [ObservableProperty] private PaymentType _type = PaymentType.Rental;
    [ObservableProperty] private PaymentMethod _method = PaymentMethod.CreditCard;
    [ObservableProperty] private string? _description;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        _ = RunAsync(async () =>
        {
            Detail = await Api.GetRentalAsync(_id);
            if (Detail.Summary.Status == RentalStatus.Cancelled)
            {
                // İptalde yalnızca alınmış para geri verilir.
                Types = new[] { PaymentType.DepositRefund, PaymentType.RentalRefund };
                Type = Detail.DepositHeld > 0 ? PaymentType.DepositRefund : PaymentType.RentalRefund;
            }
            Amount = SuggestedAmount(Type);
        });
    }

    partial void OnTypeChanged(PaymentType value)
    {
        if (Detail is not null) Amount = SuggestedAmount(value);
    }

    private decimal SuggestedAmount(PaymentType type) => type switch
    {
        PaymentType.Deposit => Math.Max(0, Detail!.Deposit - Detail.DepositHeld),
        PaymentType.DepositRefund => Detail!.DepositHeld,
        // İptalde alınanın tamamı, erken iadede fazla ödenen kısım.
        PaymentType.RentalRefund => Detail!.Summary.Status == RentalStatus.Cancelled ? Detail.PaidAmount : Math.Max(0, -Detail.Summary.Balance),
        _ => Math.Max(0, Detail!.Summary.Balance),
    };

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (Amount <= 0)
        {
            await Dialogs.AlertAsync("Tahsilat", "Tutar sıfırdan büyük olmalıdır.");
            return;
        }
        var ok = await RunAsync(() => Api.AddPaymentAsync(_id, new AddPaymentRequest(Amount, Method, Type, Description)));
        if (!ok) return;
        WeakReferenceMessenger.Default.Send(new RentalChangedMessage(_id));
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private Task CloseAsync() => Shell.Current.GoToAsync("..");
}
