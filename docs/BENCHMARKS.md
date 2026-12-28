# Initial measurements — engineering preview

Measured 2026-12-28, Debian 13 x64 cloud environment, .NET 11.0.1 Release, SDK 11.0.101, tiered JIT compilation disabled (`DOTNET_TieredCompilation=0`), no UI/rendering included. The baseline is an independent exact sequential aggregation of the same ordered points to the same 1,200 columns, with no allocations. Both paths use the same 10 varying viewports; all column fields matched before timing. 50 warm-up queries, 11 alternating batches of 10 queries, median batch time/query. Snapshot construction is separately measured once following constructor warm-up. Managed allocation counters measure the calling thread.

| Source samples | Exact scan | AdaptiveSeries | Speed ratio (scan/adaptive) | Adaptive bytes/query | Snapshot build | Snapshot build bytes |
|---:|---:|---:|---:|---:|---:|---:|
| 10,000 | 0.0262 ms | 0.0359 ms | 0.73× | 0 | 0.123 ms | 170,328 |
| 100,000 | 0.2603 ms | 0.3354 ms | 0.78× | 0 | 1.038 ms | 1,682,008 |
| 1,000,000 | 2.4272 ms | 1.0590 ms | 2.29× | 0 | 13.920 ms | 16,655,448 |

The adaptive path is modestly slower than the handcrafted scan for the two smaller sets; the large data set benefits from its block-extrema index. The 1M snapshot allocates ~16.7 MB including its owned copy of the points and tree. This is **not** a benchmark of native rendering, GPU, phone frame rate or competing chart libraries. Re-run on the same target device and workloads before making broader performance claims. Do not treat the measured zero allocation as a claim for SVG/analysis or snapshot construction.

Both supported Release targets build cleanly (0 warnings/errors). Regression runner: 34/34 suites on .NET 10.0.16 and 34/34 on .NET 11.0.1, including 12,200 randomized independent range/viewport oracle scenarios per runtime and exact decimal overflow/missing/unit checks. Local unpublished package contains independent net10.0 and net11.0 libraries, ~38 KB each, and zero package dependency entries. Static SVG sample was opened and rasterized; no interactive/mobile rendering tested.

```sh
dotnet build NkkinSoft.Charts.slnx -c Release
DOTNET_TieredCompilation=0 dotnet run --project benchmarks/NkkinSoft.Charts.Benchmarks -c Release -f net11.0 --no-build
```
