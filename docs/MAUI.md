# NkkinSoft.Charts.Maui — preview 3

Android-only MAUI wrapper over the native Android Canvas chart. The preview targets net10.0-android36.0 and net11.0-android37.0 only, not Apple or Windows.

Register the handler: `MauiApp.CreateBuilder().UseMauiApp<App>().UseNkkinSoftCharts()`.

Install the exact prerelease in the corresponding Android project:

```sh
dotnet add package NkkinSoft.Charts.Maui --version 0.1.0-preview.3
```

```csharp
var chart = new NkkinSoft.Charts.Maui.ChartView
{
    Model = new NkkinSoft.Charts.TrendChartModel("Receipts", "Synthetic",
        new NkkinSoft.Charts.AdaptiveSeries([new(0, 10), new(1, 80)]), 0, 1),
    HeightRequest = 320,
    ChartTheme = NkkinSoft.Charts.ChartTheme.Dark
};
chart.SelectionChanged += (_, e) => Console.WriteLine(e.Evidence);
```

Bindable properties: Model, ChartTheme, Palette, RightToLeft. Selection event, SelectNext and ClearSelection work through the native handler. Read-only ProjectedFrame exposes the actual native frame after layout for diagnostics; it is not the inherited MAUI layout Frame. Connect/disconnect subscribes/unsubscribes selection events and clears the model. No Skia dependency or MAUI per-frame callback. Native limits and current accessibility behavior are documented in ANDROID.md.

Gallery 2 (`com.nkkinsoft.charts.maui.preview3.gallery2`) exposes all 11 charts as separate native controls in a scrollable list, with explicit navigation and a frame self-check.
