# PokéLog — Architecture Documentation

PokéLog is a Windows 11 WPF (`.NET 10`) desktop application for analyzing **Pokémon HeartGold** (`.sav` and DeSmuME `.dsv`) save files and tracking both **Official 100%** (5-Star Black Trainer Card) and **Absolute 100%** completion.

---

## 1. Project Structure

```text
PokeLog/
├── ARCHITECTURE.md               # Architecture, PKHeX isolation boundary, and rule engine spec
├── DESIGN_SYSTEM.md              # Dark-mode HeartGold color tokens, typography, and WPF-UI rules
├── App.xaml / App.xaml.cs        # WPF-UI Dark Theme bootstrap, shared styles & value converters
├── PokeLog.csproj                # net10.0-windows WPF project (PKHeX.Core, WPF-UI, CommunityToolkit.Mvvm)
├── Data/
│   └── heartgold.json            # Declarative completion manifest (copied to output directory)
├── Models/
│   ├── ManifestModels.cs         # GameManifest, CompletionTier, CategoryDefinition, ChecklistItem, CheckRule
│   ├── EvaluationResult.cs       # EvaluationResult, CategoryEvaluation, TierSummary, CompletionReport
│   └── SaveSnapshot.cs           # TrainerProfile, BadgeStatus, PokedexProgress, DexEntry, PartyMember
├── Services/
│   └── HeartGoldSaveService.cs   # ONLY save loader; wraps PKHeX.Core SaveUtil -> SAV4HGSS
├── Engine/
│   └── CompletionEvaluator.cs    # Evaluates heartgold.json rules against SAV4HGSS
├── ViewModels/
│   ├── MainViewModel.cs          # Active save state, Official vs. Absolute toggle, file open/drop, tabs
│   ├── OverviewViewModel.cs      # Overall completion ring, 5-Star Trainer Card breakdown, party, next milestones
│   ├── PokedexViewModel.cs       # Searchable, filterable, virtualized 493-entry Pokédex tracker
│   └── MilestonesViewModel.cs    # Grouped expandable sections (Badges, Bosses, Frontier, Pokéathlon, Collectibles)
├── Views/
│   ├── MainWindow.xaml(.cs)      # FluentWindow shell, Drag-and-Drop, Persistent Trainer Card Header, NavigationView
│   ├── OverviewPage.xaml(.cs)    # Overview dashboard view
│   ├── PokedexPage.xaml(.cs)     # Virtualized Pokédex list/grid view
│   └── MilestonesPage.xaml(.cs)  # Grouped CardExpander milestones view
├── Converters/
│   └── ValueConverters.cs        # Clean XAML binding converters (visibility, colors, percentages, badges)
└── Assets/
    └── AppIcon.ico               # Application window & taskbar icon
```

---

## 2. Strict `PKHeX.Core` Isolation Boundary

To keep the presentation layer cleanly testable, maintainable, and decoupled from save-format internals, **`PKHeX.Core` is strictly confined to `Services/` and `Engine/`**:

| Layer | Allowed Dependencies | Forbidden Dependencies |
|---|---|---|
| `Models/` | BCL (`System.*`, `System.Text.Json`) | `PKHeX.Core`, `Wpf.Ui`, WPF UI types |
| `Data/` | Pure JSON manifest | N/A |
| `Services/` | `PKHeX.Core`, `Models/`, `Engine/` | `ViewModels/`, `Views/`, WPF controls |
| `Engine/` | `PKHeX.Core`, `Models/` | `ViewModels/`, `Views/`, WPF controls |
| `ViewModels/` | `Models/`, `Services/` (via clean facade), `CommunityToolkit.Mvvm` | `PKHeX.Core` |
| `Views/` | `ViewModels/`, `Models/`, `Converters/`, `WPF-UI` | `PKHeX.Core` |

### Save Loading Pipeline

1. The user drags and drops a `.sav` / `.dsv` file onto `MainWindow` or selects one via the file picker (`OpenFileDialog`).
2. `MainViewModel` delegates the path to `HeartGoldSaveService.LoadSave(string filePath)`.
3. `HeartGoldSaveService` reads the file via `PKHeX.Core.SaveUtil.TryGetSaveFile(path, out SaveFile? sav)`:
   - `SaveUtil.TryGetSaveFile` transparently supports raw 512 KB `.sav` files as well as DeSmuME `.dsv` files (stripping the emulator footer automatically).
   - Verifies that `sav` is an instance of `SAV4HGSS`. Any non-HGSS save produces a user-friendly error message without crashing.
4. `HeartGoldSaveService` extracts an immutable `SaveSnapshot` (Trainer profile, 16 badges, 493 Pokédex entries with Johto/Mythical flags, active party summary with decrypted `PK4` data, and Pokéathlon/Frontier quick telemetry).
5. `CompletionEvaluator` loads `Data/heartgold.json` and evaluates every `ChecklistItem` against the `SAV4HGSS` instance, returning a `CompletionReport` containing `EvaluationResult` records for both `official_100` and `absolute_100`.
6. The `SAV4HGSS` instance is never exposed outside `Services/` and `Engine/`.

