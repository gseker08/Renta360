using Microsoft.Maui.Graphics;
using Renta360.Contracts;

namespace Renta360.Mobile.Controls;

public enum CarBody { Hatch, Sedan, Suv, Van }

/// <summary>Araç sınıfına ve rengine göre çizilen yandan görünüş (320 × 114 birimlik alan).</summary>
public class CarView : GraphicsView
{
    public static readonly BindableProperty CategoryProperty = BindableProperty.Create(
        nameof(Category), typeof(VehicleCategory), typeof(CarView), VehicleCategory.Compact, propertyChanged: Changed);
    public static readonly BindableProperty ColorNameProperty = BindableProperty.Create(
        nameof(ColorName), typeof(string), typeof(CarView), null, propertyChanged: Changed);

    public static readonly BindableProperty OnWhiteProperty = BindableProperty.Create(
        nameof(OnWhite), typeof(bool), typeof(CarView), false, propertyChanged: Changed);

    private readonly CarDrawable _car = new();

    public CarView()
    {
        Drawable = _car;
        BackgroundColor = Colors.Transparent;
        InputTransparent = true;
    }

    public VehicleCategory Category { get => (VehicleCategory)GetValue(CategoryProperty); set => SetValue(CategoryProperty, value); }

    /// <summary>Araç kaydındaki serbest metin renk ("Siyah", "Metalik gri" gibi).</summary>
    public string? ColorName { get => (string?)GetValue(ColorNameProperty); set => SetValue(ColorNameProperty, value); }

    /// <summary>Beyaz kart üzerindeki çizimlerde beyaz araç kaybolmasın diye gövde hafif koyulaşır.</summary>
    public bool OnWhite { get => (bool)GetValue(OnWhiteProperty); set => SetValue(OnWhiteProperty, value); }

    /// <summary>Araç soldan girer, tekerlekleri dönerek durur.</summary>
    public void DriveIn()
    {
        this.AbortAnimation("drive");
        if (!Motion.Enabled) return;
        TranslationX = -380;
        this.Animate("drive", t =>
        {
            TranslationX = -380 * (1 - t);
            _car.WheelAngle = (float)(-1080 * (1 - t));
            Invalidate();
        }, rate: 16, length: 1000, easing: Easing.CubicOut, finished: (_, _) =>
        {
            TranslationX = 0;
            _car.WheelAngle = 0;
            Invalidate();
        });
    }

    private static void Changed(BindableObject b, object o, object n)
    {
        var v = (CarView)b;
        v._car.Body = BodyOf(v.Category);
        var paint = PaintOf(v.ColorName);
        v._car.Paint = v.OnWhite && paint.Equals(Colors.White) ? Color.FromArgb("#D3DBEE") : paint;
        v.Invalidate();
    }

    public static CarBody BodyOf(VehicleCategory c) => c switch
    {
        VehicleCategory.Economy => CarBody.Hatch,
        VehicleCategory.Suv => CarBody.Suv,
        VehicleCategory.Van => CarBody.Van,
        _ => CarBody.Sedan,
    };

    public static Color PaintOf(string? name)
    {
        var n = (name ?? "").ToLower(App.Turkish);
        (string Key, string Hex)[] map =
        {
            ("beyaz", "#FFFFFF"), ("siyah", "#2B3352"), ("füme", "#4A5371"), ("antrasit", "#4A5371"), ("gümüş", "#C9D1E6"),
            ("gri", "#9AA5C2"), ("lacivert", "#24357F"), ("mavi", "#7D93FF"), ("kırmızı", "#E0453B"), ("bordo", "#8E2230"),
            ("turuncu", "#F58A2C"), ("sarı", "#FFD25C"), ("yeşil", "#3E9C6C"), ("kahve", "#7A5A45"), ("bej", "#E3D8C3"),
        };
        foreach (var (key, hex) in map)
            if (n.Contains(key)) return Color.FromArgb(hex);
        return Color.FromArgb("#C9D1E6");
    }
}

public class CarDrawable : IDrawable
{
    private sealed record Shape(PathF Body, PathF RearGlass, PathF FrontGlass, PathF Lines, PathF Head, PathF Tail, float RearWheel, float FrontWheel);

