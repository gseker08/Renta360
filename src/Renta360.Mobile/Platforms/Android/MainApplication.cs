using Android.App;
using Android.Runtime;

namespace Renta360.Mobile;

// Yerel API'ye (emülatör veya aynı ağdaki bilgisayar) şifresiz HTTP yalnızca Debug derlemede açıktır.
#if DEBUG
[Application(UsesCleartextTraffic = true)]
#else
[Application(UsesCleartextTraffic = false)]
#endif
public class MainApplication : MauiApplication
{
    public MainApplication(IntPtr handle, JniHandleOwnership ownership) : base(handle, ownership) { }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
