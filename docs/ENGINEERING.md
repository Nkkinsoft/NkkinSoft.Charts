# Engineering notes

## Design contracts

- Rendering uses immutable double coordinates. Financial/quantity intelligence is separately exact decimal. A caller should preserve exact evidence when projecting decimal to double for display.
- Sorted, finite X coordinates are validated once; duplicate X is deliberately rejected in this preview. Missing Y is IEEE NaN; infinity is invalid.
- The immutable index partitions samples into 64-point blocks, builds a compact power-of-two tree, and resolves ranges via two bounded edge scans and aggregate tree nodes. Memory O(n) for copied points plus O(n/64) summaries; each pixel performs binary search and a query. Views with at most 256 visible samples per output column use a single sequential scan instead. Both paths have identical source-index results; the density heuristic is provisional and benchmarked across regimes.
- The caller owns output buffers; concurrent reads with separate buffers are safe. No arrays or lists are allocated in a warmed FillEnvelope query. SVG construction and analysis intentionally allocate; never claim the entire library is allocation-free.
- Additive sums use arbitrary-size integer coefficients at decimal scale 28, converting to decimal only if exactly representable; unlike incremental decimal addition this avoids order-dependent rounding. Relative changes use standard decimal division and may round. Attributing delta requires identical units and known completeness. Observation IDs and timestamps remain inspectable. No inference of causation, forecasts, or mutation; scenario adjustments are explicitly user-supplied.
- Time windows are compared as DateTimeOffset instants, not local calendar labels. Applications establish local business-day boundaries before invoking the engine.
- SVG export uses escaped XML text and validated colors. Text geometry and one-series chart support are intentionally limited; not a replacement for native mobile accessibility and interactive chart controls. Mixed-gap buckets conservatively show points rather than bridging missing data; no offscreen-neighbor interpolation.
- Keep third-party dependencies out of the core. Future adapters may be independently packaged and versioned; do not bring MAUI/SkiaSharp into the core.

## Quality gates before any release

- Release build and regression console on supported SDKs.
- Exact oracle parity, edge cases, deterministic evidence, checked arithmetic, missing and incompatible unit handling.
- Benchmark actual query workload with both construction/steady state, allocation counts and operating conditions; no unverified competitor superiority.
- Native renderer additions require visual and accessibility testing, physical Android frame timing and render allocation gates.
- No secrets, publishing workflows, or irreversible release steps in this preview.