    private static PathF P(string d) => new PathBuilder().BuildPath(d);

    private static readonly Dictionary<CarBody, Shape> Shapes = new()
    {
        [CarBody.Sedan] = new(
            P("M 12 71 C 11 58 15 49 27 45 L 64 40 C 86 23 108 15 144 14 C 180 13 202 23 226 41 L 268 47 C 292 51 305 58 307 71 L 307 81 C 307 87 303 89 298 89 L 22 89 C 15 89 12 84 12 77 Z"),
            P("M 80 41 C 97 28 116 22 140 21 L 140 41 Z"), P("M 148 21 C 174 21 192 28 210 41 L 148 41 Z"),
            P("M 144 21 L 144 84 M 212 44 C 214 60 210 74 206 84 M 80 44 C 78 54 84 66 98 72"),
            P("M 284 55 C 296 58 303 63 305 69 L 290 67 Z"), P("M 14 57 L 30 54 L 28 63 L 12 66 Z"), 75, 251),
        [CarBody.Hatch] = new(
            P("M 20 72 C 18 56 20 44 30 38 C 44 22 66 14 108 13 C 150 12 178 22 206 42 L 252 48 C 280 52 294 60 296 72 L 296 81 C 296 87 292 89 287 89 L 30 89 C 23 89 20 84 20 78 Z"),
            P("M 54 41 C 64 26 82 20 114 20 L 114 41 Z"), P("M 122 20 C 150 20 170 27 190 41 L 122 41 Z"),
            P("M 118 20 L 118 84 M 194 44 C 196 60 192 74 188 84 M 54 44 C 54 56 66 68 98 72"),
            P("M 272 55 C 284 58 292 63 294 70 L 278 67 Z"), P("M 22 50 L 34 47 L 32 62 L 20 64 Z"), 77, 243),
        [CarBody.Suv] = new(
            P("M 16 70 C 14 50 18 34 30 28 C 48 12 74 6 116 5 C 158 4 184 14 212 35 L 262 42 C 288 46 302 54 304 68 L 304 80 C 304 86 300 89 294 89 L 26 89 C 19 89 16 84 16 78 Z"),
            P("M 50 35 C 62 19 82 13 116 12 L 116 35 Z"), P("M 124 12 C 154 12 176 20 196 35 L 124 35 Z"),
            P("M 120 12 L 120 84 M 200 38 C 202 56 198 72 194 84 M 20 76 L 300 76"),
            P("M 280 50 C 292 53 300 58 302 65 L 286 63 Z"), P("M 18 42 L 30 39 L 28 57 L 16 59 Z"), 76, 247),
        [CarBody.Van] = new(
            P("M 14 74 L 16 18 C 16 9 21 5 30 5 L 196 5 C 216 5 226 12 240 28 L 256 46 L 286 54 C 300 58 307 66 307 76 L 307 82 C 307 87 303 89 298 89 L 22 89 C 16 89 14 85 14 80 Z"),
            P("M 110 16 L 168 16 L 168 42 L 110 42 Z"), P("M 176 16 L 194 16 C 208 16 216 22 226 34 L 232 42 L 176 42 Z"),
            P("M 104 10 L 104 84 M 172 10 L 172 84 M 106 50 L 170 50"),
            P("M 282 58 C 294 61 302 66 304 73 L 288 71 Z"), P("M 15.5 44 L 22 44 L 22 64 L 15 64 Z"), 73, 255),
    };

    public CarBody Body { get; set; } = CarBody.Sedan;
    public Color Paint { get; set; } = Color.FromArgb("#C9D1E6");
    public float WheelAngle { get; set; }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var s = Shapes[Body];
        var tyre = Color.FromArgb("#0A0F24");
        var k = Math.Min(rect.Width / 320f, rect.Height / 114f);
        canvas.SaveState();
        canvas.Antialias = true;
        canvas.Translate(rect.Center.X - 160 * k, rect.Bottom - 114 * k);
        canvas.Scale(k, k);

