# Implementation Plan: Open-Source `PrincessRedirector` Replacement (P0-C)

- **Date:** 2026-12-22
- **Target Repo / Branch:** `ImaterialC/XUAT-for-Priconne` (`priconne/sandbox` @ `c5cf916d8f5fdd07d031cb6fac364b2cb2a237ae`)
- **Reference Distribution Repo:** `ImaterialC/PriconneRe-TL` (`master` @ `37d0859cdc187ec70a6c05fd9f91eb1e00d3bd93`)
- **Status:** `REVIEWED (READY) — AWAITING USER CONFIRMATION OF 4 CHOICES`
- **Source Plan Commit (`ImaterialC/A`):** `4a78ee2f45e9ac5db1304428c11adf116f814bf0`

---

## Goal Description

Design and build a clean, maintainable, open-source replacement for the closed-source legacy `PrincessRedirector.dll` (`12,800 B`, `.NET 6` / BepInEx 6 IL2CPP) inside `ImaterialC/XUAT-for-Priconne` (`priconne/sandbox`).

The replacement must:
1. **Reliably swap `lipsyncothers2_assetmanifest` bundles** (e.g., `a/lipsyncothers_lipsync_love_1413.unity3d` and sibling `lipsyncothers_lipsync_*.unity3d` bundles containing `Elements.LipSyncOthersData` dialogue text) as well as any future `.unity3d` asset bundles.
2. **Preserve 100% drop-in compatibility** with all 2,496 existing flat `RedirectedResources/storydata_*.unity3d` bundles, `Elements.Parser.ConvertBinaryToCommandList` story sanitization (`SanitizeStory`), and `Elements.PartsDialogStorySkip.InitializeParam` font sizing (`ForceStorySkipFontSize`).
3. **Eliminate all verified bugs and hazards** in legacy `PrincessRedirector.dll` (unnecessary rewriting of Unity 6 Win64 bundles, in-place disk mutation, null-fallthrough on invalid bundles, unguarded `_isSaveForDownload`/`_isAssetNameOnly`/`DeleteFile` paths, `System.Windows.Forms` dependency, `Time.timeScale` pause hack, and false-positive hook logs).
4. **Provide observability-first diagnostics**: a structured Startup Health Report and an opt-in, filterable runtime asset tracer to verify exact live `_directory`, `_filename`, overload, and `AssetBundle.LoadFromFile*` paths/CRCs in the Priconne JP client.

---

## Verified Empirical Baseline (Static & Local Inspection)

Before finalizing the architecture, the pinned interop assemblies, real Priconne PC local cache, and full `PriconneRe-TL` `RedirectedResources` corpus were inspected read-only:

