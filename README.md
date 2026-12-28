# NkkinSoft.Charts

**Evidence-first charting for .NET.** Native-friendly geometry, exact source evidence, and offline what-if analysis without runtime dependencies.

> **Early engineering preview, 0.1.0-preview.2.** This checkout contains the portable core and static SVG chart exporters, not a production-ready mobile UI toolkit. No published package or comparative performance claim. Android and MAUI adapters are planned. License terms and public distribution are not yet selected.

## Why?

A chart should answer not only “what happened?” but “which records contributed to it, and what changes under this explicit hypothetical?” Instead of adding a remote AI service, the library returns deterministic structured results that application code can render, localize, inspect and test.

| Component | Initial capabilities |
|---|---|
| AdaptiveSeries | Immutable finite, strictly sorted X and finite/NaN Y; exact per-pixel first/min/max/last source indices; explicit gaps and source ranges; reusable output spans; block-extrema index. |
| ChartIntelligence | Unit-checked exact decimal sums, disjoint half-open periods, explicit missing/unknown totals, ranked additive contributions, immutable original evidence, read-only scenario. |
| CategoryData & BarGeometry | Exact decimal values and endpoints, ordinal unit validation, grouped and diverging stacked bars/columns, explicit incomplete categories, reusable normalized rectangles and RTL vertical order. |
| PieGeometry & ScatterSeries | Nonnegative complete part-to-whole slices with exact source values, unordered scatter observations with original source identity, reusable output spans. |
| SeriesGeometry | Chronological peak-preserving original vertices for line, area and sparklines; conservative gaps. |
| SVG exporters | Line, grouped and stacked columns/bars, area, pie, donut, scatter, sparkline; light/dark palettes, escaped accessible title/description, source-value titles, localized label hooks and RTL categorical layout. |
| Samples | Synthetic Atlas Stock receiving-cost comparison, evidence and hypothetical reduction; a chart gallery of synthetic SVGs. No real app/database changes. |

## Quick start

```csharp
using NkkinSoft.Charts;

// The constructor copies and validates the source once.
var series = new AdaptiveSeries([
    new(0, 10), new(1, 80), new(2, double.NaN), new(3, 12)
]);

// Reuse this array for successive viewport queries.
var pixels = new EnvelopeColumn[320];
series.FillEnvelope(0, 3, pixels);

string svg = SvgLineChart.Render(series, 0, 3,
    "Example trend", "Synthetic series with one missing value.");
```

Every envelope references exact original indices, so tooltips do not invent values. The last column includes the viewport's right boundary. Earliest index wins extrema ties. Empty pixels do not imply gaps; missing observations do. A renderer must avoid joining a column containing missing data to its neighbors. The reference SVG renderer conservatively draws selected points in mixed buckets without connecting them. A singleton is visible; data outside the viewport is not interpolated.

```csharp
DateTimeOffset day = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
Observation[] receipts = [
    new("r1", "Dairy", day, "MAD", 320m),
    new("r2", "Dairy", day.AddDays(7), "MAD", 540m)
];

var explanation = ChartIntelligence.Compare(
    receipts, new(day, day.AddDays(7)),
    new(day.AddDays(7), day.AddDays(14)),
    "MAD", completeEventLog: true);

var evidence = explanation.Groups[0].CurrentEvidence;
var hypothetical = explanation.Simulate("Dairy", -40m, "MAD");
```

Only mark an event log complete if all events are present in both windows. Otherwise known subtotals remain available, but complete totals, deltas and scenarios stay unknown. Missing values are never zero; absent events are zero **only** in a complete log. IDs must be unique across the supplied sequence. Exact ordinal units must match. Exact additive totals and deltas that cannot fit a decimal without rounding fail explicitly; unrepresentable relative change is null. Negative/zero baselines do not report relative change. This is additive attribution, not proof of causation or a forecast. Never mix kg, pieces, litres or currencies simply because they are numeric.

## Chart variety

```csharp
var data = new CategoryData(
    ["Dairy", "Hardware"],
    [new CategorySeries("Received", "MAD", [540m, 260m]),
     new CategorySeries("Removed", "MAD", [-240m, -100m])],
    "MAD");

var bars = new BarGeometry(data, BarLayout.Stacked);
// Reuse one rectangle buffer for repeated render layouts.
var rectangles = new BarRectangle[bars.Count];
bars.FillRectangles(rectangles, BarOrientation.Vertical, rightToLeft: true);

string chart = SvgCharts.RenderBars(bars, "Movement value",
    "Synthetic receiving and removal costs.", theme: ChartTheme.Dark);
```

Grouped bars show known observations and mark missing categories; diverging stacks keep positive and negative parts separate and suppress an entire incomplete category rather than imply a complete total. A pie/donut takes one complete, nonnegative series: missing, empty, zero and negative inputs are handled explicitly. Scatter preserves unordered and duplicate points and emits original indices. Area uses a zero baseline and splits missing runs; **stacked area is not implemented yet**. Sparklines omit axes but preserve the title and description for standalone accessibility.

Portable geometry separates exact numbers from normalized display coordinates. Native consumers can render geometry with their own canvas, apply interaction, labels, animation and accessible controls. SVG is deliberately a static export: no native touch or keyboard navigation, no guarantee of complete label layout at arbitrary sizes or fonts. All charts are offline.

## Build, run, test

Install .NET 10 and .NET 11 SDKs:

```sh
dotnet build NkkinSoft.Charts.slnx -c Release
dotnet run --project tests/NkkinSoft.Charts.Tests -c Release -f net10.0 --no-build
dotnet run --project tests/NkkinSoft.Charts.Tests -c Release -f net11.0 --no-build
dotnet run --project samples/AtlasStock.Insights -c Release -f net11.0 --no-build
dotnet run --project benchmarks/NkkinSoft.Charts.Benchmarks -c Release -f net11.0 --no-build
dotnet pack src/NkkinSoft.Charts -c Release --no-build -o artifacts
```

The lightweight console regression runner exits nonzero on failure, and compares exact extrema/index ranges against independent scalar oracles. The benchmark compares the exact adaptive query with an allocation-free linear scan baseline, after warm-up; timings include only viewport aggregation, not snapshot construction, UI drawing, database latency or competitor code. It prints construction cost separately. Both paths reuse caller-owned buffers. The core has no NuGet package references.

## Roadmap

1. **Core foundation:** correctness, bounded block index, deterministic evidence, reference SVG; API review before stable contracts.
2. Native Android renderer (Canvas), touch hit-testing, portable line/bar/area/donut geometry integration, accessible descriptions and reduced-motion handling.
3. MAUI adapter with theme, RTL-aware presentation (data coordinates remain explicit), renderer-neutral scene, animation lifecycle and DotMotion optional bridge.
4. Time axes, stacked area, robust axis and label layout, typed unit conversion policy, incremental stream snapshots, downsampling and no-gap parity.
5. Atlas Stock Insights pilot using real exact units and explicit data completeness; visual QA and device frame-time/allocation gates.
6. Reproducible fair competitors lab, performance gates, package compatibility, docs and release only after green checks.

See [engineering notes](docs/ENGINEERING.md) and [Preview 2 measured benchmarks](docs/BENCHMARKS-PREVIEW2.md). No app is changed by this repository.
