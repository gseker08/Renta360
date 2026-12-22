using System.ComponentModel;
using System.Windows.Input;
using Microsoft.Maui.Controls.Shapes;
using Renta360.Contracts;
using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Controls;

/// <summary>Teslim ekranında aracın çevresindeki tek bir çekim noktası.</summary>
public class PhotoSpot : Border
{
    public static readonly BindableProperty SlotProperty = BindableProperty.Create(
        nameof(Slot), typeof(PhotoSlot), typeof(PhotoSpot), null, propertyChanged: (b, o, n) => ((PhotoSpot)b).Attach((PhotoSlot?)o, (PhotoSlot?)n));
    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(PhotoSpot));

    private readonly Image _icon = new() { WidthRequest = 18, HeightRequest = 18, HorizontalOptions = LayoutOptions.Center };
    private readonly Label _name = new() { FontSize = 12, FontFamily = "ArchivoBold", LineBreakMode = LineBreakMode.NoWrap, HorizontalOptions = LayoutOptions.Center };

    public PhotoSpot()
    {
        WidthRequest = 94;
        HeightRequest = 54;
        Padding = 0;
        StrokeThickness = 3;
        Stroke = Colors.White;
        StrokeShape = new RoundRectangle { CornerRadius = 16 };
        VerticalOptions = LayoutOptions.Center;
        Content = new VerticalStackLayout { Spacing = 1, VerticalOptions = LayoutOptions.Center, Children = { _icon, _name } };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => { if (Slot is not null) Command?.Execute(Slot); };
        GestureRecognizers.Add(tap);
    }

    public PhotoSlot? Slot { get => (PhotoSlot?)GetValue(SlotProperty); set => SetValue(SlotProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    private void Attach(PhotoSlot? old, PhotoSlot? slot)
    {
        if (old is not null) old.PropertyChanged -= OnSlotChanged;
        if (slot is not null) slot.PropertyChanged += OnSlotChanged;
        Refresh();
    }

    private void OnSlotChanged(object? sender, PropertyChangedEventArgs e) => MainThread.BeginInvokeOnMainThread(Refresh);

    private void Refresh()
    {
        if (Slot is not { } s) return;
        _name.Text = s.IsUploading ? "Yükleniyor" : s.ShortName;
        _name.TextColor = s.IsDone ? Palette.SuccessDark : s.IsNext ? Palette.Ink : Palette.Deep;
        _icon.Source = s.IsDone ? "ic_check_green.png" : s.IsNext ? "ic_cam_ink.png" : "ic_cam_deep.png";
        BackgroundColor = s.IsDone ? Palette.SuccessBg : s.IsNext ? Palette.Amber : Palette.Tint;
        SemanticProperties.SetDescription(this, $"{s.Name}, {(s.IsDone ? "çekildi, yeniden çekmek için dokunun" : "çekilecek")}");
    }
}