| Finding | Verified Evidence | Architectural Impact |
| :--- | :--- | :--- |
| **Game local cache hashing** | In `%USERPROFILE%\AppData\LocalLow\Cygames\PrincessConnectReDive\a\`, `a/lipsyncothers_lipsync_love_1413.unity3d` is stored as `a/76033c59a2f164bd4ca4fcc358c9bde54270dbb5` = `SHA1("lipsyncothers_lipsync_love_1413.unity3d")` (same for `font_*`, `consttext_*`, and sampled `lipsyncothers_*`). `manifest.db` stores `a/<name> -> XXHash64`; manifest col 2 (`2d70dfe64181d8d4af8dcbe783b0a314`) is the CDN download MD5. | `Cute.AssetManager.BuildAssetLocalCachePath*` sees the **logical name** before SHA-1 hashing; `UnityEngine.AssetBundle.LoadFromFile*` sees the **SHA-1 path** `a/<sha1>`. |
| **Full `RedirectedResources` platform census (2,496 `.unity3d`)** | **2,492** legacy `storydata_*.unity3d` have `TargetPlatform = 13` (`Android`), `UnityVersion = "2018.4.36f1"`. **4** modern `storydata_1419001..1419004.unity3d` and all real PC cache / `lipsyncothers_lipsync_love_1413.unity3d` bundles have `TargetPlatform = 19` (`StandaloneWindows64`), `UnityVersion = "0.0.0"`. | Legacy `if (TargetPlatform != 5)` **wrongly triggers `AssetsTools.NET` rewrite + `classdata.tpk` lookup for `"0.0.0"` on every modern Win64 Unity 6 bundle** (including `lipsyncothers` and Kururu stories). Accepting **both `5` and `19`** as native Windows platforms avoids touching modern bundles completely. |
| **Exclusive `AssetsTools.NET.dll` consumer** | Static assembly-reference scan of every DLL in `PriconneRe-TL/src/BepInEx/plugins/` confirms **only** `PrincessRedirector.dll` references `AssetsTools.NET.dll` (`v2.0.0.0` AssemblyVersion, v3-style PascalCase API). | We own the `AssetsTools.NET.dll` upgrade/deployment boundary cleanly with zero cross-plugin breakage. |
| **`XUnity.ResourceRedirector` is dormant in Priconne** | `AutoTranslatorConfig.ini` sets `EnableTextAssetRedirector=False` and `LogAllLoadedResources=False`. `ResourceRedirection.Initialize()` lazily installs **21 Harmony hooks** across `AssetBundle.*` and `Resources.*` that are untested on Priconne's Unity 6 (`6000.0.58f2`) IL2CPP `_Injected` wrappers. | Using `XUnity.ResourceRedirector` as the primary hook surface introduces an unnecessary 21-hook blast radius on Unity 6 IL2CPP. |
| **`Cute.AssetManager` dangerous callers** | `Cute.AssetManager` exposes 4 cache-path builders (`BuildAssetLocalCachePath` 5-arg & 4-arg, `BuildAssetLocalCachePathPreinSupported` 2-arg & 1-arg) plus `DeleteFile(string _path)` and download-save paths (`_isSaveForDownload == true`). | Must gate on `!_isSaveForDownload && !_isAssetNameOnly` and protect `Cute.AssetManager.DeleteFile` so game cleanup can never delete redirected files. |
| **`lipsyncothers` bundle payload (Kyouka Stage 1 census)** | Sampled `lipsyncothers_lipsync_*.unity3d` contain 3 objects: `AssetBundle`, `MonoScript`, and one `Elements.LipSyncOthersData` `MonoBehaviour` (embedded TypeTree, `recordList` with `voice_id`, `lines`, `time`, `is_enable`, `face`) — **not** an embedded `UnityEngine.TextMesh` asset. | Bundle swap works generically for `lipsyncothers` right now, AND opens an optional Phase 2 enhancement: patching `LipSyncOthersData` directly from `.lipsync.json`/`.txt` without maintaining 700+ repacked binary `.unity3d` files. |
| **Public XUAT API availability** | `XUnity.AutoTranslator.Plugin.Core` exposes `public static string AutoTranslatorSettings.DefaultRedirectedResourcePath`. Only `AutoTranslationPlugin._isInTranslatedMode` is private (cleanly readable via cached `FieldInfo`, compatible across XUAT `5.6.1.0` and `5.6.4`). | Zero compiler/publicizer hacks and zero `Assembly-CSharp.dll` compile-time dependency needed. |

---

## Engineering Critique, Recommendations & Alternatives

### 1. Hook Surface: Hardened `Cute.AssetManager` vs. `XUnity.ResourceRedirector`

| Aspect | Hardened `Cute.AssetManager` (Recommended Primary) | `XUnity.ResourceRedirector` (`AssetBundle.LoadFromFile*`) |
| :--- | :--- | :--- |
| **Identifier received** | Human-readable logical `_directory` + `_filename` / `_assetName` | Hashed `a/<sha1>` path (requires reverse-mapping) |
| **Coverage of loading paths** | Works for `LoadFromFile`, `LoadFromFileAsync`, `LoadFromMemory(File.ReadAllBytes(...))`, `CriFs`, and raw `LoadFileToBytes` | Misses `LoadFromMemory` (path is null) and raw file loads |
| **Unity 6 IL2CPP blast radius** | Tiny (4 cache-path methods + 1 `DeleteFile` guard), already live-proven on `0604B0A2` | High (`ResourceRedirection.Initialize()` patches 21 hooks including `Resources.Load` and `AssetBundle.LoadAsset_Internal`) |
| **Download / Delete safety** | Safe once `_isSaveForDownload`, `_isAssetNameOnly`, and `DeleteFile` are guarded | Inherently read-only |
| **CRC check (`crc != 0`)** | Cannot clear Unity `crc` alone | Can zero `crc` on redirected bundles |

**Recommendation:** Use **hardened `Cute.AssetManager` hooks** as the primary redirection surface, paired with an **opt-in, minimal 2-hook `UnityEngine.AssetBundle.LoadFromFile_Internal` / `LoadFromFileAsync_Internal` diagnostic & CRC-guard module** (NOT `XUnity.ResourceRedirector`'s 21 hooks).

### 2. `AssetsTools.NET` Rewrite Strategy (Criticisms & Fix)

1. **Native Win32/Win64 pass-through:** Read only the bundle directory + `SerializedFile` header/metadata (`AssetsTools.NET` without `classdata.tpk`). If `TargetPlatform` is `5` (`StandaloneWindows`) **or** `19` (`StandaloneWindows64`), return the original file path immediately — zero rewrite, zero disk I/O, zero risk to Unity 6 `0.0.0` `MonoBehaviour` bundles.
2. **Sidecar converted cache for legacy Android (`13`) / non-Windows bundles:** Rewrite `TargetPlatform = 5` with LZ4 compression into `BepInEx/cache/PrincessRedirector/` atomically (`*.tmp.<pid>.<tid>` -> `File.Move(overwrite: true)`), keyed by `(relativePath, fileLength, lastWriteTimeUtcTicks)`. Never mutate `RedirectedResources/` in place.
3. **Fail-safe recovery:** Any corrupt/truncated/unreadable bundle logs one rate-limited error and cleanly falls back to original game cache.
4. **In-memory header verdict cache:** Cache `(fullPath, fileLength, lastWriteTimeUtcTicks) -> (TargetPlatform, ResolvedPath)` in memory (`O(1)` stat check on repeat loads).

### 3. Zero `Assembly-CSharp.dll` Compile-Time Dependency

Use late-bound Harmony (`AccessTools.TypeByName` + exact parameter-type lookup) with cached `PropertyInfo`/`MethodInfo`/`FieldInfo` delegates initialized once at `Load()`, isolated into independent hook modules.

### 4. Strategic Critique on `lipsyncothers` Workflow (Short-Term vs. Long-Term)

- **Now (P0-C):** Generic `PrincessRedirector` unblocks `lipsyncothers_lipsync_*.unity3d` swaps immediately and replaces the closed-source legacy DLL across all 2,496 `storydata` bundles.
- **Later (Phase 2 — `PriconneTL.GameAdapter`):** Direct runtime patching of `Elements.LipSyncOthersData.recordList` from Kyouka `.lipsync.json`/`.txt` can eliminate maintaining 700+ binary `.unity3d` bundles.

---

## Proposed Changes (`priconne/sandbox`)

1. **`src/Priconne.Redirector.Core`** (Pure `.NET 6` core library: `AssetPathNormalizer`, `RedirectedResourceIndex`, `IBundlePlatformNormalizer` / `AssetsToolsBundleNormalizer`, `StoryCommandSanitizer`, `RedirectorHealthReport`, `AssetTraceFormatter`)
2. **`src/PrincessRedirector`** (BepInEx 6 IL2CPP plugin: `RedirectorConfig`, `DefensivePatchRunner`, `AutoTranslatorBridge`, `AssetManagerHooks`, `DeleteProtectionHooks`, `StorySanitizerHooks`, `StorySkipFontHooks`, opt-in `AssetBundleTraceHooks`, `Plugin`)
3. **`test/Priconne.Redirector.Tests` + `PrincessRedirector.sln`** (Standalone `.NET 6` build & lean xUnit verification)
