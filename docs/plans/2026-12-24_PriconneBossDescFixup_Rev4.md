# PriconneBossDescFixup Rev 4 — MasterDB 1:1 Upstream Capture & Unified Scrollable Text Box

- **Date:** 2026-12-24
- **Status:** Active Rev 4 live-verified on 6 monsters (`TakeOverVerified` alongside untouched `PriconneTLFixup.dll` `1.7.0`); `ShadowBulletSymbol` (`►`) and `ScrollBar.cs` polish built locally and pending final live check + commit on `priconne/sandbox`
- **Attribution:** Original monster-detail hooks and layout concept by **Dakari** (`PriconneTLFixup` `1.7.0`); standalone split, IL2CPP upstream capture redesign, stacked native XUAT rendering, and Mimi MasterDB integration by **Cornelia**
- **Supersedes:** [Rev 3 (`2026-12-23_PriconneBossDescFixup_Rev3.md`)](./2026-12-23_PriconneBossDescFixup_Rev3.md) and Rev 3.1

---

## 1. Problem Statement & Root-Cause Investigation

### 1.1 Why Native Game Rendering Fails for English Translations
Static metadata inspection of `Assembly-CSharp.dll` (`Elements.PartsDialogMonsterDetail`, `Elements.PartsMonsterDetailTextController`, `Elements.PartsMonsterDetailTextPlate`) paired with live IL2CPP observation (`Unity 6000.0.75f1`, `BepInEx 6.0.0`, `XUAT 5.6.1.0`) established two native defects:
1. **Destructive 22-character line chopping before UI binding:** `PartsDialogMonsterDetail.createDetailStringList` passes clean SQLite strings (`unit_enemy_data.comment`, `enemy_comment_override.comment`, boss `skill_data.description`, and Shadow playable `skill_data.description`) through `commentToLineStringList` / `noColorStringToLineStringList`, slicing lines >22 characters into separate plates prefixed with fullwidth space `\u3000` (e.g., `・敵全体に被クリダメアップ（飛行効果無視・必` + `\u3000中）`; a 122-char Shadow UB chopped into 6 fragments). XUAT then receives broken mid-word fragments that never match MasterDB and produce incoherent live MTL.
2. **Fixed single-line plate height & aggressive font shrinking:** Each `PartsMonsterDetailTextPlate(Clone)/TextPlate/DetailLabel` has `mWidth=520`, `mHeight=28`, `mFontSize=20`, `mSpacingY=3`, `mOverflow=ShrinkContent`, and `plateSizeList` fixed at `24px`. Translated English lines trigger `mScale=0.6..0.9`, shrinking unreadably and colliding vertically.

### 1.2 Why Dakari's Legacy Hook & Rev 3 Failed on Modern Bosses and Shadows
Both Dakari's `PriconneTLFixup.dll` (`1.7.0`) and `PriconneBossDescFixup` Rev 3 hooked `PartsMonsterDetailTextController.Initialize` — **downstream** of chopping and flattening:
- By the time `Initialize` runs, `comment` + `UB` + `Skill 1..4` (or `comment` + `""` + 3 playable Shadow skills) have been flattened into one `List<string>` of 14–38 chopped rows.
- Joining all rows into 1 string produces a synthetic mega-blob containing mid-word `\u3000` breaks that **never exists in `master.db`** (causing 100% cache misses on every modern multi-skill boss and dynamic Shadow).
- Rev 3's private XUAT reflection (`Bridge.cs`: `TextCache`, 6-arg `UntranslatedText`, `ComponentTranslationContext.Behaviour`, `allowRegex=false`) was brittle across XUAT versions and forced all-or-nothing fallbacks when 1 of 5 skills was untranslated.

---

## 2. Verified Ground Truth (MasterDB + IL2CPP Live Observation)

### 2.1 MasterDB Storage Shapes (`master_cdb_derived.db`)
SQLite inspection proved that Cygames stores monster descriptions in **three distinct shapes** — and Rev 4 mirrors them 1:1 without inventing artificial splits or merges:

| Monster Class | Verified Live Examples | Exact `master.db` Storage | Keys Sent to XUAT (Rev 4) |
| :--- | :--- | :--- | :--- |
| **Legacy / Single-Block Comment** | Dark Gargoyle (`303306`), Goblin Guard, Wild Gryphon (`302002`) | Entire lore + skills stored inside **1 `unit_enemy_data.comment`** cell (`skill_data.description` empty, `count=0`). Some legacy rows have Cygames-baked `\n\u3000`. | **1 exact key** (`unit_enemy_data.comment`, verbatim bytes & `\n`) |
| **Modern Multi-Skill Boss** | Sagittarius (`301803`, `401911407`), Wild Griffon (`Lv.200`) | 1 `unit_enemy_data.comment` (or `enemy_comment_override.comment`) + separate `skill_data.description` rows with `{0}` formatted to fullwidth `１..４`. | **1 + K exact keys** (`comment` + UB + Skill 1..N) |
| **Dynamic Playable-Skill Shadow** | Yui's Shadow (`600201` → `100201`), Mifuyu (Work Clothes) Shadow | Short `unit_enemy_data.comment` + playable `skill_data.description` rows (no leading `・` in SQLite). Game prepends synthetic `・` at runtime. | **1 + K exact keys** (`comment` + playable skills with synthetic `・` stripped) |