        canvas.FillColor = tyre.WithAlpha(.28f);
        canvas.FillEllipse(20, 102.5f, 280, 9);
        canvas.FillColor = Paint;
        canvas.FillPath(s.Body);
        canvas.FillColor = Palette.Ink;
        canvas.FillPath(s.RearGlass);
        canvas.FillPath(s.FrontGlass);
        canvas.StrokeColor = Palette.Ink.WithAlpha(.28f);
        canvas.StrokeSize = 1.6f;
        canvas.DrawPath(s.Lines);
        canvas.FillColor = Color.FromArgb("#FFE2A8");
        canvas.FillPath(s.Head);
        canvas.FillColor = Color.FromArgb("#F0483E");
        canvas.FillPath(s.Tail);

        foreach (var x in new[] { s.RearWheel, s.FrontWheel })
        {
            canvas.SaveState();
            canvas.ClipRectangle(x - 30, 0, 60, 90);
            canvas.FillColor = tyre;
            canvas.FillCircle(x, 89, 25);
            canvas.RestoreState();

            canvas.SaveState();
            canvas.Translate(x, 89);
            canvas.Rotate(WheelAngle);
            canvas.FillColor = tyre;
            canvas.FillCircle(0, 0, 20);
            canvas.FillColor = Color.FromArgb("#C9D1E6");
            canvas.FillCircle(0, 0, 12.5f);
            canvas.StrokeColor = tyre;
            canvas.StrokeSize = 2.2f;
            canvas.DrawLine(0, -12, 0, 12);
            canvas.DrawLine(-12, 0, 12, 0);
            canvas.DrawLine(-8.5f, -8.5f, 8.5f, 8.5f);
            canvas.DrawLine(-8.5f, 8.5f, 8.5f, -8.5f);
            canvas.FillColor = tyre;
            canvas.FillCircle(0, 0, 3.6f);
            canvas.RestoreState();
        }
        canvas.RestoreState();
    }
}

/// <summary>Teslim ekranındaki üstten görünüş (132 × 272 birimlik alan).</summary>
public class CarTopView : GraphicsView, IDrawable
{
    private static PathF P(string d) => new PathBuilder().BuildPath(d);
    private static readonly (PathF Path, string Color)[] Parts =
    {
        (P("M 14 62 C 14 26 30 8 66 8 C 102 8 118 26 118 62 L 120 210 C 120 246 104 264 66 264 C 28 264 12 246 12 210 Z"), "#2B3352"),
        (P("M 4 84 L 14 78 L 14 92 L 6 94 Z"), "#2B3352"), (P("M 128 84 L 118 78 L 118 92 L 126 94 Z"), "#2B3352"),
        (P("M 24 92 C 40 80 92 80 108 92 L 100 120 C 84 114 48 114 32 120 Z"), "#9FB0FF"),
        (P("M 30 216 C 48 224 84 224 102 216 L 98 196 C 82 201 50 201 34 196 Z"), "#9FB0FF"),
        (P("M 22 100 L 30 126 L 30 190 L 21 208 Z"), "#7389F2"), (P("M 110 100 L 102 126 L 102 190 L 111 208 Z"), "#7389F2"),
        (P("M 34 126 L 98 126 L 96 190 L 36 190 Z"), "#3A4468"),
        (P("M 26 30 C 32 18 42 14 50 13 L 46 24 C 38 26 32 30 28 38 Z"), "#FFE2A8"), (P("M 106 30 C 100 18 90 14 82 13 L 86 24 C 94 26 100 30 104 38 Z"), "#FFE2A8"),
        (P("M 22 248 L 42 258 L 40 250 L 22 238 Z"), "#F0483E"), (P("M 110 248 L 90 258 L 92 250 L 110 238 Z"), "#F0483E"),
    };

    public CarTopView()
    {
        Drawable = this;
        BackgroundColor = Colors.Transparent;
        InputTransparent = true;
    }

    public void Draw(ICanvas canvas, RectF rect)
    {
        var k = Math.Min(rect.Width / 132f, rect.Height / 272f);
        canvas.SaveState();
        canvas.Translate(rect.Center.X - 66 * k, rect.Center.Y - 136 * k);
        canvas.Scale(k, k);
        foreach (var (path, color) in Parts)
        {
            canvas.FillColor = Color.FromArgb(color);
            canvas.FillPath(path);
        }
        canvas.RestoreState();
    }
}
