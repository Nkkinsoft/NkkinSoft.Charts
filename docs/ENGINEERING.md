# Engineering notes

## Design contracts

- Rendering uses immutable double coordinates. Financial/quantity intelligence is separately exact decimal. A caller should preserve exact evidence when projecting decimal to double for display.
- Sorted, finite X coordinates are validated once; duplicate X is deliberately rejected in this preview. Missing Y is IEEE NaN; infinity is invalid.
- The immutable index partitions samples into 64-point blocks, builds a compact power-of-two tree, and resolves ranges via two bounded edge scans and aggregate tree nodes. Memory O(n) for copied points plus O(n/64) summaries; each pixel performs binary search and a query. Views with at most 256 visible samples per output column use a single sequential scan instead. Both paths have identical source-index results; the density heuristic is provisional and benchmarked across regimes.
- The caller owns output buffers; concurrent reads with separate buffers are safe. No arrays or lists are allocated in a warmed FillEnvelope query. SVG construction and analysis intentionally allocate; never claim the entire library is allocation-free.
- Additive sums use arbitrary-size integer coefficients at decimal scale 28, converting to decimal only if exactly representable; unlike incremental decimal addition this avoids order-dependent rounding. Relative changes use standard decimal division and may round. Attributing delta requires identical units and known completeness. Observation IDs and timestamps remain inspectable. No inference of causation, forecasts, or mutation; scenario adjustments are explicitly user-supplied.
- Time windows are compared as DateTimeOffset instants, not local calendar labels. Applications establish local business-day boundaries before invoking the engine.
- SVG export uses escaped XML text and validated colors. Static geometry covers line, grouped and stacked bars/columns, area, pie, donut, scatter and sparklines. Text geometry is intentionally limited; not a replacement for native mobile accessibility and interactive chart controls. Mixed-gap buckets conservatively show points rather than bridging missing data; no offscreen-neighbor interpolation.
- Keep third-party dependencies out of the core. Future adapters may be independently packaged and versioned; do not bring MAUI/SkiaSharp into the core.

## Preview 2: portable shape contracts

- Category data is rectangular, immutable, and single-unit. Series/category keys are ordinal and unique. A nullable decimal cell is unknown, not zero. Diverging stacks keep positive/negative running totals and suppress any incomplete category; grouped values remain individually visible. Exact values remain in source records; display coordinates use floating-point projection.
- Pie/donut takes one complete nonnegative series; zero is not a part to draw and unknown prevents any implied total. Exact source decimal totals/deltas must be representable; tiny slices may be below display precision even when their stored fraction is positive. Static pie labels include exact values.
- Scatter accepts unordered and repeated points, explicitly excludes missing and out-of-viewport observations, and emits source indices; it does not silently bin points. SVG export limits source count to 50,000. The geometry layer has only array-capacity limits.
- Area is a single-series zero-baseline fill. Path extraction keeps chronological source-index extrema; mixed-gap buckets become disconnected dots, preventing gaps from being bridged. Stacked area and multi-series trend composition are future work.
- Bar layouts are computed exactly once, then normalized into caller-owned buffers. Scatter, path and pie copy also use caller buffers. Constructor snapshots, intelligence, stack construction and SVG export allocate. See benchmark results before making performance claims.
- RTL reverses categorical vertical positions and grouped series order, keeps numeric axes in their conventional orientation, and sets SVG text direction. Horizontal categories remain top-to-bottom. Labels are grapheme-truncated as needed; full native bidi layout, localization and accessibility require adapter and physical-device validation. Static chart labels/legends are bounded to keep output manageable. Exported SVGs are standalone documents; inline multi-chart SVG hosts should namespace title/description IDs.

## Quality gates before any release

- Release build and regression console on supported SDKs.
- Exact oracle parity, edge cases, deterministic evidence, checked arithmetic, missing and incompatible unit handling.
- Benchmark actual query workload with both construction/steady state, allocation counts and operating conditions; no unverified competitor superiority.
- Native renderer additions require visual and accessibility testing, physical Android frame timing and render allocation gates.
- No secrets, publishing workflows, or irreversible release steps in this preview.
