# PriconneBossDescFixup

Standalone BepInEx 6 (IL2CPP) plugin that captures Princess Connect! Re:Dive Monster Detail descriptions **1:1 with MasterDB** before the game's 22-character line-chopping and renders them in a unified, dynamically sized, scrollable text box using native XUnity.AutoTranslator.

- **Attribution:** Original monster-detail hooks and layout concept by **Dakari** (`PriconneTLFixup` `1.7.0`); standalone split, Rev 4 MasterDB 1:1 upstream capture, stacked native XUAT layout, and Mimi integration by **Cornelia**.
- **Full Architecture & Investigation Spec:** [`docs/plans/2026-12-24_PriconneBossDescFixup_Rev4.md`](../../docs/plans/2026-12-24_PriconneBossDescFixup_Rev4.md)

## Build

```powershell
dotnet build src/PriconneBossDescFixup/PriconneBossDescFixup.csproj -c Release
dotnet test PriconneBossDescFixup.sln -c Release
```

Output is a single deployable DLL at `src/PriconneBossDescFixup/bin/Release/net6.0/PriconneBossDescFixup.dll` (zero compile-time `Assembly-CSharp.dll` or Unity physics references, no companion Core DLL).

## Configuration (`BepInEx/config/PriconneBossDescFixup.cfg`)

```ini
[General]
# Disabled | Observe | Standalone | TakeOverVerified (restart after changing)
Mode = TakeOverVerified

# Enable detailed boundary and layout tracing in BepInEx/LogOutput.log
TraceMonsterDetails = false

# Hanging-indent bullet rendered on XUAT-ignored Shadow skill markers (default: ►)
ShadowBulletSymbol = ►
```

### Coexistence Modes
- **`Disabled`** *(default)*: Inactive; zero patches installed.
- **`Observe`**: Passive read-only diagnostic mode (`TraceMonsterDetails = true` required); zero UI/text mutations and zero unpatching.
- **`TakeOverVerified`**: Verifies untouched `PriconneTLFixup.dll` (`1.7.0`, SHA-256 `81935febcf3682ac580504cbf95a96319a1420723c684f626115c1b3b53ff1c6`, owner `com.github.kevga.priconnetlfixup`), selectively unpatches **only** its 4 monster-detail hooks in memory, and leaves `UIFontPatch`, `SkillPopupPatch`, `SkillBubblePatch`, `UnclampPatch`, and atlas hooks intact. Refuses safely (`CONFLICT`) on any mismatch.
- **`Standalone`**: Refuses (`CONFLICT`) if `PriconneTLFixup.dll` is present; use only without Dakari's plugin.

## How MasterDB 1:1 Capture Works
- **Legacy 1-column comments** (e.g., Dark Gargoyle `303306`, Goblin Guard): 1 exact `unit_enemy_data.comment` key.
- **Modern multi-skill bosses** (e.g., Sagittarius `301803`, Wild Griffon): 1 `comment` key + separate `skill_data.description` keys (`{0}` → `１..４`) captured from `noColorStringToLineStringList` inside `addBossSkillDescription` (since IL2CPP inlines `getBossSkillDescription`).
- **Dynamic Shadows** (e.g., Yui's Shadow `600201`): 1 `comment` key + separate playable `skill_data.description` keys with the game-synthesized leading `"・"` stripped and drawn via an XUAT-ignored `"ShadowBullet"` label.
- **Native XUAT pipeline:** Every entry is assigned to an identically named `"DetailLabel"` `CustomUILabel` (`ResizeHeight`, `maxLineCount = 0`), keeping live MTL, `0_MasterDB` override precedence, `Alt+T`, `Alt+R`, and `_02.resizer.txt` (`ChangeFontSize(20)`) 100% native.
