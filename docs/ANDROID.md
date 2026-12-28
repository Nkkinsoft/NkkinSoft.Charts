# NkkinSoft.Charts.Android — preview 3

A programmatically constructed Android-only native `View` using Android Canvas, with no Skia or continuous animation dependency.

Install the exact prerelease in the corresponding Android project:

```sh
dotnet add package NkkinSoft.Charts.Android --version 0.1.0-preview.3
```

```csharp
var chart = new NkkinSoft.Charts.Android.NativeChartView(context);
chart.SetChart(new NkkinSoft.Charts.TrendChartModel("Receipts", "Synthetic", new NkkinSoft.Charts.AdaptiveSeries([
    new(0, 10), new(1, 80), new(2, double.NaN), new(3, 22)]), 0, 3));
chart.SelectionChanged += (_, e) => Console.WriteLine(e.Evidence);
```

Call all view APIs on Android's UI thread. Build immutable data models off the UI thread when appropriate, then set a model once. Size and model changes cache portable frame geometry and native paths; static draw has no timers or background animation. Touch selects original displayed source points, bars or slices; no interpolated values. `SelectNext()`/accessibility click traverses evidence and `ContentDescription` includes summary and current selection. Native virtual accessibility nodes, gesture zoom/pan and animation are deferred.

Line/area/sparkline, grouped/stacked vertical/horizontal bar, pie/donut, and scatter. Chart styles use core themes, optional palette, and explicit RTL category order. API 24+, net10.0-android36.0 and net11.0-android37.0. Display limits: bars 100 categories/12 series; pie 16 categories; scatter 50,000 source points maximum. No silent scatter downsampling. Small display labels may be truncated/skipped; source evidence remains available. Test rendered appearance, TalkBack and frame performance on actual devices before using in production.

Gallery 2 is synthetic and offline, distinct package `com.nkkinsoft.charts.gallery.preview3.gallery2`. It shows 11 independently instantiated chart cards; named buttons, previous/next and Chart list navigation reach all chart variants. Dark/RTL/palette toggles and source evidence are available per chart. Verify all 11 chart frames checks actual laid-out frame identity and geometry (not pixels). It does not modify Atlas Stock.
