namespace Renta360.Mobile.Controls;

/// <summary>Giriş alanlarının Android'deki alt çizgisini kaldırır; alanın zeminini sayfadaki yuvarlak kutu çizer.</summary>
public static class NativeStyling
{
    public static void Apply()
    {
#if ANDROID
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoLine", (h, _) => Clear(h.PlatformView));
        Microsoft.Maui.Handlers.EditorHandler.Mapper.AppendToMapping("NoLine", (h, _) => Clear(h.PlatformView));
        Microsoft.Maui.Handlers.PickerHandler.Mapper.AppendToMapping("NoLine", (h, _) => Clear(h.PlatformView));
        Microsoft.Maui.Handlers.DatePickerHandler.Mapper.AppendToMapping("NoLine", (h, _) => Clear(h.PlatformView));
        Microsoft.Maui.Handlers.TimePickerHandler.Mapper.AppendToMapping("NoLine", (h, _) => Clear(h.PlatformView));
        Microsoft.Maui.Handlers.SearchBarHandler.Mapper.AppendToMapping("NoLine", (h, _) =>
        {
            foreach (var id in new[] { Resource.Id.search_plate, Resource.Id.submit_area })
                if (h.PlatformView.FindViewById(id) is { } plate) plate.SetBackgroundColor(Android.Graphics.Color.Transparent);
        });

        static void Clear(Android.Views.View view) =>
            view.BackgroundTintList = Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#endif
    }
}
