using Renta360.Contracts;

namespace Renta360.Mobile.ViewModels;

/// <summary>Yeni müşteri kaydedildiğinde kiralama sihirbazının onu seçmesi için.</summary>
public record CustomerSavedMessage(CustomerDto Customer);

/// <summary>Kiralama değiştiğinde listelerin yenilenmesi için.</summary>
public record RentalChangedMessage(int RentalId);
