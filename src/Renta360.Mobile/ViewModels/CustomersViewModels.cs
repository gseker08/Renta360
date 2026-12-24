using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public partial class CustomersViewModel : BaseViewModel
{
    private readonly AuthService _auth;

    public CustomersViewModel(ApiClient api, IDialogService dialogs, AuthService auth) : base(api, dialogs) => _auth = auth;

    [ObservableProperty] private string? _search;
    [ObservableProperty] private bool _isRefreshing;
    public ObservableCollection<CustomerDto> Items { get; } = new();
    public bool CanEdit => _auth.IsAdminOrOffice;

    [RelayCommand]
    public async Task LoadAsync()
    {
        OnPropertyChanged(nameof(CanEdit));
        await RunAsync(async () =>
        {
            var list = await Api.GetCustomersAsync(Search);
            Items.Clear();
            foreach (var c in list) Items.Add(c);
        }, showBusy: !IsRefreshing);
        IsRefreshing = false;
    }

    [RelayCommand]
    private Task OpenAsync(CustomerDto c) => GoToAsync("customer", new Dictionary<string, object> { ["id"] = c.Id });

    [RelayCommand]
    private Task AddAsync() => GoToAsync("customeredit");
}

public partial class CustomerDetailViewModel : BaseViewModel, IQueryAttributable
{
    private readonly AuthService _auth;
    private int _id;

    public CustomerDetailViewModel(ApiClient api, IDialogService dialogs, AuthService auth) : base(api, dialogs) => _auth = auth;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(RiskText), nameof(RiskProgress), nameof(Initials), nameof(MaskedId), nameof(CanRent),
        nameof(IdLabel), nameof(SubTitle), nameof(RiskNote), nameof(RiskColor), nameof(LicenseText))]
    private CustomerDetailDto? _detail;

    public bool CanEdit => _auth.IsAdminOrOffice;
    public bool CanRent => CanEdit && Detail is { Customer.IsBlacklisted: false };
    public double RiskProgress => (Detail?.Risk.Score ?? 0) / 100.0;

    public string RiskText => Detail is null ? "" : Detail.Risk.Level switch
    {
        RiskLevel.Low => "Düşük risk",
        RiskLevel.Medium => "Orta risk",
        _ => "Yüksek risk",
    };

    public Color RiskColor => Detail?.Risk.Level switch
    {
        RiskLevel.High => Controls.Palette.Danger,
        RiskLevel.Medium => Color.FromArgb("#8A4B00"),
        _ => Controls.Palette.Success,
    };

    /// <summary>Puanın nedeni tek cümlede: geç iade, hasar ve ödeme durumu.</summary>
    public string RiskNote
    {
        get
        {
            if (Detail?.Risk is not { } r) return "";
            var late = r.LateReturns == 0 ? "Geç iade yok" : $"{r.LateReturns} geç iade";
            var damage = r.Damages == 0 ? "hasar yok" : $"{r.Damages} hasar";
            var debt = r.OpenBalance > 0 ? "açık bakiyesi var" : "açık bakiye yok";
            return $"{late}, {damage}, {debt}.";
        }
    }

    public string SubTitle => Detail is null ? "" : $"{Detail.Customer.Type.GetDisplayName()}, {Detail.Customer.Phone}";
    public string IdLabel => Detail?.Customer.Type == CustomerType.Corporate ? "Vergi no" : "T.C. kimlik no";

    public string LicenseText
    {
        get
        {
            if (Detail?.Customer is not { } c || string.IsNullOrWhiteSpace(c.DriverLicenseNumber)) return "—";
            return c.DriverLicenseDate is { } d ? $"{c.DriverLicenseNumber}, {d.Year}" : c.DriverLicenseNumber;
        }
    }

    public string Initials => Detail is null ? "" :
        $"{Detail.Customer.FirstName.FirstOrDefault()}{Detail.Customer.LastName.FirstOrDefault()}".ToUpper(App.Turkish);

    /// <summary>KVKK: ekranda T.C. kimlik numarasının ortası maskelenir.</summary>
    public string MaskedId
    {
        get
        {
            var c = Detail?.Customer;
            if (c is null) return "";
            if (c.Type == CustomerType.Corporate) return c.TaxNumber ?? "—";
            var id = c.IdentityNumber ?? "";
            return id.Length == 11 ? $"{id[..3]}•••••{id[8..]}" : id.Length == 0 ? "—" : id;
        }
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        _ = LoadAsync();
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (_id == 0) return;
        await RunAsync(async () => Detail = await Api.GetCustomerAsync(_id));
    }

    [RelayCommand]
    private Task EditAsync() => GoToAsync("customeredit", new Dictionary<string, object> { ["id"] = _id });

    [RelayCommand]
    private Task RentAsync() => GoToAsync("newrental", new Dictionary<string, object> { ["customerId"] = _id });

    [RelayCommand]
    private Task OpenRentalAsync(RentalSummaryDto r) => GoToAsync("rental", new Dictionary<string, object> { ["id"] = r.Id });

    [RelayCommand]
    private void Call()
    {
        if (Detail is not null && PhoneDialer.Default.IsSupported) PhoneDialer.Default.Open(Detail.Customer.Phone);
    }

    [RelayCommand]
    private async Task WhatsAppAsync()
    {
        if (Detail is not null) await Launcher.Default.OpenAsync(PhoneFormat.WhatsAppUrl(Detail.Customer.Phone));
    }
}

public partial class CustomerEditViewModel : BaseViewModel, IQueryAttributable
{
    private int _id;

    public CustomerEditViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) => Title = "Yeni müşteri";

    public CustomerUpsertRequest Form { get; private set; } = new();
    public IReadOnlyList<CustomerType> Types { get; } = Enum.GetValues<CustomerType>();

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsCorporate), nameof(IsIndividual))]
    private CustomerType _type = CustomerType.Individual;

    public bool IsCorporate => Type == CustomerType.Corporate;
    public bool IsIndividual => !IsCorporate;

    partial void OnTypeChanged(CustomerType value) => Form.Type = value;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        if (_id == 0) return;
        Title = "Müşteriyi düzenle";
        _ = RunAsync(async () =>
        {
            var c = (await Api.GetCustomerAsync(_id)).Customer;
            Form = new CustomerUpsertRequest
            {
                Type = c.Type, FirstName = c.FirstName, LastName = c.LastName, CompanyName = c.CompanyName,
                IdentityNumber = c.IdentityNumber, TaxNumber = c.TaxNumber, TaxOffice = c.TaxOffice, Phone = c.Phone,
                Email = c.Email, Address = c.Address, BirthDate = c.BirthDate, DriverLicenseNumber = c.DriverLicenseNumber,
                DriverLicenseDate = c.DriverLicenseDate, IsBlacklisted = c.IsBlacklisted, Notes = c.Notes,
            };
            Type = c.Type;
            OnPropertyChanged(nameof(Form));
        });
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        CustomerDto? saved = null;
        var ok = await RunAsync(async () =>
        {
            saved = _id == 0 ? await Api.CreateCustomerAsync(Form) : await Api.UpdateCustomerAsync(_id, Form);
        });
        if (!ok || saved is null) return;
        if (_id == 0) WeakReferenceMessenger.Default.Send(new CustomerSavedMessage(saved));
        await Shell.Current.GoToAsync("..");
    }
}
