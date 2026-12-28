# NkkinSoft.Charts

**See the trend. Know the evidence.**

A lightweight, dependency-free chart geometry and offline intelligence toolkit for **.NET 10 and .NET 11**. Build precise business dashboards and visualizations with original data-point references, deliberate missing-data behavior, reusable geometry buffers, and standalone SVG export.

[NuGet package](https://www.nuget.org/packages/NkkinSoft.Charts) · [Repository](https://github.com/Nkkinsoft/NkkinSoft.Charts)

> **0.1.0-preview.3** is an early engineering preview. The published package contains the managed geometry, analysis and SVG export APIs below. It is not a native chart control, MAUI view, full plotting platform, or stable API contract. The separate Preview 3 Android adapters are described below; physical-device performance validation remains upcoming work.

**License:** MIT. Use, modify and redistribute the library under the terms of the included license.

## Preview 3: native chart studio

**0.1.0-preview.3** adds portable chart models, projected chart frames and real source selection, with two separately packaged Android-only adapters:

| Package | Target | Role |
|---|---|---|
| `NkkinSoft.Charts` | .NET 10 / .NET 11 | Existing core + reusable immutable scene and hit testing |
| `NkkinSoft.Charts.Android` | net10.0-android36.0 / net11.0-android37.0, API 24+ | Native Android Canvas view |
| `NkkinSoft.Charts.Maui` | Same Android targets | MAUI handler over the same native view |

Native charts support line, area, grouped/diverging stacked bars or columns, pie, donut, scatter and sparkline, custom palettes, dark theme, RTL category order, and touch selection/accessible evidence traversal. No Skia, no runtime chart animation or background frame timers. Model and size changes rebuild cached paths; static draws reuse them. This is an Android-first preview, not an iOS/Windows MAUI control or completed device accessibility certification.

`samples/ChartGallery.Android` provides a synthetic on-device gallery and `samples/ChartGallery.Maui` exercises the actual MAUI handler. Gallery 2 exposes all 11 named chart variants as independent views, with direct named buttons, previous/next, and a check of actual chart frames. See `docs/ANDROID.md`, `docs/MAUI.md` and `docs/MOBILE-BUILD.md`. Atlas Stock is not changed by these samples. Local Preview 3 checks: 80/80 portable regression suites on each runtime (19,200 randomized oracle scenarios per runtime); both Android and MAUI adapter libraries build their API36 and API37 targets; both separate ARM64 gallery APKs compile, sign and embed the expected assemblies. The author confirmed that both Gallery 2 apps display all charts and pass the frame self-check on a physical phone. This is user-reported smoke testing, not frame-time benchmarking or TalkBack certification.

## Contents

- [Installation](#installation)
- [Chart types](#chart-types)
- [Quick start](#quick-start)
- [Grouped and stacked bars](#grouped-and-stacked-bars)
- [Pie and donut](#pie-and-donut)
- [Area, scatter and sparkline](#area-scatter-and-sparkline)
- [Chart Intelligence](#chart-intelligence)
- [Portable rendering geometry](#portable-rendering-geometry)
- [Customization and accessibility](#customization-and-accessibility)
- [Correctness and limits](#correctness-and-limits)
- [Measured performance](#measured-performance)
- [API guide](#api-guide)
- [Build and verify](#build-and-verify)
- [License](#license)
- [Roadmap](#roadmap)

## Installation

For the Preview 3 core, select **Include prerelease** in Visual Studio's package manager, or install the exact version:

```sh
dotnet add package NkkinSoft.Charts --version 0.1.0-preview.3
```

```xml
<PackageReference Include="NkkinSoft.Charts" Version="0.1.0-preview.3" />
```

The package provides distinct `net10.0` and `net11.0` assemblies with no external NuGet dependencies. The API namespace is `NkkinSoft.Charts`. Source builds use the checked-in solution; see [Build and verify](#build-and-verify).

For native Android projects, install the Android adapter; for Android-only MAUI projects, install the MAUI adapter (it brings the Android and core packages transitively):

```sh
dotnet add package NkkinSoft.Charts.Android --version 0.1.0-preview.3
# Or in an Android MAUI project:
dotnet add package NkkinSoft.Charts.Maui --version 0.1.0-preview.3
```

See [native Android integration](https://github.com/Nkkinsoft/NkkinSoft.Charts/blob/main/docs/ANDROID.md) and [MAUI integration](https://github.com/Nkkinsoft/NkkinSoft.Charts/blob/main/docs/MAUI.md) for examples. The release workflow verifies each package and builds the actual gallery apps using local package references rather than source references.

**Compatibility:** this preview is portable managed code. It has been built and tested on both desktop runtimes. The published core package does not ship an Android, iOS, Windows UI or MAUI control. Android-only adapters are separate Preview 3 packages; trimming, NativeAOT and hardware acceleration have not been verified. Render SVG or implement the native adapter appropriate to your application.

## Chart types

| Chart | Portable geometry | Standalone SVG | Data behavior |
|---|---|---|---|
| Line | `AdaptiveSeries`, `SeriesGeometry` | `SvgLineChart.Render` | Sorted numeric X; peak-preserving envelopes; missing gaps |
| Grouped column / vertical bar | `BarGeometry` | `SvgCharts.RenderBars` | Exact decimal values; separate positive and negative bars |
| Grouped horizontal bar | `BarGeometry` | `SvgCharts.RenderBars` | Horizontal numeric axis, category labels |
| Stacked column / horizontal bar | `BarGeometry` | `SvgCharts.RenderBars` | Diverging positive/negative stacks; incomplete category suppressed |
| Area | `SeriesGeometry` | `SvgCharts.RenderArea` | Single series, zero baseline, missing runs separated |
| Pie | `PieGeometry` | `SvgCharts.RenderPie`, inner radius 0 | One complete, nonnegative series |
| Donut | `PieGeometry` | `SvgCharts.RenderPie`, positive inner radius | Same exact part-to-whole values with center |
| Scatter | `ScatterSeries` | `SvgCharts.RenderScatter` | Unordered and repeated points; exact source indices |
| Sparkline | `SeriesGeometry` | `SvgCharts.RenderSparkline` | Compact line, no axes, retains original extrema |

Chart type selection should reflect the question the data answers. Use different charts for movement trends, inventory value by category, stock-health composition and quantity/value relationships. Do not treat recorded stock movements as sales or profit without the appropriate sales/accounting data.

Not implemented in this preview: stacked/multi-series area, candlesticks, heatmaps, treemaps, time-axis calendars, animation, and gesture zoom/pan. Native Android controls are available in the separate adapters.

## Quick start

Create a sorted series, preserve its original source points and render a self-contained SVG string. A missing observation is represented by `double.NaN`, not zero.

```csharp
using NkkinSoft.Charts;

var series = new AdaptiveSeries([
    new ChartPoint(0, 12),
    new ChartPoint(1, 83),
    new ChartPoint(2, double.NaN),
    new ChartPoint(3, 27),
    new ChartPoint(4, 45)
]);

string svg = SvgLineChart.Render(
    series, minX: 0, maxX: 4,
    title: "Stock activity",
    description: "Synthetic observations; day 2 is missing.",
    width: 720, height: 340,
    theme: ChartTheme.Light);

Console.WriteLine(svg.Length);
```

The SVG string can be saved with `File.WriteAllText` or displayed through an application-owned SVG viewer. It is static, has no external script or network dependency, and preserves gaps rather than implying a continuous measurement.

## Grouped and stacked bars

For categorical chart input, create one immutable matrix. Every series must have exactly one value (or null) per category and the same explicit, case-sensitive unit.

```csharp
using NkkinSoft.Charts;

var data = new CategoryData(
    ["Dairy", "Hardware", "Pantry"],
    [
        new CategorySeries("Received", "MAD", [540m, 260m, 420m]),
        new CategorySeries("Removed",  "MAD", [-240m, -100m, null])
    ],
    unit: "MAD");

var grouped = new BarGeometry(data, BarLayout.Grouped);
var stacked = new BarGeometry(data, BarLayout.Stacked);

string columns = SvgCharts.RenderBars(
    grouped, "Inventory movements", "Purchase-cost movement values in MAD.",
    orientation: BarOrientation.Vertical);

string bars = SvgCharts.RenderBars(
    stacked, "Movement composition", "Diverging signed movement values.",
    orientation: BarOrientation.Horizontal,
    theme: ChartTheme.Dark);

Console.WriteLine($"{columns.Length}, {bars.Length}");
Console.WriteLine(stacked.IsIncomplete(2)); // True
```

Grouped bars retain independently known observations. A missing cell remains unknown; the category is marked. Stacked bars have separate positive and negative running totals, never use absolute values to disguise direction, and suppress an entire category if it contains an unknown value. Stacked endpoints are exact decimals; nonrepresentable results throw instead of rounding silently.

### Configure RTL and a custom palette

```csharp
using NkkinSoft.Charts;

var data = new CategoryData(
    ["الألبان", "البقالة"],
    [
        new CategorySeries("الوارد", "درهم", [540m, 420m]),
        new CategorySeries("الصادر", "درهم", [-240m, -180m])
    ],
    unit: "درهم");

var theme = new ChartTheme(
    Background: "#10201F", Foreground: "#F0F8F3",
    Grid: "#36514E", Accent: "#78DEC4");

string svg = SvgCharts.RenderBars(
    new BarGeometry(data, BarLayout.Grouped),
    "حركة المخزون", "بيانات توضيحية",
    theme: theme, rightToLeft: true,
    palette: ["#78DEC4", "#FFC47D"],
    valueLabel: value => value.ToString("N2"),
    missingLabel: "بيانات ناقصة");

Console.WriteLine(svg.Length);
```

RTL reverses vertical category order and grouped-series positions, and sets text direction. Numeric axes keep their conventional orientation; horizontal categories remain top-to-bottom. Colors accept `#RRGGBB` values. The value-label delegate affects exact data labels; numeric tick layout remains a static reference implementation. Do not rely on color alone to communicate stock or risk status.

## Pie and donut

Use only values that genuinely form a whole. Negative values are rejected. A missing category suppresses the pie instead of presenting an incomplete total as complete.

```csharp
using NkkinSoft.Charts;

var health = new CategoryData(
    ["Healthy", "Low stock", "Out of stock"],
    [new CategorySeries("Products", "products", [149m, 23m, 8m])],
    unit: "products");

var geometry = new PieGeometry(health);

string pie = SvgCharts.RenderPie(
    geometry, "Stock health", "Synthetic product counts.", innerRadius: 0);

string donut = SvgCharts.RenderPie(
    geometry, "Stock health", "Synthetic product counts.",
    innerRadius: 0.60,
    palette: ["#087B68", "#AD6423", "#BD4358"]);

Console.WriteLine(geometry.Total); // 180
Console.WriteLine($"{pie.Length}, {donut.Length}");
```

`PieSlice.Value` is exact decimal evidence; angular coordinates use approximate floating-point fractions (turns). A tiny positive slice can be below visual precision even though its source value remains positive. A zero-total or empty complete series has no positive slices; incomplete data has null total. The static SVG exporter includes exact values and percentage labels in its legend.

## Area, scatter and sparkline

### Single-series area and compact sparkline

```csharp
using NkkinSoft.Charts;

var series = new AdaptiveSeries([
    new ChartPoint(0, 100), new ChartPoint(1, 240),
    new ChartPoint(2, double.NaN), new ChartPoint(3, 160),
    new ChartPoint(4, 320)
]);

string area = SvgCharts.RenderArea(
    series, 0, 4, "Receiving cost", "Synthetic daily MAD values.",
    xLabel: x => $"Day {x + 1:0.#}",
    yLabel: y => $"{y:N0} DH");

string sparkline = SvgCharts.RenderSparkline(
    series, 0, 4, "Receiving trend", "Synthetic daily costs.",
    width: 240, height: 72, theme: ChartTheme.Dark);

Console.WriteLine($"{area.Length}, {sparkline.Length}");
```

An area uses a zero baseline and separate paths for gaps; a sparkline omits axes, not evidence. Neither inserts synthetic interpolation across missing observations.

### Scatter

```csharp
using NkkinSoft.Charts;

var series = new ScatterSeries([
    new ChartPoint(22, 165), new ChartPoint(10, 95),
    new ChartPoint(48, 290), new ChartPoint(22, 165),
    new ChartPoint(30, double.NaN)
]);

var viewport = new ChartViewport(0, 60, 0, 400);
string svg = SvgCharts.RenderScatter(
    series, viewport, "Quantity vs purchase value",
    "Synthetic product records: X is pieces, Y is MAD.",
    xLabel: x => $"{x:N0} pcs",
    yLabel: y => $"{y:N0} DH");

Console.WriteLine(svg.Length);
```

Scatter accepts unordered coordinates and duplicates as distinct observations. Missing or out-of-viewport points are excluded. The application can map each plotted point to its exact original source index.

## Chart Intelligence

**A chart can explain an additive change without a remote AI model.** The application supplies records, a grouping key, unit and the completeness of its event history. The engine provides exact period totals, relative change where defined, ranked contributions, original evidence and a read-only hypothetical.

The following example compares purchase-cost receipts across two disjoint seven-day windows.

```csharp
using NkkinSoft.Charts;

DateTimeOffset day = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
Observation[] receipts = [
    new("receipt-001", "Dairy",     day,             "MAD", 320m),
    new("receipt-002", "Hardware",  day.AddDays(1),  "MAD", 180m),
    new("receipt-003", "Dairy",     day.AddDays(7),  "MAD", 540m),
    new("receipt-004", "Hardware",  day.AddDays(9),  "MAD", 260m),
    new("receipt-005", "Household", day.AddDays(10), "MAD", 150m)
];

InsightReport report = ChartIntelligence.Compare(
    receipts,
    new TimeWindow(day, day.AddDays(7)),
    new TimeWindow(day.AddDays(7), day.AddDays(14)),
    unit: "MAD",
    completeEventLog: true);

Console.WriteLine($"{report.Previous.Total} -> {report.Current.Total} MAD");
Console.WriteLine($"Change: {report.Delta} MAD");

foreach (Contribution group in report.Groups)
{
    Console.WriteLine($"{group.Group}: {group.Delta} MAD");
    foreach (Observation evidence in group.CurrentEvidence)
        Console.WriteLine($"  {evidence.Id}: {evidence.Value}");
}

ScenarioResult scenario = report.Simulate("Dairy", -40m, "MAD");
Console.WriteLine(scenario.ProjectedTotal); // 910
Console.WriteLine(report.Current.Total);  // 950, unchanged
```

The complete example returns a period change of **450 MAD**, made up of Dairy +220 MAD, Household +150 MAD and Hardware +80 MAD. Its hypothetical 40 MAD reduction in Dairy projects 910 MAD without updating observations or inventory.

### Rules that make the explanation trustworthy

- `TimeWindow` is half-open: start inclusive, end exclusive. Windows must be valid, ordered and non-overlapping. Time comparisons use instants; calculate local business-day boundaries before calling the library.
- Observation IDs are required and unique across the input. The source records returned in evidence remain immutable.
- Units are explicit and ordinal. Aggregating MAD with kilograms, litres, pieces, or another currency is rejected within the selected windows. Convert or analyze each unit separately.
- `completeEventLog` defaults to **false**; enable it only when the underlying event log fully covers both windows. Missing observations remain unknown, even for complete logs.
- `KnownSubtotal` can still be inspected when `Total`, `Delta` and projected totals are null. No observations means zero only in a complete log.
- Exact additive sums and deltas use scaled integer coefficients and fail explicitly if the result cannot be represented without rounding as a decimal. Relative change is only defined for a positive complete baseline; standard decimal division may round.
- Contribution ranking uses absolute known delta descending, then ordinal group key. Unknown contributions are kept separate, not ranked as zero.
- This is deterministic additive attribution, not causal proof, predictive modeling or an autonomous financial/inventory decision. The caller explicitly supplies hypothetical changes.

## Portable rendering geometry

The geometry layer is separate from SVG. A renderer can keep working buffers and draw through its own canvas. These methods do not create new chart UI objects per observation.

### Adaptive envelopes and path vertices

```csharp
using NkkinSoft.Charts;

var series = new AdaptiveSeries([
    new ChartPoint(0, 2), new ChartPoint(1, -20),
    new ChartPoint(2, 30), new ChartPoint(3, 4)
]);

var envelope = new EnvelopeColumn[320];
var vertices = new SeriesVertex[envelope.Length * 4];

// Reuse the arrays for every viewport query.
series.FillEnvelope(0, 3, envelope);
int count = SeriesGeometry.FillPath(series, 0, 3, envelope, vertices);

for (int i = 0; i < count; i++)
{
    SeriesVertex v = vertices[i];
    Console.WriteLine($"{v.SourceIndex}: {v.Point.Y}; join={v.ConnectFromPrevious}");
}
```

Each column represents an exact source-index range `[Start, EndExclusive)` and references its first, minimum, maximum and last finite observations. Earliest source index wins equal-extrema ties. The final viewport column includes the right endpoint. Empty columns do not imply missing data; a missing observation breaks line continuity. Never connect vertices if `ConnectFromPrevious` is false.

### Normalized bar rectangles

```csharp
using NkkinSoft.Charts;

var data = new CategoryData(["Dairy", "Hardware"],
    [new CategorySeries("Value", "MAD", [540m, 260m])], "MAD");
var geometry = new BarGeometry(data, BarLayout.Grouped);
var rectangles = new BarRectangle[geometry.Count];

geometry.FillRectangles(rectangles, BarOrientation.Vertical, rightToLeft: false);

for (int i = 0; i < geometry.Count; i++)
{
    BarRectangle rect = rectangles[i];
    if (!rect.IsDrawn) continue;
    BarSegment evidence = geometry[i];
    Console.WriteLine($"{data.Category(rect.Category)}: {evidence.Value} MAD");
    // Scale rect.X/Y/Width/Height by your renderer's plot dimensions.
}
```

A `BarRectangle` uses normalized top-left coordinates; exact source values and endpoints remain in the corresponding `BarSegment`. Reuse immutable geometry across viewport/layout redraws. Missing cells have `IsDrawn=false`.

### Scatter projection and reusable pie slices

```csharp
using NkkinSoft.Charts;

var series = new ScatterSeries([new ChartPoint(10, 95), new ChartPoint(22, 165)]);
var points = new PlotPoint[series.Count];
int count = series.FillVisible(new ChartViewport(0, 30, 0, 200), points);

for (int i = 0; i < count; i++)
    Console.WriteLine($"Source index: {points[i].SourceIndex}");

var pie = new PieGeometry(new CategoryData(["A", "B"],
    [new CategorySeries("Value", "MAD", [3m, 7m])], "MAD"));
var slices = new PieSlice[pie.Count];
pie.CopySlices(slices);

foreach (PieSlice slice in slices)
    Console.WriteLine($"{slice.Value}: {slice.StartTurn} + {slice.SweepTurn} turns");
```

Keep a scatter destination sized to all input samples. The method returns the count of visible observations, not the array's full length. Geometry projection is immutable and supports concurrent readers with independent destination buffers.

## Customization and accessibility

- `ChartTheme.Light` and `ChartTheme.Dark`, or custom background, foreground, grid and accent colors.
- Optional categorical `palette` in the SVG bar and pie exporters; 1–64 validated hexadecimal colors. Native adapters can choose their own palettes.
- Optional axis formatting functions for line, area and scatter; optional exact-value formatting for bars and pie.
- SVG uses a root image role, escaped title and description, plus source-value titles where supported. A standalone SVG is accessible to an extent, but the application's presentation must provide a semantic data table or textual summary, keyboard and touch interaction, and screen-reader testing.
- Arabic and other RTL languages have explicit categorical ordering and text-direction support in the newer SVG exporters. The reference renderer does not guarantee full script shaping or label layout for every font, length or screen size. Label truncation is grapheme-aware in the categorical exporters.
- SVGs are standalone documents. If a web host embeds several raw SVGs inline, namespace their title/description IDs so accessibility references do not collide.
- There is no native animation or motion by default. Future adapters must respect reduced-motion and application lifecycle; no timers or motion dependencies exist in this core.

## Correctness and limits

| Concern | Contract |
|---|---|
| Data types | Numeric geometry uses `double`; exact categorical/analysis evidence uses `decimal`. Preserve original decimal evidence when projecting to a visual coordinate. |
| Ordered trends | Finite, strictly ascending X. Duplicate X rejected; finite Y or NaN missing. Empty inputs supported. |
| Scatter | Finite X, finite or NaN Y; unordered and duplicate coordinates permitted. Destination must hold all source points. |
| Categories | Unique nonblank ordinal category and series names; rectangular data; same explicit unit per chart. |
| Missing | Unknown is never zero. Stacked categories with missing cells and incomplete pies are not drawn. Grouped data can retain individually known values. |
| Exact sums | Additive results that cannot fit in decimal without rounding throw. Signed stacks retain separate positive and negative endpoints. |
| Viewport | Finite positive X (and scatter Y) spans; final envelope includes the right edge. |
| Static limits | New normal SVG exporters: 300–8192 pixels wide, 180–8192 high (some chart layouts need more). Sparkline: 80–8192 wide, 36–8192 high. Line exporter: 220–8192 wide, 140–8192 high. |
| Chart output limits | SVG bars: up to 100 categories / 12 series; SVG pie: up to 16 categories; SVG scatter: at most 50,000 source observations. Portable geometry is not restricted to these SVG display limits. |
| Overflow | Invalid coordinate spans and incompatible or unrepresentable exact totals fail explicitly; use validation at application boundaries. |
| Concurrency | Immutable snapshots are safe for simultaneous reads when each query has its own scratch and output buffers. |

The library does not fetch external data, send telemetry, infer causality or modify a database. You remain responsible for choosing consistent units, truthful data completeness and appropriate charts.

## Measured performance

Controlled **desktop** measurements for Preview 2 were taken on Debian 13 x64, .NET 11.0.1 Release, tiered JIT disabled. The geometry kernels reuse caller-owned buffers; snapshots and SVG export are not included in the timings. Median of warmed batches; allocation counts refer to the calling thread.

| Geometry kernel | Input | Output | Median per query | Managed B/query |
|---|---:|---:|---:|---:|
| Cached grouped bars | 40,000 cells | 40,000 rectangles | 0.2086 ms | 0 |
| Cached stacked bars | 40,000 cells | 40,000 rectangles | 0.1962 ms | 0 |
| Pie slice copy | 10,000 prebuilt slices | 10,000 slices | 0.0110 ms | 0 |
| Scatter visibility | 1,000,000 samples | 990,654 points | 3.3144 ms | 0 |
| Adaptive path | 1,000,000 samples | 4,793 vertices | 0.4798 ms | 0 |

The exact adaptive envelope benchmark uses identical source data and result semantics versus an independent allocation-free linear scan:

| Source points | Linear scan | Adaptive engine | Scan/adaptive |
|---:|---:|---:|---:|
| 10,000 | 0.0278 ms | 0.0325 ms | 0.85× |
| 100,000 | 0.2723 ms | 0.3118 ms | 0.87× |
| 1,000,000 | 2.3989 ms | 0.8812 ms | 2.72× |

The adaptive index helps larger views; the direct scan remains faster for these smaller workloads. A one-million-point snapshot measured about 12.18 ms and 16.66 MB, including the owned copy. Caching normalized bar endpoints sped up repeated layout at the cost of 16 bytes per source cell and additional constructor work.

These are **not** GPU, native Android frame, energy, database or third-party library benchmarks. The entire library is not allocation-free: constructors, evidence analysis, and static SVG serialization allocate deliberately. Reproduce the controlled benchmark on your workload before comparing libraries.

## API guide

| Type | Main member(s) | Purpose |
|---|---|---|
| `ChartPoint` | `X`, `Y` | Original numeric observation |
| `AdaptiveSeries` | constructor, indexer, `FillEnvelope`, `Summarize` | Immutable sorted series / exact viewport envelope |
| `EnvelopeColumn` | `Start`, `EndExclusive`, `First`, `Minimum`, `Maximum`, `Last`, `Missing` | Source-index range and extrema |
| `SeriesGeometry` | `FillPath` | Chronological peak-preserving vertices with gap signals |
| `CategorySeries`, `CategoryData` | constructor, `Value`, `Category`, `SeriesName` | Unit-checked rectangular category data |
| `BarGeometry` | constructor, indexer, `FillRectangles`, `IsIncomplete`, `Minimum`, `Maximum` | Exact grouped/stacked values and normalized rectangles |
| `PieGeometry` | constructor, indexer, `Total`, `IsComplete`, `CopySlices` | Exact part-to-whole values and approximate angular geometry |
| `ScatterSeries` | constructor, indexer, `FillVisible` | Visible normalized points with original source identity |
| `ChartViewport` | `Validate` | Explicit finite scatter coordinate extents |
| `Observation`, `TimeWindow` | immutable record fields | Evidence and half-open period definitions |
| `ChartIntelligence` | `Compare` | Grouped deterministic evidence attribution |
| `InsightReport`, `Contribution`, `PeriodTotal` | totals, `Delta`, `Groups`, evidence, `Simulate` | Explain and inspect exact changes, non-mutating scenarios |
| `ChartTheme` | presets / custom constructor | Visual colors for reference SVG |
| `SvgLineChart`, `SvgCharts` | `Render`, `RenderBars`, `RenderPie`, `RenderArea`, `RenderScatter`, `RenderSparkline` | Standalone static vector chart strings |

## Build and verify

The repository is configured for builds of both target frameworks. The samples use synthetic records; no real inventory or database is modified.

```sh
dotnet build NkkinSoft.Charts.slnx -c Release
dotnet run --project tests/NkkinSoft.Charts.Tests -c Release -f net10.0 --no-build
dotnet run --project tests/NkkinSoft.Charts.Tests -c Release -f net11.0 --no-build
dotnet run --project samples/AtlasStock.Insights -c Release -f net11.0 --no-build
DOTNET_TieredCompilation=0 dotnet run --project benchmarks/NkkinSoft.Charts.Benchmarks -c Release -f net11.0 --no-build
dotnet pack src/NkkinSoft.Charts -c Release --no-build -o artifacts
python3 scripts/verify_package.py artifacts
python3 scripts/check_readme_examples.py artifacts
```

Preview 2 original geometry passed **60/60 regression suites on each runtime**, including 16,200 independent randomized range, viewport, bar, pie, scatter and path oracle scenarios per runtime. The packaging process also verifies the embedded icon, README, dependency groups and symbols, and restores and executes this README's code examples using the **actual locally built package**, not a project reference. The benchmark and engineering details live under `docs/` in the repository.

## License

NkkinSoft.Charts is licensed under the [MIT License](https://spdx.org/licenses/MIT.html), copyright © 2026 Nkkinsoft. The full license text is included in the repository and the NuGet package as `LICENSE`.

## Roadmap

1. Validate the candidate native Android Canvas renderer and evidence selection on physical devices; extend gesture zoom/pan, chart semantics and real frame/allocation benchmarking.
2. Expand and validate the candidate Android MAUI adapter with richer XAML/bindings, accessible native controls and lifecycle/device tests.
3. Extend time/categorical axes, multi-series trend composition, stacked area, additional chart types and streaming data.
4. Integrate the evidence-first engine into a real inventory Insights experience, separated from transaction mutations.
5. Build a reproducible benchmark suite against established chart libraries on matched workloads; strengthen compatibility, documentation and release gates.

**Preview status:** feedback is welcome; APIs may change before the stable release. Do not assume a release is available until the exact version is indexed on NuGet.org.
