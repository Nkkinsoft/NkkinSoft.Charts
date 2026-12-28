# Preview 3 mobile build

The core solution remains workload-free. The separate `NkkinSoft.Charts.Mobile.slnx` contains Android and Android-only MAUI adapters plus two sample apps.

Tested SDK toolchain: .NET 11.0.101 SDK with maui-android workload (includes .NET 10 Android36 and .NET 11 Android37 packs), both .NET 10 and 11 runtimes, full JDK21, Google's Android API36 and 37.0 platform archives/build tools. `NuGet.Mobile.Config` permits NuGet.org for official MAUI dependencies; the portable core's normal configuration still has no package feeds. Android/MAUI adapter projects use source references by default; opt-in `UseChartPackageReferences=true` replaces them with exact candidate package dependencies for package consumer smoke builds.

```sh
dotnet workload install maui-android
dotnet build src/NkkinSoft.Charts.Android -c Release -p:RestoreConfigFile="$PWD/NuGet.Mobile.Config"
dotnet build src/NkkinSoft.Charts.Maui -c Release -p:RestoreConfigFile="$PWD/NuGet.Mobile.Config"
dotnet build samples/ChartGallery.Android -c Debug -f net11.0-android37.0 -p:RestoreConfigFile="$PWD/NuGet.Mobile.Config"
dotnet build samples/ChartGallery.Maui -c Debug -f net11.0-android37.0 -p:RestoreConfigFile="$PWD/NuGet.Mobile.Config"
```

Point `AndroidSdkDirectory` and `JavaSdkDirectory` at real SDK installations if autodetection cannot locate them. The Linux CI job can install the exact official Google archives using `scripts/install_android_sdk.py` into a new directory. Never substitute a fake Android platform or SDK reference.

The sample package identifiers are distinct from any production application and use debug signing. They are for visual/evidence/device checks, not distribution. Core tests compare deterministic chart geometry and hit-testing with independent host oracles. No desktop timing can establish Android frame rates, GPU work, battery consumption, real accessibility behavior or device compatibility. Device test requirements: install beside existing apps, choose all chart types, tap points/bars/slices, inspect exact evidence, use Next/Clear, switch dark/palette/RTL, rotate, background/return, enable system font scaling, and test TalkBack. Static drawing respects reduced motion by performing no animation/timer work.

## Verified local Preview 3 milestone

- Host Release solution: net10.0 and net11.0, 0 warnings/errors; 74/74 suites on each runtime, including 3,000 new independent nearest-point/rectangle hit oracle scenarios per runtime.
- Adapter Release library builds: native Android/API36 and API37, MAUI/API36 and API37, each clean.
- Native Gallery ARM64 Debug APK: 43,607,396 bytes; package `com.nkkinsoft.charts.gallery.preview3`.
- MAUI Gallery ARM64 Debug APK: 70,239,242 bytes; package `com.nkkinsoft.charts.maui.preview3`.
- Both test APKs debug-signed, min API24/target37, archive CRC verification, 16 KiB ZIP alignment and embedded assembly store checks passed. This does not establish complete ELF page-size compatibility or install/visual/device behavior. Device testing remains pending.
- Debug packaging automatically adds INTERNET; MAUI's transitive template also declares biometric/fingerprint permissions. The gallery uses none of these and contains synthetic data only. Do not treat either test manifest as a production app's permission policy.

- Candidate packages packed locally (never published): core ~99 KB, Android adapter ~39 KB, MAUI adapter ~21 KB. Adapter pack was actually compiled against the exact local core/Android candidate nupkg dependencies; Android nuspec pins `NkkinSoft.Charts [0.1.0-preview.3]`, MAUI nuspec pins `NkkinSoft.Charts.Android [0.1.0-preview.3]` plus tested MAUI Controls baselines. Each adapter contains its own two target DLLs only and no Skia dependency. Core package's 10 README snippets compile/run on both runtimes.

The explicit preview tag release now validates, packs and tests the three exact packages. It builds actual mobile gallery package consumers with isolated package cache and source mapping before publication; the tag must match both adapters and core.

## Gallery 2 device-feedback fix

The original Preview 3 samples deliberately instantiated one chart view with a line model and exposed the other types only through a Spinner/Picker change. Device feedback reported that only the line was visible. This does not establish whether the selector interaction or another device-specific behavior caused the report.

Gallery 2 removes that single-view dependency: 11 explicitly named cards are present in a vertically scrollable gallery, including both grouped and stacked orientations. Named buttons, Previous/Next and Chart list navigation reach the same per-card model objects. Each chart owns its own view, selection, dark/RTL/palette state. An on-device **Verify all 11 chart frames** button checks model reference, chart kind, nonempty shape geometry, source evidence, and required Arabic RTL on the actual laid-out native frames. It reports a frame check, not a visual/pixel screenshot or accessibility certification. If a phone reports a missing frame, scroll to that card and recheck.

The new debug test package IDs (`com.nkkinsoft.charts.gallery.preview3.gallery2`, `com.nkkinsoft.charts.maui.preview3.gallery2`) allow side-by-side installation and avoid requiring removal of the first debug previews. Version code 4, display version 0.1.0-preview.3-gallery2. No changes to production app identifiers, package release status or inventory data.

Gallery 2 validation: portable host Release solution clean, 80/80 regression suites on each .NET 10 and 11 runtime; six new suites exercise named selection, all 11 actual model variants, narrow projected phone bounds (220/280/320), wrong-line/same-kind fallback detection, missing frames/RTL and source evidence. Both native and MAUI adapters compiled Release for API36 and API37 with zero warnings/errors; both Gallery 2 ARM64 Debug APKs built cleanly and independently verified for package ID, v2/v3 debug signature, embedded assembly stores (including named controls and frame diagnostic strings), ZIP CRC and ZIP 16 KiB alignment. There is no emulator acceleration or user-device screenshot in this validation; the author subsequently reported that both Gallery 2 apps display all charts correctly and pass the frame diagnostic on a physical phone. Frame timing, TalkBack and broad device coverage remain unverified.