### 2.2 Critical IL2CPP Runtime Findings (Gate 1 Passive Observe, 24/24 Probes)
1. **`getBossSkillDescription` is inlined by IL2CPP:** Harmony attached cleanly to `PartsDialogMonsterDetail.getBossSkillDescription`, yet it **never fired** on Sagittarius (`301803`). Inside each non-empty `addBossSkillDescription(list, skillId, slotStr)`, the game invokes `noColorStringToLineStringList(line, isIndent)` **once per original DB line before 22-char wrapping** (with `{0}` already expanded to `１..４`). Joining direct wrapper inputs within one `addBossSkillDescription` call with `"\n"` and validating against the appended `BossSkillDescription.Lines` + `DispOrder` recovers the exact MasterDB entry 1:1.
2. **`createShadowSkillDescription` prepends synthetic `"・"`:** Calls `noColorStringToLineStringList(text, true)` once per playable skill with a single leading `"・"` prepended before wrapping. Stripping only that single leading `"・"` restores exact 1:1 parity with `0_MasterDB/Units/*.txt` and `Skills_Shared.txt`.
3. **Real LF (`\n`) & List Identity:** `commentToLineStringList` receives real LF (`\n`), not 2-char `\\n`. The exact same `Il2CppSystem.Collections.Generic.List<string>` pointer flows from `commentToLineStringList` → `createDetailStringList` → `PartsMonsterDetailTextController.Initialize`.
4. **Plate Ordering & Lifecycle:** On tagged bosses (Dark Gargoyle `303306`), `plateInfos` order is always `HEADER` (`34px`) → `ENEMY_TAG` (`40px`) → `HEADER` (`34px`) → terminal `TEXT` (`24px`), with zero plates after `TEXT`. Dialogs and plates are destroyed on close (`OnDestroy`), not pooled across monsters.
5. **Viewport-Wide Drag Collider:** `DragArea` already carries `UIDragScrollView` (wired to `curUIScrollView`) + `UnityEngine.BoxCollider` (`566x304`, matching `UIPanel.mClipRange`). Neither plates nor `DetailLabel` have colliders — Rev 4 adds zero colliders.
6. **Clean Prefab Baseline & `NONE` Text ID:** `bdl_partsmonsterdetailtextplate.unity3d` serializes `TextPlate/DetailLabel` with `strTextId="NONE"`, `Elements.eTextId.NONE = 1672466659`, `mPivot=Center`, `mWidth=520`, `mHeight=28`, `mFontSize=20`, `mSpacingY=3`, `mOverflow=ShrinkContent`, `mMaxLineCount=0`, `autoResizeBoxCollider=False`, `childCount=0`, and all 4 anchors `target=null`.

---

## 3. Rev 4 Architecture (Option 2B)

### 3.1 Single-DLL Module Layout (`src/PriconneBossDescFixup/`)
- **`Plugin.cs` & `Ownership.cs`:** Single deployable DLL (`PriconneBossDescFixup.dll`), zero compile-time `Assembly-CSharp` or physics module reference, zero extra Core DLL. Config `[General]`:
  - `Mode`: `Disabled` (default), `Observe` (passive read-only probe), `Standalone` (refuses if `PriconneTLFixup` present), `TakeOverVerified` (verifies exact Dakari `1.7.0` identity + SHA-256 `81935feb...` + owner `com.github.kevga.priconnetlfixup` + 4 exact patch methods before selective `Harmony.Unpatch`).
  - `TraceMonsterDetails`: boolean diagnostic logging.
  - `ShadowBulletSymbol`: configurable hanging-indent bullet for XUAT-ignored Shadow markers (default `►`, blank falls back to `►`).
