# Implementation Plan: Open-Source `PrincessRedirector` Replacement (P0-C — Rev 2)

- **Date:** 2026-12-22
- **Target Repo / Branch:** `ImaterialC/XUAT-for-Priconne` (`priconne/sandbox` @ `f7a5639c48a3eda1977f186b3ff8605563d1d171`)
- **Reference Distribution Repo:** `ImaterialC/PriconneRe-TL` (`master` @ `37d0859cdc187ec70a6c05fd9f91eb1e00d3bd93`)
- **Synced Spec:** `docs/PRICONNE_FRAMEWORK_SPEC.md` §7 (`f7a5639`)
- **Status:** `REV 2 — UPDATED WITH MAINTAINER REQUIREMENTS & EDGE-CASE REVIEW (READY FOR FINAL APPROVAL)`

---

## Goal Description

Design and build a clean, maintainable, open-source replacement for the closed-source legacy `PrincessRedirector.dll` (`12,800 B`, `.NET 6` / BepInEx 6 IL2CPP) inside `ImaterialC/XUAT-for-Priconne` (`priconne/sandbox`).

The replacement must:
1. **Reliably swap `lipsyncothers2_assetmanifest` bundles** (e.g., `a/lipsyncothers_lipsync_love_1413.unity3d` and sibling `lipsyncothers_lipsync_*.unity3d` bundles containing `Elements.LipSyncOthersData` dialogue text) as well as any future `.unity3d` asset bundles.
2. **Support custom archive subfolders out of the box** (organized by translation source such as `RedirectedResources/Manual/`, `Global/`, `Auto/`, or arbitrary nested folders) while keeping **100% drop-in compatibility** with all 2,496 existing flat `RedirectedResources/storydata_*.unity3d` bundles, `Elements.Parser.ConvertBinaryToCommandList` (`SanitizeStory`), and `Elements.PartsDialogStorySkip.InitializeParam` (`ForceStorySkipFontSize`).
3. **Resolve duplicate basenames deterministically and non-fatally** using configurable folder priority (`FolderPriorityOrder`) with clear `USED` / `IGNORED` console + log warnings.
4. **Eliminate all verified bugs and hazards** in legacy `PrincessRedirector.dll` (unnecessary rewriting of Unity 6 Win64 bundles, in-place disk mutation, null-fallthrough on invalid bundles, unguarded `_isSaveForDownload`/`_isAssetNameOnly`/`DeleteFile` paths, `System.Windows.Forms` dependency, `Time.timeScale` pause hack, and false-positive hook logs).
5. **Enforce structured, module-attributed diagnostics**: every warning, error, and fallback carries `[PrincessRedirector:<Module>]`, target file path, cause, and action taken, alongside a Startup Health Report and opt-in filterable runtime asset tracer.

---

## Locked Maintainer Decisions

| Decision | Status | Locked Choice |
| :--- | :--- | :--- |
| **1. `AssetsTools.NET` Packaging** | **LOCKED (1A)** | Reference MIT NuGet `AssetsTools.NET` (`3.0.0`) in `Priconne.Redirector.Core.csproj` and ship the matching `AssetsTools.NET.dll` alongside `PrincessRedirector.dll` (`classdata.tpk` no longer required; static scan verified no other plugin uses `AssetsTools.NET.dll`). |
| **2. Legacy Android Conversion Storage** | **LOCKED** | Atomic sidecar cache (`BepInEx/cache/PrincessRedirector/`); `RedirectedResources/` is never mutated in place. Native Win32/Win64 bundles (`TargetPlatform` `5` or `19`) pass through completely untouched. |
| **3. Subfolder Indexing & Duplicates** | **LOCKED (Updated)** | `EnableRecursiveSubfolderIndex = true` by default. Non-fatal **first-wins** duplicate resolution governed by configurable `FolderPriorityOrder` + deterministic tie-breakers, with loud `[PrincessRedirector:Index]` `USED`/`IGNORED` warnings. |
| **4. Build Entry Point** | **LOCKED** | Standalone `PrincessRedirector.sln` covering the 3 `.NET 6` projects so `dotnet build` & `dotnet test` run cleanly without touching legacy `net35`/`net471` projects in `XUnity.AutoTranslator.sln`. |
| **5. Log Attribution & Tests** | **LOCKED** | Mandatory `[PrincessRedirector:<Module>]` attribution with file path, cause, and action on every warn/error/fallback; lean, high-signal xUnit suite. |

