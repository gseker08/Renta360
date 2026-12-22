using Renta360.Mobile.Converters;

namespace Renta360.Mobile.Controls;

/// <summary>Ekran hareketleri. Cihazda "hareketi azalt" açıksa hepsi atlanır ve son görünüm doğrudan çizilir.</summary>
public static class Motion
{
    public static bool Enabled
    {
        get
        {
#if IOS
            return !UIKit.UIAccessibility.IsReduceMotionEnabled;
#elif ANDROID
            return Android.Provider.Settings.Global.GetFloat(Android.App.Application.Context.ContentResolver,
                Android.Provider.Settings.Global.AnimatorDurationScale, 1f) > 0f;
#else
            return true;
#endif
        }
    }

    // ---- Rise: öğe ilk göründüğünde aşağıdan yükselir. Değer, gecikme (ms). ----
    public static readonly BindableProperty RiseProperty = BindableProperty.CreateAttached(
        "Rise", typeof(int), typeof(Motion), -1, propertyChanged: (b, _, _) =>
        {
            if (b is not VisualElement v) return;
            v.Loaded -= OnRiseLoaded;
            v.Loaded += OnRiseLoaded;
        });

    public static int GetRise(BindableObject b) => (int)b.GetValue(RiseProperty);
    public static void SetRise(BindableObject b, int value) => b.SetValue(RiseProperty, value);

    private static async void OnRiseLoaded(object? sender, EventArgs e)
    {
        var v = (VisualElement)sender!;
        v.Loaded -= OnRiseLoaded; // Sekmeye her dönüşte tekrarlanmaz.
        if (!Enabled) return;
        v.Opacity = 0;
        v.TranslationY = 18;
        try
        {
            await Task.Delay(Math.Max(0, GetRise(v)));
            await Task.WhenAll(v.FadeToAsync(1, 320, Easing.CubicOut), v.TranslateToAsync(0, 0, 420, Easing.CubicOut));
        }
        finally
        {
            v.Opacity = 1;
            v.TranslationY = 0;
        }
    }

    // ---- Money: etiketteki tutar eski değerden yenisine sayarak geçer. ----
    public static readonly BindableProperty MoneyProperty = BindableProperty.CreateAttached(
        "Money", typeof(decimal), typeof(Motion), -1m, propertyChanged: OnMoneyChanged);

    public static decimal GetMoney(BindableObject b) => (decimal)b.GetValue(MoneyProperty);
    public static void SetMoney(BindableObject b, decimal value) => b.SetValue(MoneyProperty, value);

    private static void OnMoneyChanged(BindableObject b, object oldValue, object newValue)
    {
        if (b is not Label label) return;
        var from = Math.Max(0, (decimal)oldValue);
        var to = (decimal)newValue;
        label.AbortAnimation("money");
        SemanticProperties.SetDescription(label, MoneyConverter.Format(to));
        if (!Enabled || !label.IsLoaded || from == to)
        {
            label.Text = MoneyConverter.Format(to);
            return;
        }
        label.Animate("money", t => label.Text = MoneyConverter.Format(Math.Round(from + (to - from) * (decimal)t)),
            length: 450, easing: Easing.CubicOut, finished: (_, _) => label.Text = MoneyConverter.Format(GetMoney(label)));
    }
}
