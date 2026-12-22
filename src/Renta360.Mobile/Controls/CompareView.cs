using Microsoft.Maui.Controls.Shapes;

namespace Renta360.Mobile.Controls;

/// <summary>Teslim ve iade fotoğrafını üst üste koyar; tutamaç kaydırıldıkça teslim fotoğrafı açılır.</summary>
public class CompareView : Grid
{
    public static readonly BindableProperty BeforeProperty = BindableProperty.Create(
        nameof(Before), typeof(string), typeof(CompareView), null, propertyChanged: (b, _, n) => ((CompareView)b)._before.Source = ToSource(n));
    public static readonly BindableProperty AfterProperty = BindableProperty.Create(
        nameof(After), typeof(string), typeof(CompareView), null, propertyChanged: (b, _, n) =>
        {
            var v = (CompareView)b;
            v._after.Source = ToSource(n);
            v.Update();
        });

    private readonly Image _before = new() { Aspect = Aspect.AspectFill, HorizontalOptions = LayoutOptions.Start };
    private readonly Image _after = new() { Aspect = Aspect.AspectFill };
    private readonly Grid _window = new() { IsClippedToBounds = true, HorizontalOptions = LayoutOptions.Start };
    private readonly Grid _handle;
    private double _position = .5, _panStart;

    public CompareView()
    {
        IsClippedToBounds = true;
        BackgroundColor = Color.FromArgb("#C4CDE4");
        _window.Add(_before);
        var knob = new Border
        {
            WidthRequest = 48, HeightRequest = 48, BackgroundColor = Colors.White, StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 24 }, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            Content = new Image { Source = "ic_swap_ink.png", WidthRequest = 24, HeightRequest = 24, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center },
        };
        _handle = new Grid
        {
            WidthRequest = 48, HorizontalOptions = LayoutOptions.Start,
            Children = { new BoxView { WidthRequest = 4, Color = Colors.White, HorizontalOptions = LayoutOptions.Center }, knob },
        };
        this.Add(_after);
        this.Add(_window);
        this.Add(_handle);
        SemanticProperties.SetDescription(this, "Teslim ve iade fotoğrafı karşılaştırması. Yatay kaydırın.");

        var pan = new PanGestureRecognizer();
        pan.PanUpdated += (_, e) =>
        {
            if (Width <= 0) return;
            if (e.StatusType == GestureStatus.Started) _panStart = _position;
            if (e.StatusType != GestureStatus.Running) return;
            _position = Math.Clamp(_panStart + e.TotalX / Width, .06, .94);
            Update();
        };
        GestureRecognizers.Add(pan);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, e) =>
        {
            if (e.GetPosition(this) is not { } p || Width <= 0) return;
            _position = Math.Clamp(p.X / Width, .06, .94);
            Update();
        };
        GestureRecognizers.Add(tap);
        SizeChanged += (_, _) => Update();
    }

    public string? Before { get => (string?)GetValue(BeforeProperty); set => SetValue(BeforeProperty, value); }
    public string? After { get => (string?)GetValue(AfterProperty); set => SetValue(AfterProperty, value); }

    private static ImageSource? ToSource(object? url) => url is string { Length: > 0 } s ? ImageSource.FromUri(new Uri(s)) : null;

    private void Update()
    {
        if (Width <= 0) return;
        var hasAfter = !string.IsNullOrEmpty(After);
        _handle.IsVisible = hasAfter;
        _before.WidthRequest = Width;
        _before.HeightRequest = Height;
        _window.WidthRequest = hasAfter ? Width * _position : Width; // İade fotoğrafı yoksa teslim fotoğrafının tamamı görünür.
        _handle.TranslationX = Width * _position - 24;
    }
}