---

## Verified Empirical Baseline (Static & Local Inspection)

| Finding | Verified Evidence | Architectural Impact |
| :--- | :--- | :--- |
| **Game local cache hashing** | In `%USERPROFILE%\AppData\LocalLow\Cygames\PrincessConnectReDive\a\`, `a/lipsyncothers_lipsync_love_1413.unity3d` is stored as `a/76033c59a2f164bd4ca4fcc358c9bde54270dbb5` = `SHA1("lipsyncothers_lipsync_love_1413.unity3d")` (same for `font_*`, `consttext_*`, and sampled `lipsyncothers_*`). `manifest.db` stores `a/<name> -> XXHash64`; manifest col 2 (`2d70dfe64181d8d4af8dcbe783b0a314`) is the CDN download MD5. | `Cute.AssetManager.BuildAssetLocalCachePath*` receives the **logical name** before SHA-1 hashing; `AssetBundle.LoadFromFile*` sees `a/<sha1>`. |
| **Full `RedirectedResources` platform census (2,496 `.unity3d`)** | **2,492** legacy `storydata_*.unity3d` are `TargetPlatform = 13` (`Android`, `2018.4.36f1`). **4** modern `storydata_1419001..1419004.unity3d` and all real PC cache / `lipsyncothers_lipsync_love_1413.unity3d` bundles are `TargetPlatform = 19` (`StandaloneWindows64`, `0.0.0`). | Accepting **both `5` and `19`** as native Windows platforms avoids rewriting Unity 6 `0.0.0` `MonoBehaviour` bundles completely. |
| **Exclusive `AssetsTools.NET.dll` consumer** | Only `PrincessRedirector.dll` in `PriconneRe-TL/src/BepInEx/plugins/` references `AssetsTools.NET.dll`. | Safe to ship NuGet `AssetsTools.NET 3.0.0` with zero cross-plugin ABI conflict. |
| **`XUnity.ResourceRedirector` dormant** | `AutoTranslatorConfig.ini` disables both `EnableTextAssetRedirector` and `LogAllLoadedResources`; initializing `ResourceRedirection` patches 21 hooks untested on Priconne Unity 6 (`6000.0.58f2`) IL2CPP `_Injected` wrappers. | Hardened 4-overload `Cute.AssetManager` + `DeleteFile` guard + opt-in 2-hook `AssetBundle` trace/CRC guard is far safer and covers `LoadFromMemory`/`CriFs`/raw file loads too. |
| **`lipsyncothers` payload (Kyouka Stage 1 census)** | Bundles contain `AssetBundle` + `MonoScript` + `Elements.LipSyncOthersData` `MonoBehaviour` (`recordList` with `voice_id`, `lines`, `time`, `is_enable`, `face`), not an embedded `TextMesh`. | Bundle swap works generically now (P0-C); Phase 2 `PriconneTL.GameAdapter` can optionally add a direct runtime `.lipsync.json`/`.txt` overlay on `Elements.LipSyncOthersData`. |

---

## Critical Edge-Case Review & Design Pushbacks (Rev 2)

Evaluating the Rev 2 maintainer requirements uncovered **4 subtle edge cases** where a naive implementation would surprise translators. Each pushback below proposes a cleaner, deterministic rule:

### Pushback 1: Preventing `Auto/` From Beating `Manual/` (and Unlisted Custom Folders)
- **Problem:** Under plain alphabetical sorting (`OrdinalIgnoreCase`), `Auto` < `Global` < `Manual` — so unproofread machine translations in `Auto/` would silently beat `Manual/` and `Global/`. Even with a static list `Manual, Global, Auto`, an unlisted custom folder like `Proofread/` or `Lipsync/` would fall *after* `Auto/`!
- **Cleaner Design — `FolderPriorityOrder` with `.` (Root) and `*` (Unlisted Wildcard):**
  - Default config:
    ```ini
    FolderPriorityOrder = ., Manual, Global, *, Auto
    ```
  - **Token semantics:**
    - `.` = flat `RedirectedResources/` root (so an urgent flat hotfix or existing flat file wins over subfolders unless the maintainer reorders `.` later, e.g., `Manual, Global, ., *, Auto`).
    - Named prefixes (`Manual`, `Global`, `Auto`, or nested prefixes like `Manual/Hotfix`) match the relative directory equal to the entry OR starting with `entry + "/"` (case-insensitive, first matching token in `FolderPriorityOrder` sets the rank).
    - `*` = wildcard bucket for all other custom subfolders (`Proofread/`, `Lipsync/`, `Event/`, `a/`, etc.). If the user omits `*`, unlisted folders default to the lowest rank (after the last listed entry).
  - **Deterministic tie-breaker within the same priority bucket:**
    1. **Priority rank** (`0..N` from `FolderPriorityOrder`).
    2. **Shallowest directory depth** (`0` = root, `1` = top-level folder, `2` = nested) — ensures `Manual/storydata_1.unity3d` (depth 1) always beats `Manual/Archive/storydata_1.unity3d` or `Manual/Old/storydata_1.unity3d` (depth 2) regardless of alphabetical order.
    3. **Lexicographical `StringComparer.OrdinalIgnoreCase`** on the normalized forward-slash relative path — 100% OS/locale-independent.

### Pushback 2: Drop Special "Exact Relative Path (`a/<file>`) Beats Subfolder Priority" Tier
- **Problem in Rev 1:** Rev 1 checked `<root>/<dir>/<filename>` (e.g., `RedirectedResources/a/foo.unity3d`) *before* the recursive basename index. Under the new source-folder workflow, if a maintainer left an old copy in `RedirectedResources/a/lipsyncothers_lipsync_love_1413.unity3d` and placed a newer manual translation in `RedirectedResources/Manual/lipsyncothers_lipsync_love_1413.unity3d`, `a/` would **silently override `Manual/`** and **bypass the duplicate warning**!
- **Pushback / Cleaner Design:**
  - Per `docs/PRICONNE_FRAMEWORK_SPEC.md` §7, folder names are free-form archive labels while **bundle filenames are canonical** (`storydata_*.unity3d`, `lipsyncothers_lipsync_*.unity3d`, etc.).
  - Therefore, **treat `a/` as an ordinary subfolder inside the single unified `RedirectedResourceIndex`** governed by `FolderPriorityOrder`!
  - Result:
    - If `RedirectedResources/a/lipsyncothers_lipsync_love_1413.unity3d` is the **only** copy -> it still matches and loads cleanly.
    - If both `Manual/lipsyncothers_lipsync_love_1413.unity3d` and `a/lipsyncothers_lipsync_love_1413.unity3d` exist -> **`Manual/` wins cleanly** via `FolderPriorityOrder = ., Manual, Global, *, Auto` AND a single `[PrincessRedirector:Index]` `USED`/`IGNORED` duplicate warning fires.
    - Zero hidden bypasses, one mental model for every maintainer.

### Pushback 3: `AllowDynamicFileLookup` vs. Subfolders + Live `Alt+R` Index Reload
- **Problem:** When `EnableRecursiveSubfolderIndex = true`, scanning the entire directory tree on every runtime cache-path miss would hurt frame rate, whereas checking only flat `<root>/<filename>` on miss creates two quirks: (a) a newly dropped file inside `Manual/` isn't seen without a restart, and (b) if `Auto/story.unity3d` was already indexed at startup, a new root file dropped later wouldn't override it.
- **Pushback / Cleaner Design:**
  1. Keep runtime lookups **`O(1)` in-memory** against the immutable `IndexSnapshot`.
  2. Keep `AllowDynamicFileLookup = true` strictly as a **miss-only, 1-stat flat-root fallback** (`<root>/<filename>` — zero recursive disk walk on the hot path), and verify `File.Exists(entry.FullPath)` before loading an indexed hit (if a user deleted/moved an indexed file mid-session, log `[PrincessRedirector:Index] WARN ... action="Falling back to original game cache"` and fall back cleanly instead of crashing).
  3. **Hook XUAT's existing `Alt+R` reload (`AutoTranslationPlugin.LoadTranslations` postfix when `reload == true`)** via `AutoTranslatorBridge` (guarded by `ReloadIndexOnXuatReload = true`) to atomically rebuild `IndexSnapshot` + re-emit any duplicate `USED`/`IGNORED` warnings in <15 ms.

### Pushback 4: Default-On Recursive Scan Hygiene & Console Spam Cap
- **Problem:** Making `EnableRecursiveSubfolderIndex = true` the default means the scanner walks everything under `RedirectedResources/` (`!!Index.md`, `.git/`, Kyouka `.lipsync.json` sidecars, `_backup/` folders, or accidental 0-byte stubs).
- **Cleaner Design:**
  - Always skip dot-prefixed segments (`.git`, `.cache`, `.vs`) and configurable `IgnoredFolderNames = _disabled, _backup`.
  - Skip non-asset doc/metadata/archive/temp extensions (`.md`, `.txt`, `.json`, `.yaml`, `.yml`, `.ini`, `.cfg`, `.log`, `.bak`, `.tmp`, `.part`, `.ps1`, `.py`, `.sh`, `.bat`, `.zip`, `.7z`, `.rar`) so `!!Index.md` and `.lipsync.json` files sitting beside bundles never pollute the index.
  - Skip `0`-byte files with an explicit `[PrincessRedirector:Index]` `WARN` (`cause="File is 0 bytes"` | `action="Ignored during index scan"`).
  - Cap per-duplicate startup warning blocks via `MaxDuplicateWarningsLogged = 50` (default `50`; `0` = unlimited), emitting a single summary line if more than 50 duplicate basenames exist during a bulk reorganization.

---

## Open Defaults for Final Sign-Off

1. **Default `FolderPriorityOrder`:** `., Manual, Global, *, Auto` (root first, then `Manual`, `Global`, any other custom subfolder `*`, and `Auto` last).
2. **Unified Precedence (No Special `a/` Override):** Treat `RedirectedResources/a/` like any other subfolder under `FolderPriorityOrder` so `a/` can never silently beat `Manual/`.
3. **Live Subfolder Refresh on XUAT `Alt+R`:** Rebuild the recursive index snapshot automatically when XUAT reloads translations (`ReloadIndexOnXuatReload = true`), while keeping per-call `AllowDynamicFileLookup = true` limited to a 1-stat flat-root miss check.

---

## Structured Logging & Submodule Attribution Contract

Every warning, error, and fallback emitted to BepInEx console/log routes through a single `RedirectorLog` helper using canonical `[PrincessRedirector:<Module>]` tags and a uniform key-value suffix:

```text
[PrincessRedirector:<Module>] <Message> | file="<path>" | cause="<reason>" | action="<action taken>"
```

| Canonical Tag | Responsibility |
| :--- | :--- |
| `[PrincessRedirector:Startup]` | Plugin load, config validation, Startup Health Report |
| `[PrincessRedirector:Index]` | Recursive scan summary, `USED`/`IGNORED` duplicate warnings, 0-byte skip warnings, stale-file fallback, `Alt+R` index reload |
| `[PrincessRedirector:AssetManagerHook]` | `Cute.AssetManager` cache-path intercepts, safety-guard skips, runtime traces, unexpected hook exceptions |
| `[PrincessRedirector:BundleNormalizer]` | Platform inspection, sidecar cache conversions, corrupt/truncated bundle failures & fallback |
| `[PrincessRedirector:DeleteGuard]` | Blocked `Cute.AssetManager.DeleteFile` calls targeting protected roots |
| `[PrincessRedirector:StorySanitizer]` | `Elements.Parser.ConvertBinaryToCommandList` patch status & runtime error recovery |
| `[PrincessRedirector:StorySkipFont]` | `Elements.PartsDialogStorySkip.InitializeParam` patch status & runtime error recovery |
| `[PrincessRedirector:AutoTranslatorBridge]` | XUAT `DefaultRedirectedResourcePath` / `_isInTranslatedMode` binding & `Alt+R` hook |
| `[PrincessRedirector:AssetBundleTrace]` | Opt-in `AssetBundle.LoadFromFile*` traces & CRC-zeroing notices |

**Example Duplicate Warning (`WARN`):**
```text
[PrincessRedirector:Index] Duplicate bundle "storydata_2005011.unity3d" detected (3 copies) | action="Using highest-priority match and ignoring remaining duplicates"
  USED    [rank=1:Manual] RedirectedResources\Manual\storydata_2005011.unity3d
  IGNORED [rank=2:Global] RedirectedResources\Global\storydata_2005011.unity3d
  IGNORED [rank=4:Auto]   RedirectedResources\Auto\storydata_2005011.unity3d
