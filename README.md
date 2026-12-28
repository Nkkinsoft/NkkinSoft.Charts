# NkkinSoft.Charts

**Evidence-first charting for .NET.** Native-friendly geometry, exact source evidence, and offline what-if analysis without runtime dependencies.

> **Early engineering preview, 0.1.0-preview.1.** This checkout contains the portable core and a static SVG line exporter, not a production-ready mobile UI toolkit. No published package or comparative performance claim. Android and MAUI adapters are planned. License terms and public distribution are not yet selected.

## Why?

A chart should answer not only “what happened?” but “which records contributed to it, and what changes under this explicit hypothetical?” Instead of adding a remote AI service, the library returns deterministic structured results that application code can render, localize, inspect and test.

| Component | Initial capabilities |
|---|---|
| AdaptiveSeries | Immutable finite, strictly sorted X and finite/NaN Y; exact per-pixel first/min/max/last source indices; explicit gaps and source ranges; reusable output spans; block-extrema index. |
| ChartIntelligence | Unit-checked exact decimal sums, disjoint half-open periods, explicit missing/unknown totals, ranked additive contributions, immutable original evidence, read-only scenario. |
| SVG exporter | Dependency-free static single-series SVG, configurable light/dark palettes, escaped accessible title/description, custom axis label formatters, conservative gap handling. |
| Samples | Synthetic Atlas Stock receiving-cost comparison, evidence and hypothetical reduction; one exported SVG. No real app/database changes. |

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
2. Native Android renderer (Canvas), touch hit-testing, line/bar/area/donut primitives, accessible descriptions and reduced-motion handling.
3. MAUI adapter with theme, RTL-aware presentation (data coordinates remain explicit), renderer-neutral scene, animation lifecycle and DotMotion optional bridge.
4. Time/categorical/stacked series, robust axis and label layout, typed unit conversion policy, incremental stream snapshots, downsampling and no-gap parity.
5. Atlas Stock Insights pilot using real exact units and explicit data completeness; visual QA and device frame-time/allocation gates.
6. Reproducible fair competitors lab, performance gates, package compatibility, docs and release only after green checks.

See [engineering notes](docs/ENGINEERING.md). No app is changed by this repository.
