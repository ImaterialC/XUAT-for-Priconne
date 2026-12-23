# Draft Implementation Plan: `PriconneBossDescFixup.dll` (Modular Monster/Boss Description Plugin)

- **Date:** 2026-12-23
- **Author:** Lead Web AI (Draft Rev 1 — open for Senior/Smart Agent audit, critique, pushback, and refinement)
- **Target Repo / Branch:** `ImaterialC/XUAT-for-Priconne` (`priconne/sandbox` @ `48723949e29d46feec4b091a5065844cccc3a7c0`)
- **Reference Distribution Repo:** `ImaterialC/PriconneRe-TL` (`master` @ `eb4bb995cbf5ae314c75ee1a4f34a37c4d01f3b6`)
- **Upstream Design Note:** `docs/plans/2026-12-23_PriconneBossDescFixup_Split_Design.md`
- **Status:** `DRAFT REV 1 — AWAITING SMART AGENT AUDIT & REFINEMENT (PLAN MODE)`

---

## 1. Goal & Planning Assumption

Design and build a standalone, open-source BepInEx 6 IL2CPP (`.NET 6`) plugin **`PriconneBossDescFixup.dll`** inside `ImaterialC/XUAT-for-Priconne` (`priconne/sandbox`) that extracts and modernizes monster/boss description handling out of Dakari's closed-source `PriconneTLFixup.dll` (`1.7.0.0`).

**Locked Planning Assumption:**
- **`MobsRegex.txt` and `ShadowRegex.txt` WILL be retired.** `PriconneBossDescFixup.dll` must be designed as the clean, regex-free runtime replacement so monster/boss descriptions render accurately without 85-capture `sr:` splitter regexes and without risking false-positive captures on ordinary unit text.

**Attribution & Modularity Mandate:**
- Preserve Dakari's credit cleanly by leaving `PriconneTLFixup.dll` untouched for its other UI/skill-popup fixes while isolating monster-detail hooks in `PriconneBossDescFixup.dll` with explicit dual attribution (**Dakari**: original hook targets & single-plate overflow layout lineage; **Cornelia**: modular split, synchronous two-layer lookup, audit diagnostics, and `Leave-it-to-Mimi` whole-block alignment).

---

## 2. Verified Facts vs. Items Requiring Local Verification Before Coding

### VERIFIED (from repo/prior audits)
1. **Legacy hooks in `PriconneTLFixup.dll` (`1.7.0.0`):** Per `ImaterialC/PriconneRe-TL/src/BepInEx/plugins/README_PLUGINS_RUNTIME.md`:
   - `SkillDescriptionPatch.Prefix` -> `Elements.PartsMonsterDetailTextController.Initialize`: joins list items with `"\n"` into a single-element list (monster-detail text only, not unit skills).
   - `MonsterDetailOverflowPatch.Postfix` -> `Elements.PartsMonsterDetailTextPlate.SetText`: adjusts monster-detail label overflow/layout.
2. **Database payload shape (`master_cdb_derived.db`):** Both `unit_enemy_data.comment` (up to 1,148 chars) and `enemy_comment_override.comment` (up to 622 chars, including monthly Clan Battle bosses) store the entire monster description (lore + `【特殊効果】`/`【ユニオンバースト】`/`【スキル１】` + `・` bullets) as **one single `\n`-separated block**.
3. **XUAT public synchronous translation API (`XUnity.AutoTranslator.Plugin.Core`):** `ITranslator` (`AutoTranslator.Default` / `AutoTranslationPlugin`) exposes:
   - `bool TryTranslate(string untranslatedText, out string translatedText)`
   - `bool TryTranslate(string untranslatedText, int scope, out string translatedText)`
4. **Sandbox conventions (`PrincessRedirector` v2.0.0 @ `9c83055a`):**
   - Pure `.NET 6` core library (`src/Priconne.*.Core/`) decoupled from BepInEx/IL2CPP/Unity for fast `dotnet test` (xUnit).
   - Late-bound Harmony (`AccessTools.TypeByName` + exact parameter-type resolution), zero compile-time `Assembly-CSharp.dll` dependency, zero `System.Windows.Forms`.
   - Defensive per-module Harmony registration (`OK` / `DISABLED` / `MISSING_TYPE` / `SIGNATURE_MISMATCH` / `PATCH_FAILED`) + structured `[<Plugin>:<Module>]` console/log attribution.