```

**Example Bundle Failure Warning (`ERROR`):**
```text
[PrincessRedirector:BundleNormalizer] Bundle normalization failed | file="RedirectedResources\Manual\storydata_9999.unity3d" | cause="InvalidDataException: Truncated UnityFS header" | action="Falling back to original game cache path"
```

---

## Architecture Overview

```mermaid
flowchart TD
    Startup["Startup / Alt+R Reload"] --> Scan["RedirectedResourceIndex\nRecursive Scan (Default ON)\nSkip dot-dirs, _disabled/_backup, doc/json/0B\nSort by FolderPriorityOrder: ., Manual, Global, *, Auto\nTie-break: Depth -> OrdinalIgnoreCase"]
    Scan -->|"Duplicate basename"| DupWarn["[PrincessRedirector:Index] WARN\nUSED winner + IGNORED losers"]
    Scan --> Snap["Immutable IndexSnapshot\n(Basename Map + SHA-1 Reverse Map)"]

    Game["Game Client (Cute.AssetManager)"] -->|"BuildAssetLocalCachePath* (4 Overloads)"| Reentry{"Re-entrancy Depth > 0?"}
    Reentry -->|"Yes"| Orig["Original Cute.AssetManager"]
    Reentry -->|"No"| Guard{"TranslationActive &&\n!_isSaveForDownload &&\n!_isAssetNameOnly?"}
    Guard -->|"No"| TraceSkip["Opt-In Tracer (SKIP)"] --> Orig
    Guard -->|"Yes"| Norm["AssetPathNormalizer\n(Split dir/file, reject traversal, SHA-1)"]
    Norm --> Idx["IndexSnapshot Lookup (O(1))\n1. Basename Match (Priority-Ranked)\n2. SHA-1 Reverse Map\n3. Optional Flat-Root Miss Stat"]
    Idx -->|"Miss or Stale"| TraceMiss["Opt-In Tracer / Stale WARN"] --> Orig
    Idx -->|"Hit"| Plat{"IBundlePlatformNormalizer\nTargetPlatform in {5, 19}?"}
    Plat -->|"Yes (Win32/Win64)\ne.g. lipsyncothers, Win64 storydata"| Pass["Return Redirected Path Untouched\n(Zero Rewrite, Zero classdata.tpk)"]
    Plat -->|"No (Android 13 / Legacy)"| Cache{"Sidecar Cache Fresh?\n(size + mtime match)"}
    Cache -->|"Yes"| CacheHit["Return Cached Path"]
    Cache -->|"No"| Convert["Atomic Convert -> TargetPlatform=5 + LZ4\n(BepInEx/cache/PrincessRedirector/)"]
    Convert -->|"Success"| CacheHit
    Convert -->|"Error (Corrupt/Truncated)"| Fallback["[PrincessRedirector:BundleNormalizer] ERROR\nFallback to Original"] --> Orig

    Del["Cute.AssetManager.DeleteFile(_path)"] --> DelGuard{"Inside RedirectedResources\nor Sidecar Cache?"}
    DelGuard -->|"Yes"| BlockDel["[PrincessRedirector:DeleteGuard] WARN\nBlock Delete"]
    DelGuard -->|"No"| AllowDel["Original DeleteFile"]

    AB["UnityEngine.AssetBundle\nLoadFromFile(_Internal) / Async"] -.->|"Opt-In Diagnostic / CRC Guard"| ABTrace["[PrincessRedirector:AssetBundleTrace]\nTrace Path, SHA-1 Match, CRC\n(Optional: Zero CRC on Redirected)"]