---

## 3. Verified `SAV4HGSS` API & Offset Mapping

Every `PKHeX.Core` property and save offset used by `HeartGoldSaveService` and `CompletionEvaluator` was verified directly against `PKHeX.Core` `26.12.2` metadata (`flags_hgss_en.txt`, `const_hgss_en.txt`, `SAV4HGSS`, `Pokeathlon4`, `Zukan4`, `PlayerBag4HGSS`, `ItemStorage4HGSS`, `PK4`) and PKHeX's `SAV_Misc4`:

- **Trainer & General Info:** `SAV4HGSS.OT`, `TID16`, `SID16`, `PlayTimeString`, `PlayedHours`, `PlayedMinutes`, `PlayedSeconds`, `Money`, `BP`, `Coin`, `Version`, `GameClear`, `NationalDex`, `RivalName`.
- **16 Gym Badges:**
  - **Johto (bits 0–7):** `SAV4.Badges` (`Zephyr`, `Hive`, `Plain`, `Fog`, `Storm`, `Mineral`, `Glacier`, `Rising`).
  - **Kanto (bits 0–7):** `SAV4HGSS.Badges16` (`Boulder`, `Cascade`, `Thunder`, `Rainbow`, `Soul`, `Marsh`, `Volcano`, `Earth`). Note: in `PKHeX.Core`, `Badges16` is the single-byte Kanto badge mask (`General[Trainer1 + 0x1F]`), NOT a combined 16-bit bitmask.
- **Event Flags & Works:** `SAV4.GetEventFlag(int flagNumber)` and `SAV4.GetWork(int index)`:
  - Trainer Card Star flags (from `flags_hgss_en.txt`): `2404` (Hall of Fame), `388` (Leaf Crown), `241` (Pokéathlon Records).
  - Red defeated: Event Work `253 == 1` (`const_hgss_en.txt`) / Event Flag `607` (`Red Disappeared`).
  - Legendaries & Roamers: Flags `278` (Ho-Oh), `279` (Lugia), `373` (Suicune), `364` (Articuno), `330` (Zapdos), `365` (Moltres), `363` (Mewtwo), `378` (Kyogre), `379` (Rayquaza), `781` (Pewter City Enigma Lati@s); Works `69 == 1` (Raikou), `70 == 1` (Entei), `71 == 1` (Roaming Latias).
  - 16 Gym Leader Dojo Rematches: Flags `693`–`708` (`flags_hgss_en.txt`).
- **Shiny Leaves & Leaf Crown (`PK4.ShinyLeaf`):**
  - Bits `0..4` (`0x1F`) represent the 5 Shiny Leaves; bit `5` (`0x20`) represents the Leaf Crown (`0x3F` = 5 leaves + Crown). Scanned across both `PartyData` and `BoxData`.
- **Pokédex (`SAV4HGSS.Dex` / `Zukan4`):**
  - `sav.GetCaught(species)` / `sav.GetSeen(species)` for species `#001`–`#493`.
  - Official National Dex excludes the 9 Mythicals (`#151` Mew, `#251` Celebi, `#385` Jirachi, `#386` Deoxys, `#489` Phione, `#490` Manaphy, `#491` Darkrai, `#492` Shaymin, `#493` Arceus) → `484` target.
  - Johto Dex contains all `256` HGSS regional entries (`#001`–`#251` plus `#424` Ambipom, `#463` Lickilicky, `#465` Tangrowth, `#469` Yanmega, `#473` Mamoswine); `254` excluding Mew & Celebi.
  - 28 Unown Forms: `sav.Dex.GetForms(201)` (entries `< 28`, excluding sentinel `Zukan4.FORM_NONE = 255`).
- **Battle Frontier (`SAV_Misc4` / `SAV4HGSS.General` & `GetWork`):**
  - Prints stored in Event Works `77`–`81` (`Tower=77`, `Factory=78`, `Hall=79`, `Castle=80`, `Arcade=81`) as `BattleFrontierPrintStatus4` (`>= 2` `FirstReceived` for Silver Print; `>= 4` `SecondReceived` for Gold Print).
  - Battle Tower Win Streaks (`u16` little-endian in `SAV4HGSS.General`): Singles Max Streak at `0x5264` (Current at `0x5266`), Doubles Max Streak at `0x5268` (Current at `0x526A`).
