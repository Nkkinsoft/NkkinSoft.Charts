using Android.App;
using Android.Content.PM;
using Microsoft.Maui;
namespace ChartGalleryMaui;
[Activity(MainLauncher=true,Exported=true,Label="Nkkin Charts MAUI Gallery 2",Theme="@style/Maui.MainTheme.NoActionBar",
    ConfigurationChanges=ConfigChanges.ScreenSize|ConfigChanges.Orientation|ConfigChanges.UiMode|ConfigChanges.ScreenLayout|ConfigChanges.SmallestScreenSize|ConfigChanges.Density)]
public sealed class MainActivity:MauiAppCompatActivity { }
