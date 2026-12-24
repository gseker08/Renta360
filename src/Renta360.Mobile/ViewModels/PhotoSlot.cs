using CommunityToolkit.Mvvm.ComponentModel;
using Renta360.Contracts;

namespace Renta360.Mobile.ViewModels;

/// <summary>Teslim/iade sihirbazında bir fotoğraf açısı.</summary>
public partial class PhotoSlot : ObservableObject
{
    public PhotoSlot(PhotoAngle angle) => Angle = angle;

    public PhotoAngle Angle { get; }
    public string Name => Angle.GetDisplayName();

    /// <summary>Dar alanlar için kısa ad: "Sağ ön köşe" → "Sağ ön".</summary>
    public string ShortName => Angle == PhotoAngle.Dashboard ? "Km" : Name.Replace(" köşe", "");

    /// <summary>Teslimde çekilmiş fotoğraf (iade karşılaştırması için).</summary>
    [ObservableProperty] private string? _pickupUrl;

    /// <summary>Bu aşamada çekilen fotoğraf.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsDone), nameof(IsMissing), nameof(CheckIcon))]
    private string? _photoUrl;

    /// <summary>Teslim ve iade fotoğrafının çekildiği zaman; karşılaştırma etiketlerinde görünür.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(PickupLabel))] private DateTime? _pickupTakenAt;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ReturnLabel))] private DateTime? _takenAt;
    public string PickupLabel => Label("Teslimde", PickupTakenAt);
    public string ReturnLabel => Label("İadede", TakenAt);

    /// <summary>İadede bu açı için "Fark yok" kaydedildi.</summary>
    [ObservableProperty] private bool _isNoDifference;

    [ObservableProperty] private bool _isUploading;
    [ObservableProperty] private bool _isNext;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CheckIcon))] private bool _isSelected;
    [ObservableProperty] private string? _damageText;
    [ObservableProperty] private bool _hasNewDamage;

    public bool IsDone => PhotoUrl is not null;
    public string? CheckIcon => !IsDone ? null : IsSelected ? "ic_check_ink.png" : "ic_check_white.png";
    public bool IsMissing => PhotoUrl is null;

    internal static string Label(string stage, DateTime? at) => at is not { } d ? stage
        : d.Date == DateTime.Today ? $"{stage} bugün {d:HH:mm}"
        : $"{stage} {d.ToString("d MMM HH:mm", App.Turkish)}";
}
