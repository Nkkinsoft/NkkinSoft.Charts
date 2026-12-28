# Preview 3 candidate mobile build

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

Neither mobile candidate package is published or wired to the current core-only tag release workflow. Add dedicated release packaging gates and confirm exact dependency packages before future publication.