- **`UpstreamCapture.cs`:** Scopes capture to observed `InitializeParam` / `initializeTrialBattle` → `createDetailStringList` invocations. Captures raw `comment`, joins `addBossSkillDescription` wrapper inputs with `"\n"` while preserving native emission order and ties, strips one proven synthetic `"・"` on `createShadowSkillDescription` entries, and leaves unobserved/ambiguous paths (`InitializeGuest`, `InitializeRoboLlama`, raid dialogs) safely native.
- **`Bindings.cs`:** Validates big-dialog hierarchy, controller, list pointer, and rows in `Initialize` Prefix; substitutes a 1-element list `{ E[0] }` so `L[0]` never receives a synthetic blob; validates terminal `TEXT` slot; handles `setAllPartsDisable`, role changes, destruction, and one guarded native recovery attempt on failure.
- **`Layout.cs`, `LayoutState.cs` & `ScrollBar.cs`:**
  - `Bridge.cs` and `Description.cs` are **deleted completely**.
  - `L[0]` is native `detailText`; `L[1..N-1]` are cloned under an **inactive staging parent** (`BossDetailStaging`), stripped of any unexpected components, renamed identically to `"DetailLabel"` (preserving `_02.resizer.txt` `ChangeFontSize(20)`, `UIFontPatch`, and `UnclampPatch` path matching), moved to `TextPlate`, assigned `E[i]`, and activated once.
  - Shadow bullets spawn as `"ShadowBullet"` siblings registered with public `AutoTranslator.Default.IgnoreTextComponent` (24-unit hanging indent).
  - `Layout.Reflow` enforces `ResizeHeight (3)` + `maxLineCount = 0`, stacks rows top-down with section gaps (`1.0x` line after comment, `0.75x` between boss skills, `0.25x` between consecutive Shadow bullets, `0.5x` bottom padding), sets `curUIWrapContent.cullContent = false`, updates `CustomUIScrollContent.SetVariableItemSize`, calls `InvalidateBounds()` + `UpdateScrollbars(true)`, clamps safely when not dragging, and restores native `curUIScrollBar` visibility on overflow.
- **`Observe.cs`:** Passive read-only diagnostic observer active only when `Mode = Observe` and `TraceMonsterDetails = true`.

### 3.2 Coexistence with Untouched `PriconneTLFixup.dll` (`1.7.0`)
In `Mode = TakeOverVerified`, `PriconneBossDescFixup.dll` selectively unpatches **only** Dakari's 4 monster-detail methods in memory without modifying `PriconneTLFixup.dll` on disk:
1. `Elements.PartsMonsterDetailTextController.Initialize` ← `SkillDescriptionPatch.Prefix`
2. `Elements.PartsMonsterDetailTextPlate.SetText` ← `MonsterDetailOverflowPatch.Postfix`
3. `Elements.PartsDialogMonsterDetail.InitializeParam` ← `MonsterDetailScrollContainerPatch.Postfix`
4. `Elements.PartsDialogMonsterDetail.OnDestroy` ← `MonsterDetailScrollContainerPatch2.Postfix`

All other patches in `PriconneTLFixup.dll` (`UIFontPatch`, `SkillPopupPatch`, `SkillBubblePatch`, `UnclampPatch`, `TranslationPreprocessorPatch`, `TLDisablePatch`, atlas loader) remain 100% intact.

---

## 4. Mimi & XUAT Integration Contract

1. **Zero custom XUAT hooks:** All entries flow through native `UILabel.set_text`, so `_AutoGeneratedTranslations.txt` captures clean 1:1 keys for live MTL, `0_MasterDB/*.txt` overrides MTL automatically on load, and `Alt+T` / `Alt+R` work natively across every stacked label.
2. **4 MasterDB sources cover 100% of Monster Details:**
   - `unit_enemy_data.comment` → `0_MasterDB/Enemies.txt`
   - `enemy_comment_override.comment` → `0_MasterDB/Enemies.txt`
   - Enemy `skill_data.description` (with `{0}` → `１..４`) → `0_MasterDB/Enemies.txt`
   - Playable `skill_data.description` → `0_MasterDB/Units/*.txt` & `0_MasterDB/Skills_Shared.txt`
3. **NGUI word-wrap typography rule:** Keep EN translations free of fullwidth JP punctuation (`【】`, `《》`, `・`) so NGUI uses word-boundary wrapping instead of CJK character-wrap, and preserve `\n` line breaks on EN RHS so multi-line boss blocks render line-by-line rather than collapsing into one paragraph.

---

## 5. Verification Status

- **Automated (`1635427`):** `dotnet build PriconneBossDescFixup.sln -c Release` (`0W/0E`), `dotnet test` (`12/12` PASS covering `LayoutState` and `Ownership`), single plugin DLL output verified.
- **Live Client Verified (`TakeOverVerified`, `NONE` baseline build `86,528 B`, SHA-256 `811490F1...`):**
  - Clean 4-hook takeover + intact Dakari `Weakness`/`Current HP`.
  - Exact 1:1 MasterDB capture & stacked rendering confirmed on Sagittarius (`301803`, 6 keys), Wild Griffon (`Lv.200`, 4 keys), Dark Gargoyle (`303306`, 1 key under `HEADER`/`ENEMY_TAG`/`HEADER`), Goblin Guard (1 key), Yui's Shadow (`600201`, 4 keys), and Mifuyu (Work Clothes) Shadow (4 keys), plus working vertical drag scroll.
- **Pending Live Verification & Final Commit (local build `91,648 B`, SHA-256 `1F669563...`):**
  - `ShadowBulletSymbol` (`►`) glyph check and `ScrollBar.cs` visible blue scrollbar + thumb tracking.
  - In-place `Alt+T` / `Alt+R` reflow, `Standalone` mode without Dakari, forced recovery path, and committing the local `NONE` + `ShadowBulletSymbol`/`ScrollBar` edits to `priconne/sandbox`.
