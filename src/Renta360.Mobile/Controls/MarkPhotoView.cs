using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Graphics.Platform;

namespace Renta360.Mobile.Controls;

/// <summary>Fotoğrafı kırpmadan gösterir; dokunulan yeri 0–1 arası oran olarak <see cref="Mark"/>'a yazar.</summary>
public class MarkPhotoView : Grid
{
    private const double MaxHeight = 340, RingSize = 48;
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    public static readonly BindableProperty UrlProperty = BindableProperty.Create(
        nameof(Url), typeof(string), typeof(MarkPhotoView), null, propertyChanged: (b, _, n) => _ = ((MarkPhotoView)b).LoadAsync((string?)n));
    public static readonly BindableProperty MarkProperty = BindableProperty.Create(
        nameof(Mark), typeof(Point?), typeof(MarkPhotoView), null, BindingMode.TwoWay, propertyChanged: (b, _, _) => ((MarkPhotoView)b).Update());

    private readonly Image _image = new() { Aspect = Aspect.AspectFit };
    private readonly Grid _ring = new()
    {
        WidthRequest = RingSize, HeightRequest = RingSize, HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start,
        InputTransparent = true, IsVisible = false,
        Children =
        {
            new Ellipse { Stroke = Palette.Ink, StrokeThickness = 8 },
            new Ellipse { Stroke = Palette.Amber, StrokeThickness = 4, Margin = 2 },
        },
    };
    private Size _photo;

    public MarkPhotoView()
    {
        IsClippedToBounds = true;
        HeightRequest = 230;
        BackgroundColor = Color.FromArgb("#C4CDE4");
        this.Add(_image);
        this.Add(_ring);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, e) =>
        {
            var area = PhotoArea();
            if (area.IsEmpty || e.GetPosition(this) is not { } p || !area.Contains(p)) return;
            Mark = new Point((p.X - area.X) / area.Width, (p.Y - area.Y) / area.Height);
        };
        GestureRecognizers.Add(tap);
        SizeChanged += (_, _) => Update();
    }

    public string? Url { get => (string?)GetValue(UrlProperty); set => SetValue(UrlProperty, value); }
    public Point? Mark { get => (Point?)GetValue(MarkProperty); set => SetValue(MarkProperty, value); }

    // Dokunulan yerin fotoğraftaki karşılığı için gerçek boyut gerekir; Image bunu vermediği için dosya burada indirilir.
    private async Task LoadAsync(string? url)
    {
        _photo = Size.Zero;
        _image.Source = null;
        if (string.IsNullOrEmpty(url)) return;
        try
        {
            var bytes = await Http.GetByteArrayAsync(url);
            if (url != Url) return;
            using (var decoded = PlatformImage.FromStream(new MemoryStream(bytes)))
                _photo = new Size(decoded.Width, decoded.Height);
            _image.Source = ImageSource.FromStream(() => new MemoryStream(bytes));
            Update();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // Fotoğraf gelmezse hasar işaretsiz de kaydedilebilir.
        }
    }

    private Rect PhotoArea()
    {
        if (_photo.IsZero || Width <= 0 || Height <= 0) return Rect.Zero;
        var scale = Math.Min(Width / _photo.Width, Height / _photo.Height);
        var (w, h) = (_photo.Width * scale, _photo.Height * scale);
        return new Rect((Width - w) / 2, (Height - h) / 2, w, h);
    }

    private void Update()
    {
        if (!_photo.IsZero && Width > 0) HeightRequest = Math.Min(MaxHeight, Width * _photo.Height / _photo.Width);
        var area = PhotoArea();
        _ring.IsVisible = Mark is not null && !area.IsEmpty;
        if (Mark is not { } m || area.IsEmpty) return;
        _ring.TranslationX = area.X + m.X * area.Width - RingSize / 2;
        _ring.TranslationY = area.Y + m.Y * area.Height - RingSize / 2;
    }
}
