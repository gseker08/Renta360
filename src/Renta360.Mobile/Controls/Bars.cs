using Microsoft.Maui.Graphics;
using Renta360.Contracts;

namespace Renta360.Mobile.Controls;

/// <summary>Tek bir IDrawable ile çizilen küçük göstergelerin ortak tabanı.</summary>
public abstract class DrawnView : GraphicsView, IDrawable
{
    protected DrawnView()
    {
        Drawable = this;
        BackgroundColor = Colors.Transparent;
        InputTransparent = true;
    }

    protected static BindableProperty Prop<TOwner, T>(string name, T value) where TOwner : DrawnView =>
        BindableProperty.Create(name, typeof(T), typeof(TOwner), value, propertyChanged: (b, _, _) => ((TOwner)b).Invalidate());

    public abstract void Draw(ICanvas canvas, RectF rect);
}

/// <summary>Kesikli yol şeridi.</summary>
public class LaneView : DrawnView
{
    public static readonly BindableProperty StripeColorProperty = Prop<LaneView, Color>(nameof(StripeColor), Color.FromArgb("#A6B4FF"));
    public static readonly BindableProperty IsVerticalProperty = Prop<LaneView, bool>(nameof(IsVertical), false);
    private float _offset;

    public Color StripeColor { get => (Color)GetValue(StripeColorProperty); set => SetValue(StripeColorProperty, value); }
    public bool IsVertical { get => (bool)GetValue(IsVerticalProperty); set => SetValue(IsVerticalProperty, value); }

    /// <summary>Şerit bir süre akar ve durur; araç girişine eşlik eder.</summary>
    public void Roll()
    {
        this.AbortAnimation("lane");
        if (!Motion.Enabled) return;
        this.Animate("lane", t => { _offset = (float)(480 * t); Invalidate(); }, rate: 16, length: 1200, easing: Easing.CubicOut);
    }

    public override void Draw(ICanvas canvas, RectF rect)
    {
        canvas.FillColor = StripeColor;
        float dash = IsVertical ? 12 : 26, step = IsVertical ? 20 : 48, length = IsVertical ? rect.Height : rect.Width;
        for (var p = -(_offset % step); p < length; p += step)
        {
            if (IsVertical) canvas.FillRectangle(0, p, rect.Width, dash);
            else canvas.FillRectangle(p, 0, dash, rect.Height);
        }
    }
}

/// <summary>Sihirbaz adımları: tamamlanan ve etkin adımlar amber.</summary>
public class StepBar : DrawnView
{
    public static readonly BindableProperty StepProperty = Prop<StepBar, int>(nameof(Step), 1);
    public static readonly BindableProperty TotalProperty = Prop<StepBar, int>(nameof(Total), 3);
    public int Step { get => (int)GetValue(StepProperty); set => SetValue(StepProperty, value); }
    public int Total { get => (int)GetValue(TotalProperty); set => SetValue(TotalProperty, value); }

    public StepBar() => HeightRequest = 5;

    public override void Draw(ICanvas canvas, RectF rect)
    {
        const float gap = 6;
        var w = (rect.Width - gap * (Total - 1)) / Total;
        for (var i = 0; i < Total; i++)
        {
            canvas.FillColor = i < Step ? Palette.Amber : Color.FromArgb("#4F69FF");
            canvas.FillRoundedRectangle(i * (w + gap), 0, w, rect.Height, rect.Height / 2);
        }
    }
}

/// <summary>Oran çubuğu. Segments 1'den büyükse parçalı çizilir (risk puanı).</summary>
public class MeterBar : DrawnView
{
    public static readonly BindableProperty ValueProperty = Prop<MeterBar, double>(nameof(Value), 0d);
    public static readonly BindableProperty BarColorProperty = Prop<MeterBar, Color>(nameof(BarColor), Palette.Success);
    public static readonly BindableProperty SegmentsProperty = Prop<MeterBar, int>(nameof(Segments), 1);
    public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public Color BarColor { get => (Color)GetValue(BarColorProperty); set => SetValue(BarColorProperty, value); }
    public int Segments { get => (int)GetValue(SegmentsProperty); set => SetValue(SegmentsProperty, value); }

