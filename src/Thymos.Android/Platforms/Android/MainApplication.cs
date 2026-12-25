using Android.App;
using Android.Runtime;

namespace Thymos.Mobile;

[Application]
public class MainApplication(IntPtr handle, JniHandleOwnership ownership) : MauiApplication(handle, ownership)
{
    protected override MauiApp CreateMauiApp() => Demarrage.Creer();
}
