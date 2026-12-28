# Preview 2 portable geometry measurements

Measured 2026-12-28, Debian 13 x64 cloud, .NET 11.0.1 Release, SDK 11.0.101, `DOTNET_TieredCompilation=0`. The benchmark performs 50 warmups then 11 batches × 10 calls; median per-query time. All outputs use caller-owned buffers, and bytes are managed allocations on the calling thread. Geometry snapshots are constructed before timing. No native UI/GPU/database work or competitor libraries are measured.

| Kernel | Input | Output | Median ms/query | B/query |
|---|---:|---:|---:|---:|
| Grouped bars | 40,000 cells | 40,000 rectangles | 0.2086 | 0 |
| Stacked bars | 40,000 cells | 40,000 rectangles | 0.1962 | 0 |
| Pie slice copy | 10,000 slices | 10,000 slices | 0.0110 | 0 |
| Scatter visibility | 1,000,000 observations | 990,654 points | 3.3144 | 0 |
| Adaptive path | 1,000,000 observations | 4,793 vertices | 0.4798 | 0 |

Before the immutable bar-projection cache, the same benchmark measured 4.2729 ms grouped and 4.3605 ms stacked. After caching normalized endpoints once: ~20.5× and ~22.2× faster repeated layout in these separate warm runs. Costs: extra 16 bytes per source cell (approximately 640 KB for 40,000 cells plus array overhead), and more constructor work. This does not claim a universal rendering speedup. Pie copy measures the precomputed geometry copy, not calculation/construction of 10,000 slices.

Retained exact adaptive envelope benchmark (both scan and adaptive use zero bytes/query):

| Source samples | Exact scan | AdaptiveSeries | Speed ratio (scan/adaptive) |
|---:|---:|---:|---:|
| 10,000 | 0.0278 ms | 0.0325 ms | 0.85× |
| 100,000 | 0.2723 ms | 0.3118 ms | 0.87× |
| 1,000,000 | 2.3989 ms | 0.8812 ms | 2.72× |

1M snapshot construction: 12.178 ms, 16,655,448 bytes including owned input copy. Smaller datasets remain slower versus direct scan. The data, finite/missing handling, exact column parity and benchmark methodology are reproduced by the project. Desktop results do not establish device frame rate, energy usage or competitor superiority.

**Verification**: Release solution builds both targets with 0 warnings/errors; 60/60 suites each .NET 10.0.16 and .NET 11.0.1. Includes all 34 previous suites plus 26 new, with 16,200 randomized independent oracle scenarios per runtime (grouped/stacked, pie, scatter and path). All sample SVGs generated and rasterized for visual review. Package built locally only, not published. No Android/MAUI UI, hardware, interactive accessibility or visual device tests performed.