### UNVERIFIED (Smart Agent MUST inspect locally during Plan audit)
1. **Exact IL of `SkillDescriptionPatch.Prefix` and `MonsterDetailOverflowPatch.Postfix` in `PriconneRe-TL/src/BepInEx/plugins/PriconneTLFixup.dll`:**
   - Exact Harmony ID / plugin GUID of `PriconneTLFixup.dll` (needed for safe selective unpatch/coexistence).
   - Exact parameter list & generic type (`Il2CppSystem.Collections.Generic.List<string>` vs `string[]` vs custom struct) of `Elements.PartsMonsterDetailTextController.Initialize` in `PriconneRe-TL/src/BepInEx/interop/Assembly-CSharp.dll`.
   - Exact layout/overflow operations performed by `MonsterDetailOverflowPatch.Postfix` on `Elements.PartsMonsterDetailTextPlate.SetText` (which `UILabel` field(s), `overflowMethod`, `width`/`height`, `fontSize`, `maxLineCount`, `spacingY`, or parent scroll-container/box-collider resize calls are actually used).
2. **Exact XUAT `TryTranslate` & `Alt+T` / `TranslationToggle` interaction:**
   - Whether `AutoTranslator.Default.TryTranslate(text, out translated)` queries literal + regex caches synchronously without triggering async MTL network requests, and how it behaves when XUAT is toggled off (`_isInTranslatedMode == false` or `PriconneTLFixup`'s `TranslationToggle`).
   - Whether passing already-translated English text into `PartsMonsterDetailTextPlate.SetText` causes XUAT's `NGUIHooks` (`UILabel`) to re-process or dump it, or whether XUAT cleanly ignores English/already-translated text.
   - How `PriconneRe-TL/src/BepInEx/Translation/en/Text/0_MasterDB/Enemies.txt` and `BossDesc.txt` format newlines (`\n` vs `\r\n`, escaped `\\n`, leading/trailing whitespace, `【物理】` prefix) compared to the exact strings entering `PartsMonsterDetailTextController.Initialize`.

---

## 3. Proposed Architecture

### 3.1 Project Layout (in `ImaterialC/XUAT-for-Priconne`, branch `priconne/sandbox`)

Follow the proven 3-project pattern from `PrincessRedirector.sln` (either adding to a shared `PriconnePlugins.sln` or a standalone `PriconneBossDescFixup.sln` — Smart Agent to recommend cleanest option):

1. **`src/Priconne.BossDesc.Core/`** (`net6.0`, nullable enabled, zero BepInEx/IL2CPP/Unity dependencies):
   - `MonsterDetailAssembler.cs` — Pure, deterministic synchronous two-layer resolution engine.
   - `MonsterPlateResult.cs` — Immutable result record (`ResolutionKind`: `Layer1WholeBlock`, `Layer2PerPlate`, `PartialPerPlate`, `PassThroughUntranslated`, `BypassedDisabled`, plus joined output and per-plate hit/miss metadata).
   - `Diagnostics/BossDescLogFormatter.cs` — Canonical `[PriconneBossDescFixup:<Module>]` formatting (`action`, `cause`, `plates`, `layer`, truncated safe text previews).
   - `Diagnostics/BossDescHealthReport.cs` — Per-module Startup Health Report (`OK`, `DISABLED`, `MISSING_TYPE`, `SIGNATURE_MISMATCH`, `PATCH_FAILED`, `COEXISTENCE_UNPATCHED`, `COEXISTENCE_SKIPPED`).
2. **`src/PriconneBossDescFixup/`** (`net6.0`, `AssemblyName = PriconneBossDescFixup`, zero `Assembly-CSharp.dll` compile-time ref):
   - `Plugin.cs` — `[BepInPlugin("PriconneBossDescFixup", "PriconneBossDescFixup", "1.0.0")]` with `[BepInDependency("<PriconneTLFixup_GUID>", BepInDependency.DependencyFlags.SoftDependency)]` (GUID to be verified from IL) so load order is deterministic.
   - `Configuration/BossDescConfig.cs` — `BepInEx/config/PriconneBossDescFixup.cfg`:
     - `[General] Enabled = true`
     - `[Lookup] EnableWholeBlockLayer = true`, `EnablePerPlateFallbackLayer = true`, `EnableOverflowLayout = true`
     - `[Coexistence] UnpatchLegacyPriconneTLFixupMonsterHooks = true`
     - `[Diagnostics] TraceMonsterDetails = false`, `TraceMaxCharsPerPlate = 80`
   - `Diagnostics/BossDescLog.cs` — `ManualLogSource` wrapper enforcing `[PriconneBossDescFixup:<Module>]` tags and rate-limited `WarnOnce`/`ErrorOnce`.
   - `Hooks/DefensivePatchRunner.cs` — Isolated per-module Harmony registration (no fake success logs).
   - `Hooks/AutoTranslatorBridge.cs` — Late-bound bridge to `XUnity.AutoTranslator.Plugin.Core`:
     - Checks `_isInTranslatedMode` (so `Alt+T` toggle cleanly bypasses translation and lets the game display original JP).
     - Invokes synchronous `ITranslator.TryTranslate(string, out string)` via cached delegate/MethodInfo without blocking or triggering async waits.
   - `Hooks/LegacyCoexistenceGuard.cs` — Inspects `Harmony.GetPatchInfo(...)` on `PartsMonsterDetailTextController.Initialize` and `PartsMonsterDetailTextPlate.SetText`. If legacy `PriconneTLFixup` patches (`SkillDescriptionPatch` / `MonsterDetailOverflowPatch`) are present, selectively unpatches ONLY those two patches from those two methods (never touching `SkillPopupPatch`, `SkillBubblePatch`, `TextMeshWordWrapPatch`, `TranslationPreprocessorPatch`, or `TLDisablePatch`) and logs exact status in Startup Health Report.
   - `Hooks/MonsterDetailControllerHooks.cs` — Late-bound Harmony prefix on `Elements.PartsMonsterDetailTextController.Initialize`:
     - Reads the incoming plate list, delegates to `MonsterDetailAssembler.Assemble(...)`, and replaces the list with the single assembled item (preserving empty/null list safety).
   - `Hooks/MonsterDetailOverflowHooks.cs` — Late-bound Harmony postfix on `Elements.PartsMonsterDetailTextPlate.SetText`:
     - Applies verified NGUI `UILabel` overflow/layout adjustments (exact fields/values to be confirmed from `PriconneTLFixup.dll` IL) with Unity native-null guards.
3. **`test/Priconne.BossDesc.Tests/`** (`net6.0`, xUnit — lean, high-signal suite ~15–20 cases):
   - `MonsterDetailAssemblerTests.cs` (Layer 1 whole-block hit, Layer 2 full per-plate hit, Layer 2 partial hit preserving untranslated plates, total miss pass-through, empty/null/single-plate edge cases, newline normalization & preservation of `【...】` / `・` structure).
   - `DiagnosticsFormattingTests.cs` (Startup Health Report + `[PriconneBossDescFixup:<Module>]` trace formatting & truncation).

---

## 4. Core Resolution Algorithm (`MonsterDetailAssembler`)

Given input plates `IReadOnlyList<string> plates` and synchronous lookup delegate `Func<string, (bool Hit, string Translated)> tryTranslate`:

1. **Guards:**
   - If `!enabled` or `!translationActive` or `plates == null` or `plates.Count == 0`: return `Bypassed` (do not mutate list).
2. **Layer 1 — Whole-Block Literal Lookup (`0_MasterDB/Enemies.txt`):**
   - Build `joinedRaw = string.Join("\n", plates)` (verify against real DB/game plates whether any plate already has trailing `\n` or `\r\n` that needs normalization before join).
   - If `EnableWholeBlockLayer` and `tryTranslate(joinedRaw)` hits with non-empty `translatedWhole`:
     - Return single-item result `[translatedWhole]` with `ResolutionKind.Layer1WholeBlock`.
3. **Layer 2 — Synchronous Translate-Then-Join Fallback (`BossDesc.txt` / Legacy):**
   - If `EnablePerPlateFallbackLayer`:
     - For each `plate` in `plates`:
       - If `string.IsNullOrWhiteSpace(plate)`: keep as-is.
       - Else call `tryTranslate(plate)`: if hit, use translated plate; if miss, keep original `plate` (and record per-plate miss for opt-in tracer).
     - Join resulting plates with `"\n"` into a single string `joinedTranslated`.
     - If at least one plate matched: return `[joinedTranslated]` with `Layer2PerPlate` (all matched) or `PartialPerPlate` (some matched).
4. **Total Miss Pass-Through:**
   - If neither Layer 1 nor Layer 2 matched any plate:
     - Still join `plates` with `"\n"` into `[joinedRaw]` (matching Dakari's single-plate scroll layout contract so untranslated/MTL fallback text still doesn't overlap plates!), and return `PassThroughUntranslated`.

---

## 5. Open Design Questions for Smart Agent Audit

Please critically evaluate and verify these points (push back if a cleaner design exists):

1. **Coexistence timing (`PriconneTLFixup.dll` load order):** If `PriconneTLFixup.dll` loads *after* `PriconneBossDescFixup.dll` (e.g., if its GUID differs or soft-dependency doesn't cover a custom fork), a one-time `Unpatch` inside `Plugin.Load()` could run too early. Should we verify `PriconneTLFixup`'s exact BepInEx GUID for `[BepInDependency]` AND/OR also guard lazily on first `Initialize` call (or Harmony priority)?
2. **Exact `PartsMonsterDetailTextController.Initialize` & `PartsMonsterDetailTextPlate.SetText` behavior:** Does `PriconneTLFixup.dll` also handle `Alt+T` toggle, color-tag repair, or `UIScrollView` / `BoxCollider` repositioning on `PartsMonsterDetailTextPlate.SetText`? Verify directly from IL so we don't miss a subtle layout detail.
3. **XUAT re-translation / dump side effects:** When Layer 1 or Layer 2 writes already-translated English text into the plate list before `PartsMonsterDetailTextPlate.SetText` sets `UILabel.text`, does XUAT's NGUI hook attempt to translate/dump the English text or skip it because it's non-Japanese? And what happens if a partial Layer 2 result mixes English + Japanese lines in one label?
4. **Newline & delimiter parity with `0_MasterDB/Enemies.txt`:** Verify whether `PartsMonsterDetailTextController.Initialize` receives plates that already match `unit_enemy_data.comment` / `enemy_comment_override.comment` verbatim when joined with `"\n"`, or whether the game inserts extra header plates (e.g., `【物理】`) that would prevent Layer 1 from matching `0_MasterDB/Enemies.txt` unless stripped/split cleanly!
5. **Solution structure:** Standalone `PriconneBossDescFixup.sln` vs unified `PriconnePlugins.sln` alongside `PrincessRedirector`?

---

## 6. Verification Plan (Target)

### Automated Verification
- `dotnet build` (`Release`, `0 Warning(s), 0 Error(s)`).
- `dotnet test` (lean xUnit suite covering Layer 1, Layer 2, partial/miss fallback, coexistence guard logic, and diagnostics).

### Manual Live Client Verification (with `MobsRegex.txt` & `ShadowRegex.txt` disabled/retired)
1. **Startup Health Report:** Confirm `[PriconneBossDescFixup:Startup]` shows `OK` on both hooks and `COEXISTENCE_UNPATCHED` for legacy `PriconneTLFixup` monster hooks while all other `PriconneTLFixup` hooks (`SkillPopupPatch`, `SkillBubblePatch`, etc.) remain active.
2. **Modern Clan Battle Boss (`0_MasterDB/Enemies.txt`):** Open a boss detail panel with `TraceMonsterDetails = true`; confirm `Layer1WholeBlock` hit (`O(1)`), clean single-plate scrolling, zero overflow/clipping, zero JP flicker.
3. **Legacy Boss (`BossDesc.txt`):** Open an older monster/boss panel; confirm `Layer2PerPlate` hit and clean layout without `MobsRegex.txt` / `ShadowRegex.txt`.
4. **Toggle & Untranslated Resilience:** Verify `Alt+T` restores Japanese cleanly and an untranslated boss falls through safely without overlap or errors.
