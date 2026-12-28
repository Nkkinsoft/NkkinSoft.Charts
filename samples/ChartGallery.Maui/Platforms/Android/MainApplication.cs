using Android.App;
using Android.Runtime;
using Microsoft.Maui;
using Microsoft.Maui.Hosting;
namespace ChartGalleryMaui;
[Application]
public sealed class MainApplication(nint handle,JniHandleOwnership ownership):MauiApplication(handle,ownership)
{
    protected override MauiApp CreateMauiApp()=>MauiProgram.CreateMauiApp();
}