- **Pokéathlon (`SAV4HGSS.Pokeathlon` / `Pokeathlon4`):**
  - **Solidarity Room (10 trophies):** 5 courses (`PokeathlonStat4` 0..4), `GetCourseRecord(course).ScoreMax >= 420` awards 1 trophy, `>= 450` awards 2 trophies.
  - **Trust Room (10 trophies):** Count of species `1..493` with `(Medals.GetMedal(species) & 0x1F) == 0x1F` (Medalist Pokémon) compared against `[1, 2, 5, 10, 25, 50, 75, 100, 150, 200]`.
  - **Potential Room (10 trophies):** 10 individual events (`PokeathlonEvent4` 0..9) checked against mastery records (`GetBestScore` Athlete Points for `HurdleDash` & `RelayRun`; `GetEventSelf(evt).GetRecord(0).Record` ignoring `0xFFFF` sentinel for the other 8 events).
  - **Friendship Room (10 trophies):** `Pokeathlon4.CalculateFriendshipTrophyCount(sav.Pokeathlon.CalculateGlobalScore())` (thresholds `3000..4500`).
- **Bag Items (`SAV4HGSS.Inventory` / `PlayerBag4HGSS`):**
  - `InventoryType.TMHMs`: 92 TMs (`328`–`419`) and 8 HMs (`420`–`427`).
  - `InventoryType.KeyItems`: Key items verified against `ItemStorage4HGSS.Instance.GetItems(InventoryType.KeyItems)`.

---

## 4. Declarative Rule Engine (`Data/heartgold.json`)

All completion milestones, tiers, categories, and rules are defined declaratively in `Data/heartgold.json`—never hardcoded in XAML or ViewModels.

### Tiers
- **`official_100`**: The 5 Trainer Card Stars (Black Trainer Card), 16 Gym Badges (8 Johto + 8 Kanto), and defeating Red at Mt. Silver.
- **`absolute_100`**: Superset including all `official_100` items plus Full 493 Pokédex, 28 Unown Forms, all Legendaries & Roamers, all 10 Battle Frontier Prints (Silver & Gold), all 40 Pokéathlon Basement Trophies, 16 Gym Leader Dojo Rematches, E4 Rematch, 92 TMs + 8 HMs, Key Items, and 62 Commemorative Photos.

### Supported Rule Primitives

| Rule `type` | Purpose | Key Parameters |
|---|---|---|
| `event_flag` | Checks a single HGSS event flag | `flagId`, `expected` (default `true`) |
| `event_work` | Compares an HGSS 16-bit event work variable | `workId`, `op` (`eq`/`gte`/`lte`/`gt`/`lt`/`neq`), `value` |
| `badge` | Checks a specific badge bit or total badge count | `region` (`johto`/`kanto`/`all`), `bitIndex` or `target` |
| `pokedex_count` | Counts caught/seen species in a scoped dex | `scope` (`national_484`/`national_493`/`johto_254`/`johto_256`/`unown_forms`), `mode` (`caught`/`seen`), `target` |
| `pokedex_species` | Checks caught/seen status of a specific species | `speciesId`, `mode` (`caught`/`seen`) |
| `pokemon_scan` | Scans Party and/or PC Boxes (`PK4`) | `scope` (`party_and_boxes`/`party`/`boxes`), `predicate` (`leaf_crown`/`shiny_leaves_5`/`shiny_any`/`level_100`/`legend_ribbon`), `target` |
| `battle_frontier` | Reads Battle Tower streaks and Frontier Prints | `metric` (`tower_100_streak`/`tower_singles_streak`/`tower_doubles_streak`/`print_silver`/`print_gold`/`prints_total`), `facility`, `target` |
| `pokeathlon` | Reads `Pokeathlon4` records, medals, scores, trophies | `metric` (`records_10_beaten`/`solidarity_trophies`/`trust_trophies`/`potential_trophies`/`friendship_trophies`/`total_trophies`/`global_score`/`medalist_species`/`event_mastery`), `eventName`, `target` |
| `bag_item` | Checks owned items in a Bag pouch | `pouch` (`tmhms`/`key_items`/etc.), `itemId` or `itemIds` or `rangeStart`+`rangeEnd`, `target` |
| `composite` | Combines child rules logically | `operator` (`all_of`/`any_of`/`count_at_least`), `minCount`, `rules[]` |

### Graceful Handling of `"unverified": true` Entries

When a HeartGold milestone cannot be verified directly from `PKHeX.Core` metadata (currently **Elite Four Rematch** and **62 Commemorative Photos**), the manifest explicitly tags that item with `"unverified": true` and an `unverifiedReason` explanation rather than guessing offsets.

- `CompletionEvaluator` skips raw memory reads for unverified rules and returns an `EvaluationResult` with `IsUnverified = true`, `IsDone = false`, and `DisplayProgress = "Unverified"`.
- Tier percentages compute progress against **verified items** while displaying a transparent count of unverified items (e.g. `+2 unverified`) so completion metrics are never misleading or broken.
- The UI renders an amber/muted **Unverified** badge and explanatory note directly on those rows.
