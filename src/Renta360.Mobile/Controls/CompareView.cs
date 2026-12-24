using Microsoft.Maui.Controls.Shapes;

namespace Renta360.Mobile.Controls;

/// <summary>Teslim ve iade fotoğrafını üst üste koyar; tutamaç kaydırıldıkça teslim fotoğrafı açılır. İki parmakla yakınlaşır.</summary>
public class CompareView : Grid
{
    public static readonly BindableProperty BeforeProperty = BindableProperty.Create(
        nameof(Before), typeof(string), typeof(CompareView), null, propertyChanged: (b, _, n) => ((CompareView)b)._before.Source = ToSource(n));
    public static readonly BindableProperty AfterProperty = BindableProperty.Create(
        nameof(After), typeof(string), typeof(CompareView), null, propertyChanged: (b, _, n) =>
        {
            var v = (CompareView)b;
            v._after.Source = ToSource(n);
            v.ResetZoom(); // Başka açıya geçildi.
            v.Update();
        });

    private readonly Image _before = new() { Aspect = Aspect.AspectFill, HorizontalOptions = LayoutOptions.Start };
    private readonly Image _after = new() { Aspect = Aspect.AspectFill };
    private readonly Grid _window = new() { IsClippedToBounds = true, HorizontalOptions = LayoutOptions.Start };
    private readonly Grid _handle;
    private const double MaxZoom = 5;
    private double _position = .5, _panStart, _zoom = 1, _zoomStart, _x, _y, _panX, _panY;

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
        SemanticProperties.SetDescription(this, "Teslim ve iade fotoğrafı karşılaştırması. Yatay kaydırın, iki parmakla yakınlaştırın.");

        // Yakınlaşınca fotoğraf kayar, çizgi yalnızca tutamaçla taşınır.
        var drag = new PanGestureRecognizer();
        drag.PanUpdated += (_, e) => MoveDivider(e);
        _handle.GestureRecognizers.Add(drag);
        var pinch = new PinchGestureRecognizer();
        pinch.PinchUpdated += (_, e) =>
        {
            if (e.Status == GestureStatus.Started) _zoomStart = _zoom;
            if (e.Status != GestureStatus.Running) return;
            _zoomStart += (e.Scale - 1) * _zoomStart;
            var zoom = Math.Clamp(_zoomStart, 1, MaxZoom);
            // Parmakların arasındaki nokta yerinde kalsın.
            var (cx, cy) = ((e.ScaleOrigin.X - .5) * Width, (e.ScaleOrigin.Y - .5) * Height);
            _x = cx - (cx - _x) * zoom / _zoom;
            _y = cy - (cy - _y) * zoom / _zoom;
            _zoom = zoom;
            ApplyZoom();
        };
        GestureRecognizers.Add(pinch);

        var pan = new PanGestureRecognizer();
        pan.PanUpdated += (_, e) =>
        {
            if (_zoom <= 1) { MoveDivider(e); return; }
            if (e.StatusType == GestureStatus.Started) (_panX, _panY) = (_x, _y);
            if (e.StatusType != GestureStatus.Running) return;
            (_x, _y) = (_panX + e.TotalX, _panY + e.TotalY);
            ApplyZoom();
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

    private void MoveDivider(PanUpdatedEventArgs e)
    {
        if (Width <= 0) return;
        if (e.StatusType == GestureStatus.Started) _panStart = _position;
        if (e.StatusType != GestureStatus.Running) return;
        _position = Math.Clamp(_panStart + e.TotalX / Width, .06, .94);
        Update();
    }

    private void ApplyZoom()
    {
        // Fotoğrafın kenarı çerçevenin içine girmesin.
        _x = Math.Clamp(_x, -Width * (_zoom - 1) / 2, Width * (_zoom - 1) / 2);
        _y = Math.Clamp(_y, -Height * (_zoom - 1) / 2, Height * (_zoom - 1) / 2);
        foreach (var image in new[] { _before, _after })
        {
            image.Scale = _zoom;
            image.TranslationX = _x;
            image.TranslationY = _y;
        }
    }

    private void ResetZoom()
    {
        (_zoom, _x, _y) = (1, 0, 0);
        ApplyZoom();
    }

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
