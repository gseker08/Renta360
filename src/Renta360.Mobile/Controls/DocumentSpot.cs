using System.ComponentModel;
using System.Windows.Input;
using Microsoft.Maui.Controls.Shapes;
using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Controls;

/// <summary>Teslimin ilk adımında tek bir belge fotoğrafı kutusu.</summary>
public class DocumentSpot : VerticalStackLayout
{
    public static readonly BindableProperty SlotProperty = BindableProperty.Create(
        nameof(Slot), typeof(DocumentSlot), typeof(DocumentSpot), null, propertyChanged: (b, o, n) => ((DocumentSpot)b).Attach((DocumentSlot?)o, (DocumentSlot?)n));
    public static readonly BindableProperty CommandProperty = BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(DocumentSpot));

    private readonly Image _photo = new() { Aspect = Aspect.AspectFill };
    private readonly Image _icon = new() { Source = "ic_cam_deep.png", WidthRequest = 28, HeightRequest = 28, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center };
    private readonly Border _box;
    private readonly Label _name = new() { FontFamily = "ArchivoBold", FontSize = 13, LineBreakMode = LineBreakMode.TailTruncation };
    private readonly Label _status = new() { FontSize = 12, TextColor = Palette.Muted };

    public DocumentSpot()
    {
        Spacing = 4;
        _box = new Border
        {
            HeightRequest = 104, StrokeShape = new RoundRectangle { CornerRadius = 14 }, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 4, 3 },
            Content = new Grid { Children = { _icon, _photo } },
        };
        Children.Add(_box);
        Children.Add(_name);
        Children.Add(_status);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => { if (Slot is not null) Command?.Execute(Slot); };
        GestureRecognizers.Add(tap);
    }

    public DocumentSlot? Slot { get => (DocumentSlot?)GetValue(SlotProperty); set => SetValue(SlotProperty, value); }
    public ICommand? Command { get => (ICommand?)GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    private void Attach(DocumentSlot? old, DocumentSlot? slot)
    {
        if (old is not null) old.PropertyChanged -= OnSlotChanged;
        if (slot is not null) slot.PropertyChanged += OnSlotChanged;
        Refresh();
    }

    private void OnSlotChanged(object? sender, PropertyChangedEventArgs e) => MainThread.BeginInvokeOnMainThread(Refresh);

    private void Refresh()
    {
        if (Slot is not { } s) return;
        _name.Text = s.Name;
        _status.Text = s.StatusText;
        _photo.Source = s.ImageUrl is null ? null : ImageSource.FromUri(new Uri(s.ImageUrl));
        _box.BackgroundColor = s.IsDone ? Color.FromArgb("#D5DCEE") : Color.FromArgb("#EDF0F8");
        _box.Stroke = s.IsDone ? Colors.Transparent : Color.FromArgb("#6E7AA0");
        SemanticProperties.SetDescription(this, $"{s.Name}, {(s.IsDone ? "çekildi, yeniden çekmek için dokunun" : "çekilecek")}");
    }
}