    public override void Draw(ICanvas canvas, RectF rect)
    {
        var value = (float)Math.Clamp(Value, 0, 1);
        if (Segments > 1)
        {
            const float gap = 3;
            var w = (rect.Width - gap * (Segments - 1)) / Segments;
            var on = value <= 0 ? 0 : Math.Max(1, (int)Math.Round(value * Segments));
            for (var i = 0; i < Segments; i++)
            {
                canvas.FillColor = i < on ? BarColor : Palette.Line;
                canvas.FillRoundedRectangle(i * (w + gap), 0, w, rect.Height, 3);
            }
            return;
        }
        canvas.FillColor = Palette.Line;
        canvas.FillRoundedRectangle(rect, rect.Height / 2);
        if (value <= 0) return;
        canvas.FillColor = BarColor;
        canvas.FillRoundedRectangle(0, 0, Math.Max(rect.Height, rect.Width * value), rect.Height, rect.Height / 2);
    }
}

/// <summary>Filo özeti: 8 araca kadar her araç tek tek, daha büyük filoda oransal şerit.</summary>
public class FleetView : DrawnView
{
    public static readonly BindableProperty TotalProperty = Prop<FleetView, int>(nameof(Total), 0);
    public static readonly BindableProperty RentedProperty = Prop<FleetView, int>(nameof(Rented), 0);
    public int Total { get => (int)GetValue(TotalProperty); set => SetValue(TotalProperty, value); }
    public int Rented { get => (int)GetValue(RentedProperty); set => SetValue(RentedProperty, value); }

    private readonly CarDrawable _car = new() { Body = CarBody.Hatch };

    public override void Draw(ICanvas canvas, RectF rect)
    {
        if (Total <= 0) return;
        const float gap = 8, line = 4;
        if (Total > 8)
        {
            canvas.FillColor = Palette.OnBlueSoft;
            canvas.FillRoundedRectangle(0, rect.Height - 12, rect.Width, 12, 6);
            canvas.FillColor = Palette.Amber;
            if (Rented > 0) canvas.FillRoundedRectangle(0, rect.Height - 12, Math.Max(12, rect.Width * Rented / Total), 12, 6);
            return;
        }
        var slots = Math.Max(Total, 6);
        var w = (rect.Width - gap * (slots - 1)) / slots;
        for (var i = 0; i < Total; i++)
        {
            var on = i < Rented;
            var x = i * (w + gap);
            _car.Paint = on ? Colors.White : Color.FromArgb("#5F78FF");
            _car.Draw(canvas, new RectF(x, 0, w, rect.Height - line - 3));
            canvas.FillColor = on ? Palette.Amber : Palette.OnBlueSoft;
            canvas.FillRoundedRectangle(x, rect.Height - line, w, line, 2);
        }
    }
}

/// <summary>Kiralamanın dört durağı: rezervasyon, teslim, kirada, iade.</summary>
public class StationsView : DrawnView
{
    public static readonly BindableProperty StatusProperty = Prop<StationsView, RentalStatus>(nameof(Status), RentalStatus.Reserved);
    public RentalStatus Status { get => (RentalStatus)GetValue(StatusProperty); set => SetValue(StatusProperty, value); }

    public StationsView() => HeightRequest = 18;

    public override void Draw(ICanvas canvas, RectF rect)
    {
        // current: sıradaki durak; tamamlananda hepsi geçilmiş, iptalde yalnızca ilk durak geçilmiş.
        var current = Status switch { RentalStatus.Reserved => 1, RentalStatus.Active => 2, RentalStatus.Completed => 4, _ => 0 };
        if (Status == RentalStatus.Cancelled) current = -1;
        var cell = rect.Width / 4;
        var y = rect.Center.Y;
        canvas.FillColor = Color.FromArgb("#A6B4FF");
        for (var x = cell / 2; x < rect.Width - cell / 2; x += 40) canvas.FillRectangle(x, y - 2, Math.Min(22, rect.Width - cell / 2 - x), 4);
        for (var i = 0; i < 4; i++)
        {
            var cx = cell * i + cell / 2;
            var passed = i < current || (current == -1 && i == 0);
            canvas.FillColor = passed || i == current ? Colors.White : Palette.OnBlueSoft;
            canvas.FillCircle(cx, y, 8);
            if (passed) continue;
            canvas.FillColor = i == current ? Palette.Amber : Palette.Deep;
            canvas.FillCircle(cx, y, 5);
        }
    }
}