```

---

## Proposed Changes (`ImaterialC/XUAT-for-Priconne`, branch `priconne/sandbox`)

### Component 1: Pure `.NET 6` Core Library (`src/Priconne.Redirector.Core`)
- `[NEW] src/Priconne.Redirector.Core/Priconne.Redirector.Core.csproj` (`net6.0`, nullable enabled, NuGet `AssetsTools.NET` `3.0.0`).
- `[NEW] src/Priconne.Redirector.Core/PathResolution/AssetPathNormalizer.cs` — parses `(_directory, _filename)` or `_assetName`, rejects traversal/rooted paths/control chars, computes lowercase UTF-8 `SHA1(fileName)`.
- `[NEW] src/Priconne.Redirector.Core/PathResolution/FolderPriorityMatcher.cs` — parses `FolderPriorityOrder` (default `., Manual, Global, *, Auto`) and ranks candidates by `(priorityRank, depth, OrdinalIgnoreCase)`.
- `[NEW] src/Priconne.Redirector.Core/PathResolution/RedirectedResourceIndex.cs` — builds immutable `IndexSnapshot` (recursive default-on, skips dot-dirs, `IgnoredFolderNames`, doc/json/archive/temp extensions, and 0-byte files), resolves duplicates non-fatally (first-wins) with structured `USED`/`IGNORED` lists, builds `Basename -> Winner` + `SHA1 -> Winner` maps, and supports miss-only flat-root stat + stale-file detection.
- `[NEW] src/Priconne.Redirector.Core/Bundles/IBundlePlatformNormalizer.cs` & `AssetsToolsBundleNormalizer.cs` — zero-`classdata.tpk` `TargetPlatform` inspection with in-memory verdict cache, untouched pass-through for `5` & `19`, atomic sidecar LZ4 conversion (`TargetPlatform = 5`) for legacy Android (`13`), and fail-safe `FailedFallback` on error.
- `[NEW] src/Priconne.Redirector.Core/Story/StoryCommandSanitizer.cs` — exact verified `191511 -> 118011`, `191811 -> 118111`, and `\" -> "` on commands `1, 6, 11, 32` (+ arg 1 on `6`).
- `[NEW] src/Priconne.Redirector.Core/Diagnostics/RedirectorLogFormatter.cs`, `RedirectorHealthReport.cs`, `AssetTraceFormatter.cs` — `[PrincessRedirector:<Module>]` attribution, `USED`/`IGNORED` formatting, startup report, and regex-filtered tracing.

### Component 2: BepInEx 6 IL2CPP Plugin (`src/PrincessRedirector`)
- `[NEW] src/PrincessRedirector/PrincessRedirector.csproj` (`net6.0`, `AssemblyName = PrincessRedirector`, zero `Assembly-CSharp.dll`, zero `System.Windows.Forms`, zero `XUnity.ResourceRedirector`).
- `[NEW] src/PrincessRedirector/Configuration/RedirectorConfig.cs` — `BepInEx/config/PrincessRedirector.cfg` (`EnableRecursiveSubfolderIndex = true`, `FolderPriorityOrder = ., Manual, Global, *, Auto`, `IgnoredFolderNames = _disabled, _backup`, `AllowDynamicFileLookup = true`, `ReloadIndexOnXuatReload = true`, `MaxDuplicateWarningsLogged = 50`, etc.).
- `[NEW] src/PrincessRedirector/Diagnostics/RedirectorLog.cs` — unified `[PrincessRedirector:<Module>]` logger with per-file rate limiting.
- `[NEW] src/PrincessRedirector/Hooks/DefensivePatchRunner.cs` — isolated per-module Harmony registration (`OK` / `DISABLED` / `MISSING_TYPE` / `SIGNATURE_MISMATCH` / `PATCH_FAILED`).
- `[NEW] src/PrincessRedirector/Hooks/AutoTranslatorBridge.cs` — public `AutoTranslatorSettings.DefaultRedirectedResourcePath`, cached `FieldInfo` for `_isInTranslatedMode`, and `Alt+R` `LoadTranslations` live index reload hook.
- `[NEW] src/PrincessRedirector/Hooks/AssetManagerHooks.cs` — 4 `Cute.AssetManager.BuildAssetLocalCachePath*` overloads with `[ThreadStatic]` re-entrancy guard and `!_isSaveForDownload && !_isAssetNameOnly` gates.
- `[NEW] src/PrincessRedirector/Hooks/DeleteProtectionHooks.cs` — `Cute.AssetManager.DeleteFile` canonical prefix guard.
- `[NEW] src/PrincessRedirector/Hooks/StorySanitizerHooks.cs` & `StorySkipFontHooks.cs` — late-bound `Elements.Parser` & `Elements.PartsDialogStorySkip` compatibility patches.
- `[NEW] src/PrincessRedirector/Hooks/AssetBundleTraceHooks.cs` — opt-in 2-hook `AssetBundle.LoadFromFile_Internal` / `LoadFromFileAsync_Internal` trace + CRC guard.
- `[NEW] src/PrincessRedirector/Plugin.cs` — `[BepInPlugin("PrincessRedirector", "PrincessRedirector", "2.0.0")]` entry point.

### Component 3: Lean Unit Tests & Standalone Solution
- `[NEW] PrincessRedirector.sln` — clean `.NET 6` solution (`Core` + `Plugin` + `Tests`).
- `[NEW] test/Priconne.Redirector.Tests/` — **5 lean, high-signal xUnit test files (~25–30 cases)**: `AssetPathNormalizerTests.cs`, `RedirectedResourceIndexTests.cs`, `StoryCommandSanitizerTests.cs`, `AssetsToolsBundleNormalizerTests.cs`, `DeleteProtectionAndLoggingTests.cs`.

---

## Verification Plan

### Automated Verification
- `dotnet build PrincessRedirector.sln -c Release`
- `dotnet test PrincessRedirector.sln -c Release --verbosity normal`
- Isolated temp-directory real-bundle smoke test against copies of Android `storydata` (`13`), `storydata_1419001.unity3d` (`19`), `lipsyncothers_lipsync_love_1413.unity3d` (`19`), and a truncated bundle.

### Manual Live Client Verification
1. **Phase A (Trace & Regression):** Deploy `PrincessRedirector.dll` + NuGet `AssetsTools.NET.dll` with `TraceAssetPaths = true`, `TraceAssetBundleLoads = true`, `TraceFilterRegex = lipsync|storydata`; verify Startup Health Report, custom-subfolder `storydata` + duplicate `USED`/`IGNORED` warning + `SanitizeStory` + Skip dialog `fontSize = 17`, and capture live `lipsyncothers_lipsync_*` trace lines (`lipsync_love_1005` / `1413`).
2. **Phase B (End-to-End Swap):** Place a repacked `lipsyncothers_lipsync_love_1413.unity3d` under a custom subfolder (e.g., `RedirectedResources/Manual/`), test `Alt+R` index reload, confirm translated bond dialogue renders cleanly with zero disk mutation in `RedirectedResources/`, and verify `Alt+T` toggle parity.
