# Priconne JP on DMM — IL2CPP loader history and translation compatibility

**Research snapshot · 28 December 2026 · Windows x64 · 13 community distributions**

The PriconneRe-TL maintainer wants to keep English translations working after game updates without waiting for a Discord maintainer to publish a replacement package. The strongest recurring dependency in this sample is **versioned BepInEx interop**. In nine of twelve comparisons, every changed path was under `BepInEx/interop/`. None of the thirteen ZIPs contains the XUnity AutoTranslator plugin in a plugins directory. Replacing the package can restore translation even when the translator itself stays installed.

**What remains unknown:** who produces the assemblies, what game build they use, which generator and settings they use, and whether an independently produced set works on DMM. No independent build or compatibility test has taken place. A release that arrives before the DMM launcher update is evidence about timing only.

## Scope and sources

This is a historical audit for the next technical lead. The owner reserved implementation and coding plans for another session. Preserve the working installation, local source changes, original archives, APKs and historical files. No game, patcher or archived DLL was launched for this research. No private archives, Discord identities or screenshots are redistributed here.

| Evidence | Location and interpretation |
|---|---|
| Community ZIPs | `C:\[Gacha]\BackUp\ml_*.zip`. Use original ZIP members. Extracted directories can differ, including a missing configuration file in the inspected 12.10.0 directory. |
| DMM installation | `C:\[Gacha]\priconner`. The owner installs through the DMM catalog. No standalone installer or matching 12.9.7 Windows snapshot was supplied. |
| Historical pair | `%APPDATA%\BepInEx\Game\princess`. File dates and hashes identify local artifacts. Their producer and game version are unknown. |
| Android | `D:\Eris\Apk` and Eris `docs/research/apk-327-inventory.md`. Stock inputs are separate from patched outputs. |
| Framework | `D:\XUAT-for-Priconne`, [framework specification](../PRICONNE_FRAMEWORK_SPEC.md). Remote baselines at audit time were `priconne/sandbox@562c58abcfa5fb7a2be6c528ad60c4711740474c` and `master@7630be708c7a0df8c2c02330fad6977e07520381`. Neither identifies a community loader build. |
| Translation distribution | `C:\[Gacha]\PriconneRe-TL`, [25 May 2023 release](https://github.com/ImaterialC/PriconneRe-TL/releases/tag/20230525). Its changelog records 64-bit IL2CPP support, a dedicated framework and translation plugin. |
| Owner testimony | Installation behavior, timing, maintenance history and Discord context. These observations have no independent release-time measurements. |

## Historical record

The owner recalls the move from 32-bit Mono to 64-bit IL2CPP around April–May 2023. The public May release establishes support by that date. It does not establish the first community loader release or a continuous lineage to the present DLLs. The owner recalls annual Unity updates with little significant disruption since 2023. The sample covers only part of that period.

Following loss of older Discord history, the earliest surviving attachment identified by the owner is 11.2.0 on 13 May 2025. The October–November screenshot shows posts labeled **Interop** on 14 October (11.5.1), 22 October (11.5.5) and 19 November (11.6.3). The first post speculates about raid fixes. The screenshot gives no explanation for the loader changes. The owner recalls no special event in that interval. There is no evidence here for a maintainer change, engine migration or deliberate withdrawal of tooling as the cause.

The owner reports receiving finished archives without a source repository, normally restoring translation by extracting and replacing files. Releases often precede the end of maintenance and sometimes the DMM update. Delays reportedly track contributor availability. The elapsed production time, degree of automation and source platform were never measured.

## What actually changed

Each row compares against the preceding **available** ZIP in filename-date order. Groups A–C are local labels for distinct SHA-256 pairs of `BepInEx.Unity.IL2CPP.dll` and `Initializer.Preloader.dll`. Counts include regular files only. A delta counts one path per addition, removal or content change. It can exceed the new file count when paths disappear. Interop includes auxiliary files alongside DLLs.

| Archive | Group | Files | Interop files | Interop delta | Other delta |
|---|---|---:|---:|---:|---:|
| ml_11.2.0_20250513.zip | A | 336 | 101 | — | — |
| ml_11.2.20_20250613.zip | A | 336 | 101 | 100 | 0 |
| ml_11.3.0_20250711.zip | A | 336 | 101 | 100 | 0 |
| ml_11.4.12_20251006.zip | A | 335 | 101 | 100 | 1 |
| ml_11.5.0_20251009.zip | A | 335 | 101 | 100 | 0 |
| ml_11.5.1_20251014.zip | A | 335 | 101 | 100 | 0 |
| ml_11.5.5_20251022.zip | A | 335 | 101 | 100 | 0 |
| ml_11.6.3_20251119.zip | B | 352 | 107 | 109 | 44 |
| ml_12.9.0_20261111.zip | C | 347 | 102 | 109 | 6 |
| ml_12.9.5_20261119.zip | C | 342 | 97 | 101 | 0 |
| ml_12.9.6_20261120.zip | C | 342 | 97 | 96 | 0 |
| ml_12.9.7_20261127.zip | C | 342 | 97 | 96 | 0 |
| ml_12.10.0_20261223.zip | C | 342 | 97 | 96 | 0 |

All thirteen internal `BepInEx/interop/version` values match the corresponding filename version. Every package has identical `dxgi.dll` and `BepInEx/config/BepInEx.cfg` bytes. No ZIP contains a standalone `GameAssembly.dll` or `global-metadata.dat`. The first three ZIPs include `XUnity.Common.dll` in core. This shared dependency is distinct from the translation plugin.

- **A, seven samples.** The package includes PrincessDumper and Il2CppDumper DLLs and XML documentation. Core strings mention `princess`, `GameAssembly.dll`, `global-metadata.dat`, Cpp2IL dummy assembly generation and interop generation. The configuration describes saving runtime binaries processed by PrincessDumper under `BepInEx/princess`. It sets `UpdateInteropAssemblies = false`, `DumpAssemblies = false` and `DumpDummyAssemblies = true`. Files, strings and switches do not establish that the generation path ran successfully.
- **B, one sample.** Between 22 October and 19 November 2025 the four dumper files disappear and 44 paths outside interop change. The 11.6.3 core contains `This version cannot generate interops`. The same configuration still mentions PrincessDumper, so configuration comments alone are unreliable evidence of installed functionality.
- **C, five samples.** Across the gap from 19 November 2025 to 11 November 2026, six paths outside interop differ. They cover the IL2CPP core, preloader and four Il2CppInterop libraries. Nearly a year is unsampled. The 12.9.0 to 12.9.5 comparison loses five interop files in net terms. The final three comparisons each change 96 interop paths.

A different binary hash establishes a byte difference. It cannot establish how many class definitions, signatures or plugin dependencies changed. Generated identifiers and build metadata can vary. The next useful comparison is the managed API surface actually consumed by XUAT and its companion plugins, with packaging changes counted separately.

## Two different failure signals

### Version fallback in the owner screenshot

The dialog reports game **11.4.0** and modloader **11.3.0**, with “Mod loader is out of date!” and “Plugins will be disabled until you update it.” The screenshot describes a version mismatch. It does not show a crash or establish that the old APIs would fail. There is no 11.4.0 ZIP in the census.

All sampled preloaders contain the outdated-loader message. Static strings in the recent preloader include `./PrincessConnectReDive_Data/StreamingAssets/version`, `interop/version`, `LastPromptedVersion`, `__PLUGINSDISABLED__` and a warning for a loader newer than the game. This supports a version check in the preloader. The exact branches and runtime behavior were not traced. The fallback already appears in the earliest sampled binary. Its introduction date is unknown.

### Startup on the installed 12.10.0 client

Both `PrincessConnectReDive_Data/StreamingAssets/version` and `BepInEx/interop/version` read **12.10.0**. The installed dxgi, IL2CPP core, preloader and interop Assembly-CSharp files match the December ZIP by SHA-256. These four checks do not establish full directory equality.

The existing `BepInEx/LogOutput.log` identifies BepInEx 6.0.0, reported commit `1a135415a243e56f47df41efdf6a848e104ca7cf`, Windows x64, Unity 6000.0.75f1 and .NET 6.0.7. Selected messages in order:

```text
Detected outdated interop assemblies, will regenerate them now
This version cannot generate interops
Class::Init signatures have been exhausted, using a substitute!
Loading [XUnity Auto Translator 5.6.1]
Loading [XUnity Resource Redirector 2.1.0]
Chainloader startup complete
```

The log also reports Initializer.Preloader 1.0.0.0 and 11 plugins to load. InteropManager can report stale assemblies while both version markers agree and the chainloader still completes. Keep the stale-assembly warning, preloader fallback, plugin load and visible translation as separate observations. Neither a matching version marker nor startup completion proves correct translation. Changing a version marker would not validate compatibility.

## Historical AppData pair

Both files carry the same local last-write timestamp, **23 June 2025 09:29:28**, between the 11.2.20 and 11.3.0 packages. Last-write time does not establish creation time.

```text
File  bytes  SHA-256
GameAssembly.dll  46891008  76e984cb9a91c230714fe1fdb1e89f15229c5b2f9f16f9ea0cf24e4076c3a08f
global-metadata.dat  7875180  01151ddc593d45dd7e24bdba36719e5210e0384e24d03661e8dd5ebccaedc613
```

The installed DMM GameAssembly.dll measured 171,215,256 bytes. No standalone global-metadata.dat was found under PrincessConnectReDive_Data. The name `princess` and the dates fit group A, but the documented relative output path differs from the observed roaming directory. No write trace, provenance record or version binding links these files to PrincessDumper. Preserve them as historical samples. They cannot serve as verified 12.10.0 inputs.

## Android evidence and Project Eris

| Android manifest version | Package code | Base APK bytes | ARM64 split bytes | libil2cpp.so bytes | Matching ZIP | Matching DMM |
|---|---:|---:|---:|---:|---|---|
| 12.9.7 | 327 | 42,191,036 | 121,603,163 | 309,840,448 | Yes | Unavailable |
| 12.10.0 | 330 | 42,191,036 | 121,447,515 | 309,393,568 | Yes | Installed |

The two stock XAPKs each contain a base APK and ARM64 split. Version names were read from the base manifests. The split carries `lib/arm64-v8a/libil2cpp.so`. No standalone global-metadata.dat entry was observed in the inspected APKs. Eris documents protection on the 327 native library. Absence of a named file does not identify a storage mechanism or show that Android and Windows use the same one.

The owner reported Eris Phase 3B [PR #10](https://github.com/ImaterialC/Eris/pull/10) merged at `3987c275eeb3b7e0e0600f5829a83b4a3f2a5ca0`, also observed as local main. The reported [Actions run](https://github.com/ImaterialC/Eris/actions/runs/52111700909) passed six jobs covering JVM core/bridge/CLI, compiler–installer–runtime pack compatibility, Rust Senbei host/ARM64 builds, native liberis, Android debug/release packaging and the build without Senbei. Manual smoke-327 was skipped. CI results were supplied by the owner and were not revalidated here.

The reported scope includes native runtime, compiler and texture filtering, patcher core and CLI, MasterDB rotation and Android app. Phase 4 device installation, pack storage, cold boot and visible AtlasTitle, MasterDB, UI, banner and story translation remained unverified at handoff. Eris provides useful packaging and validation experience. It has not demonstrated Windows interop generation.

## Questions for the next technical lead

1. **What actually changes between game versions?** Compare normalized public types, method signatures and dependencies across the closely spaced 12.9.5–12.9.7 samples, then 12.10.0. Identify changes that affect plugin consumers. Keep raw hashes as provenance.
2. **Which platform supplied the inputs?** Android-first production, earlier Windows availability and reuse of prior artifacts remain hypotheses. Compare platform-specific API evidence for the matched 12.10.0 set. A shared release number, an Android JNI module name or an early Discord post cannot settle provenance. A maintainer build record would carry more weight.
3. **Which components are actually required?** Distinguish the community loader, distributed interop, XUAT, Resource Redirector and game-specific plugins. Record tool versions and dependency identities where available. The BepInEx log commit alone does not identify the producer's complete build environment.
4. **What would establish independence?** A reproducible, independently built set with recorded inputs and dependencies, successful DMM startup, loaded translation plugins and visible English text in representative UI and stories. Repeat across a subsequent release before claiming routine independence. Annual Unity migration support requires separate evidence.

No replacement loader, generator, repository name or architecture was approved. The immediate research priority is identifying the recurring compatibility dependency. There is no need to assume a full XUAT rebuild on every release.

## Appendix A — Reproduction and identity

Read the ZIP central directory, exclude directories, reject duplicate member names and hash each decompressed member with SHA-256. Compare the union of paths against the previous sample. Classify paths beginning with `BepInEx/interop/` separately. Hash each original ZIP as a whole for transport identity. The first numeric column below identifies the game version. The two digests identify the archive and its interop Assembly-CSharp.dll respectively.

```text
Version   ZIP SHA-256                                                        Assembly-CSharp.dll SHA-256
11.2.0    05faf55c952d5fd881677aa39a3aa0f87d5661a9525ad82d6f0f78833d2f96a8  4bffbb9533dd333a2b73eaa9be9310303715020d896f1d82ea55158a87b54b2f
11.2.20   13c9392d9e0b17807ccfada70b153b6d4bd1501729e406c92c8122d4455ae621  bccf7896e048c021b1be723b717a337620a93ffcf53811d54e931ca881661509
11.3.0    49c29c95b2b4839968ed694ad4f94ba058fba90b201f4e346d1b6f79ffe1579e  b5e1041beb4e83298d555594cb02b37811811bb6573c112296c6ad55e802153c
11.4.12   7894ff32f8d52fd11bbd62d5a74b72b1134424f47da98608705fdd5d278b707b  5caf21dd413170c6957dd65b6c04d23067ab281eebda726ab9b1cffc2d9b6c9c
11.5.0    4d5946bd8b77fcf1166bb9e0df68e0db99a9ddd9ac79a0a2f5af8d63f93d0440  9bf3076f7f5145a717d1ecbfece540447dcad75de6e6694aff6ed0109a16513d
11.5.1    e611fd7da08e31a4086a99295d1e857e8a2389ae0738ba6e85d268a23ddb0e14  3cc0706dbdb944d60113bcde220e140332afd9e4dbcd0742e9a1a5f8ab676f0c
11.5.5    865f3971a0b838cc0a0a615ecd15dedb98e4e72187c73fa831d4184fa3223beb  88212625a79e663634b7e8a238b52f92defdb04d81f00677ca0ee34c0d76ee85
11.6.3    e8c6e004f973ba4ed168657fe3b9b1c69c316750440bd08520edd09dd9ad0220  cd2bb0f4161a0521026587e7a52ccc6fed5b5db2e03a55ee9d9f548a5cd536dd
12.9.0    1850f2c92237a7147f8ff03503a6bff2a725d7e321f0efb260af84db2576f0f3  9f98050332b8f1975077c883af77bcfc784c6e537e2c57990df545c4ea02be93
12.9.5    d66a86a7e5e3ac8daba7513689243d1c179ad1e673fbb91c31407fa6c9133382  5e233a03d37dc4ec3a7cfe97735b893bdd45ee68a01f696d6d27e0e0daf6167a
12.9.6    e6b46d5a93705a0f487adf0eeba81b63da9addc2e06ce125cd1dbe0368f36a84  ce8606d8babf940271f2776379be2b47458394e746590809aa4686c531bb216f
12.9.7    1c687ee9cfeaddf58848d98c856fed3caf9fd94184566ef7462993ee5c4cfc8b  2bc29c94a4d5bcf1cd9115eb06cccd81bbd27a8e2ab660be9ea95820b73c3544
12.10.0   91567284ba9ef87acc7ace718123622bc3baf325ffee38bee747cd9e60f5b4c4  53a366fdba5f3d71f21438a40138b311925cafaaaff38ce1b8ee61eee68d1ff1
```

Core means `BepInEx/core/BepInEx.Unity.IL2CPP.dll`. Preloader means `BepInEx/patchers/Initializer.Preloader.dll`.

```text
Group A core       7ff90b63cff472bd441e348ae13c980ef3cf01ea4b161634e0296124f2d6d852
Group A preloader  ba22fe8806f670404e147744af1dbbac1fd72adc56fce2ffb9d02d3246cce2cd
Group B core       486a2177e8f1a7028e1f334e99811c0f44dbcf76f861752313d6603f60ad38bd
Group B preloader  23a6413114ffc50cd1300d98dfe0f7db0c3a0373100e414db182fb4689bcb0d0
Group C core       142ec5e64d4307eeb74e30bee5dd15384923407f2c18cfa7fae0b93d02e054a8
Group C preloader  878eb1a01b9f66c8c9c2e652e0e70c09b8b374d2582a79fae9f553601c6bb09b
All     dxgi.dll   b62527480ddcc6336faf4ffb8955558dc4004104a1400725a68fd69f5e2a8cf1
All     BepInEx.cfg c12b3183a1bae674c4803c22e35ab7f0528faa4de1879ff4d96bfcaf576ebb72
```

## Appendix B — Every changed path outside interop

These are the only three comparisons with changes outside interop. “Changed” means the same path exists in both ZIPs with different bytes.

### 11.3.0 to 11.4.12

- Removed `BepInEx/core/XUnity.Common.dll`

### 11.5.5 to 11.6.3

- Added `BepInEx/core/AsmResolver.DotNet.Dynamic.deps.json`
- Added `BepInEx/core/AsmResolver.DotNet.Dynamic.dll`
- Changed `BepInEx/core/AsmResolver.DotNet.dll`
- Changed `BepInEx/core/AsmResolver.PE.File.dll`
- Added `BepInEx/core/AsmResolver.PE.Win32Resources.deps.json`
- Added `BepInEx/core/AsmResolver.PE.Win32Resources.dll`
- Changed `BepInEx/core/AsmResolver.PE.dll`
- Added `BepInEx/core/AsmResolver.Symbols.Pdb.deps.json`
- Added `BepInEx/core/AsmResolver.Symbols.Pdb.dll`
- Changed `BepInEx/core/AsmResolver.dll`
- Added `BepInEx/core/AssetRipper.CIL.dll`
- Added `BepInEx/core/AssetRipper.Primitives.dll`
- Changed `BepInEx/core/BepInEx.Core.dll`
- Changed `BepInEx/core/BepInEx.Core.xml`
- Changed `BepInEx/core/BepInEx.Preloader.Core.dll`
- Changed `BepInEx/core/BepInEx.Unity.Common.dll`
- Changed `BepInEx/core/BepInEx.Unity.IL2CPP.dll`
- Changed `BepInEx/core/BepInEx.Unity.IL2CPP.xml`
- Added `BepInEx/core/CommandLine.dll`
- Changed `BepInEx/core/Cpp2IL.Core.dll`
- Added `BepInEx/core/Cpp2IL.deps.json`
- Changed `BepInEx/core/Disarm.dll`
- Changed `BepInEx/core/Gee.External.Capstone.dll`
- Changed `BepInEx/core/Iced.dll`
- Removed `BepInEx/core/Il2CppDumper.dll`
- Removed `BepInEx/core/Il2CppDumper.xml`
- Changed `BepInEx/core/Il2CppInterop.Common.dll`
- Changed `BepInEx/core/Il2CppInterop.Generator.dll`
- Changed `BepInEx/core/Il2CppInterop.HarmonySupport.dll`
- Changed `BepInEx/core/Il2CppInterop.Runtime.dll`
- Added `BepInEx/core/Il2CppInterop.StructGenerator.dll`
- Changed `BepInEx/core/LibCpp2IL.dll`
- Changed `BepInEx/core/MonoMod.RuntimeDetour.dll`
- Changed `BepInEx/core/MonoMod.Utils.dll`
- Added `BepInEx/core/Pastel.dll`
- Removed `BepInEx/core/PrincessDumper.dll`
- Removed `BepInEx/core/PrincessDumper.xml`
- Changed `BepInEx/core/StableNameDotNet.dll`
- Added `BepInEx/core/System.Runtime.CompilerServices.Unsafe.dll`
- Changed `BepInEx/core/WasmDisassembler.dll`
- Changed `BepInEx/core/dobby.dll`
- Added `BepInEx/core/runtimes/win-x64/native/capstone.dll`
- Added `BepInEx/core/runtimes/win-x86/native/capstone.dll`
- Changed `BepInEx/patchers/Initializer.Preloader.dll`

### 11.6.3 to 12.9.0

- Changed `BepInEx/core/BepInEx.Unity.IL2CPP.dll`
- Changed `BepInEx/core/Il2CppInterop.Common.dll`
- Changed `BepInEx/core/Il2CppInterop.Generator.dll`
- Changed `BepInEx/core/Il2CppInterop.HarmonySupport.dll`
- Changed `BepInEx/core/Il2CppInterop.Runtime.dll`
- Changed `BepInEx/patchers/Initializer.Preloader.dll`
