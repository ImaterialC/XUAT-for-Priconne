# Design Note: `PriconneBossDescFixup.dll` — Modular Split from `PriconneTLFixup.dll`

- **Date:** 2026-12-23
- **Target Repo / Branch:** `ImaterialC/XUAT-for-Priconne` (`priconne/sandbox`)
- **Upstream Mimi Reference:** `ImaterialC/A` `Mimi/Plans/2026-12-23_Boss_Description_Plugin_Split_And_Credits.md` (`27c3e96a`) & `Leave-it-to-Mimi` (`main` @ `4eb75262`)
- **Status:** `RECORDED — DESIGN NOTE (AWAITING IMPLEMENTATION PHASE)`

---

## 1. Rationale & Attribution Policy

- **Preserve Dakari's credit cleanly:** Keep `PriconneTLFixup.dll` intact as Dakari's original UI/skill-popup fixup lineage, while extracting monster/boss description handling (`SkillDescriptionPatch` + `MonsterDetailOverflowPatch`) into a dedicated standalone plugin: **`PriconneBossDescFixup.dll`**.
- **Explicit dual attribution:**
  - **Dakari:** Original Harmony hook targets (`Elements.PartsMonsterDetailTextController.Initialize`, `Elements.PartsMonsterDetailTextPlate.SetText`) and single-plate overflow layout concept.
  - **Cornelia:** Modular split, synchronous two-layer lookup, audit diagnostics, and `Leave-it-to-Mimi` (`0_MasterDB/Enemies.txt`) whole-block integration.
- **Independent auditability & rollback:** Separating the module allows testing, toggling, tracing, or rolling back boss-description behavior at any time without touching `SkillPopupPatch`, `SkillTextStorePatch`, `TextMesh` wrap, or color-code repair.

---

## 2. Target Architecture (Synchronous Two-Layer Lookup)

1. **Layer 1 — Whole-Block Literal Lookup (`0_MasterDB/Enemies.txt`):**
   - Assemble incoming monster-detail plates using `"\n"` into the canonical whole-block string (matching `unit_enemy_data.comment` and `enemy_comment_override.comment` in `master_cdb_derived.db`).
   - Query XUAT's in-memory dictionary synchronously (`O(1)`, zero regex, zero frame delay/flicker).
   - If matched, pass the translated whole block directly into the single-plate overflow layout.
2. **Layer 2 — Translate-Then-Join Fallback (`BossDesc.txt` / Legacy Manual Lines):**
   - If Layer 1 misses, resolve each individual plate synchronously via XUAT's in-memory cache first, then join the translated plates with `"\n"` into a single plate before applying overflow/scroll layout.
   - Preserves backwards compatibility with legacy line-by-line translations without requiring 85-capture `sr:` regexes (`MobsRegex.txt` / `ShadowRegex.txt`).
3. **Safety & Coexistence Guardrail (Running Side-by-Side with Legacy `PriconneTLFixup.dll`):**
   - While legacy `PriconneTLFixup.dll` (`1.7.0.0`) remains installed, both plugins target `PartsMonsterDetailTextController.Initialize` and `PartsMonsterDetailTextPlate.SetText`.
   - To prevent double-patching or hook-order collisions without binary-editing Dakari's DLL, `PriconneBossDescFixup.dll` should defensively detect and selectively unpatch/yield only `PriconneTLFixup`'s `SkillDescriptionPatch` and `MonsterDetailOverflowPatch` hooks on those two methods (leaving all other `PriconneTLFixup` hooks untouched), and log the exact coexistence status at startup.
4. **Built-In Auditability (Following `PrincessRedirector` v2.0.0 Standards):**
   - Late-bound Harmony (`AccessTools`), zero compile-time `Assembly-CSharp.dll` dependency.
   - `BepInEx/config/PriconneBossDescFixup.cfg`: `Enabled = true`, `TraceMonsterDetails = false` (opt-in tracer).
   - Structured `[PriconneBossDescFixup:<Module>]` console/log output: Startup Health Report (hook status + coexistence check with `PriconneTLFixup.dll`) and opt-in per-plate trace (`raw_plates`, `layer1_hit/miss`, `layer2_hits/misses`, `overflow_applied`).

---

## 3. Regex Retirement Gate

- Do **not** retire `MobsRegex.txt` or `ShadowRegex.txt` until:
  1. All pending `Enemies` entries (5,022 in `Leave-it-to-Mimi` @ `4eb75262`) are translated and exported to `0_MasterDB/Enemies.txt`.
  2. `PriconneBossDescFixup.dll` is verified in the live Priconne JP client against both modern Clan Battle bosses (`enemy_comment_override.comment`) and legacy `BossDesc.txt` entries.
