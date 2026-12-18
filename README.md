<p align="center">
  <img src="PokeLog/Assets/Logo.png" alt="PokéLog" width="128" />
</p>

<h1 align="center">PokéLog</h1>

<p align="center">
  Pokémon Gen I–VI save file checker &amp; 100% completion tracker for Windows 11 and Android.
</p>

<p align="center">
  <a href="https://github.com/andreixmanu/pokelog/actions/workflows/ci.yml"><img src="https://github.com/andreixmanu/pokelog/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <a href="https://github.com/andreixmanu/pokelog/releases"><img src="https://img.shields.io/github/v/release/andreixmanu/pokelog?color=F5B041" alt="Release" /></a>
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET-10.0-512BD4" alt=".NET 10" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-F5B041.svg" alt="MIT License" /></a>
</p>

**PokéLog** inspects raw `.sav` (GB/GBC 32 KB / GBA 128 KB / NDS 512 KB), DeSmuME `.dsv`, and decrypted 3DS `main` saves read-only across **22 Generation I–VI mainline games** to track both **Official 100%** (Gold / 4-Star / 5-Star / 5-Rank Trainer Card) and **Absolute 100%** mastery progress. Download the standalone Windows `.exe` from [GitHub Releases](https://github.com/andreixmanu/pokelog/releases) or build from source below.

Built on `.NET 10`, [PKHeX.Core](https://github.com/kwsch/PKHeX), [WPF-UI](https://github.com/lepoco/wpfui), and [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), PokéLog auto-detects the game version and evaluates every completion goal through declarative JSON manifests under [`PokeLog.Core/Data/`](PokeLog.Core/Data/).

<p align="center">
  <img src="docs/screenshots/overview-heartgold.png" alt="PokéLog — Pokémon HeartGold Overview" width="100%" />
</p>

---

## Screenshots

<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/profile-dashboard.png" alt="Multi-Save Profile Dashboard" width="100%" />
      <p align="center"><sub><b>Multi-Save Profiles</b> — Named profiles, Global Completion % ring, Living Dex summary &amp; per-game cards with quick Open / Refresh / Replace</sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/living-dex.png" alt="Global Living Dex with Details Drawer" width="100%" />
      <p align="center"><sub><b>Global Living Dex (#001–#721)</b> — Cross-save Caught / Stored / Seen / Missing tracking with clickable Species Details drawer</sub></p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/pokedex.png" alt="Pokédex Grid" width="100%" />
      <p align="center"><sub><b>Pokédex Grid</b> — Caught (gold + Poké Ball), Seen Only (blue + Eye), and Missing cards with Icons/Battle &amp; Shiny toggles</sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/milestones.png" alt="Absolute 100% Milestones" width="100%" />
      <p align="center"><sub><b>Milestones</b> — Expandable Official &amp; Absolute 100% checklists with badge &amp; Legendary sprites</sub></p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/overview-emerald.png" alt="Pokémon Emerald Overview" width="100%" />
      <p align="center"><sub><b>Gen III Support (Emerald)</b> — 4-Star Gold Card, 8 Hoenn badges, Frontier Symbols &amp; Lilycove Paintings</sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/landing.png" alt="Landing Drop Zone" width="100%" />
      <p align="center"><sub><b>Landing Screen</b> — Read-only drag-and-drop for GB/GBA/NDS <code>.sav</code>, DeSmuME <code>.dsv</code>, and 3DS <code>main</code> saves</sub></p>
    </td>
  </tr>
</table>

---

## What's New

- **Generation VI — Pokémon X & Y (`SAV6XY`) Support:** Full 3DS `main` save support with Gold Trainer Card (3 upgrades: Hall of Fame, 454 Kalos Pokédex, Battle Maison 50-Win Super Streak), all 8 Kalos Gym Badges, Looker Bureau Epilogue, Kalos-Born Gold Crowns, National Dex 705/721 (Oval & Shiny Charms), 18 regional Vivillon patterns, all 5 Battle Maison Trophies + 100/200-win streaks, Battle Chateau Grand Duke/Duchess, all 28 XY Mega Stones (Bag + held items), Lumiose Style 255, 4 Fine Dining Restaurants, 5 Roller Skate Tricks, 30 Super Training Regimens, 17 Lv. 3 O-Powers, 100 TMs + 5 HMs, and `#650`–`#721` sprites!
- **Multi-Save Profiles & Global Completion %:** Create and switch between named profiles (stored locally under `%LocalAppData%\PokeLog\profiles\`), keep one save per game per profile, update/overwrite a game save with one click as you keep playing (or refresh straight from its original file path), and track an overall completion percentage across all saves in each profile.
- **Global Living Dex (`#001`–`#721`):** Aggregates Caught, Stored (Party/PC), Seen Only, and Missing Pokémon across every save in the active profile. Click any species tile to open the **Details** drawer showing which game saves own, caught, or saw that Pokémon (including Party/Box location, level, nickname, and Shiny status).
- **Generation I–V Full Coverage:** Covers Red, Blue, Yellow (`SAV1`), Gold, Silver, Crystal (`SAV2`), Ruby, Sapphire, Emerald, FireRed, LeafGreen (`SAV3`), Diamond, Pearl, Platinum, HeartGold, SoulSilver (`SAV4`), and Black, White, Black 2, White 2 (`SAV5`) with paired-version detection and declarative manifests.
- **Official Game Logos, Milestone Item Icons & Pokérus Badges:** Official transparent Gen I–VI game logos on the landing screen and Trainer Card header, pixel-art item icons across all milestone categories, and Pokérus infected/cured indicators on Active Party cards.
- **Clearer Pokédex Status Contrast:** Pokédex tiles distinguish **Caught** (gold highlight + Poké Ball), **Seen Only** (cool-blue highlight + eye icon), and **Missing** (dimmed silhouette) at a glance.
- **Standalone Windows Executable:** Releases ship directly as a single-file `PokeLog.exe` with no installer required.

---

## Supported Games

| Generation | Games | Official 100% | Absolute 100% Highlights |
|---|---|---|---|
| **Gen I (Kanto)** | **Red**, **Blue**, **Yellow** | Hall of Fame, 8 Kanto Badges, Pokédex Diploma (150/151), Mewtwo | 151 Kanto Dex, Legendary Birds, Fighting Dojo, Lapras/Eevee/Fossil gifts, Pikachu Friendship 255 & Pikachu's Beach (Yellow), 5 HMs, Key Items |
| **Gen II (Johto & Kanto)** | **Gold**, **Silver**, **Crystal** | Hall of Fame, 16 Johto & Kanto Badges, Red at Mt. Silver, Pokédex Diploma (250/251) | 251 Dex, 26 Unown, Ho-Oh/Lugia/Legendary Beasts, Ruins of Alph Puzzles, GS Ball Celebi, Odd Egg & Blue Card (Crystal), 50 TMs + 7 HMs |
| **Gen III (Hoenn)** | **Ruby**, **Sapphire**, **Emerald** | 4-Star Gold Card, 8 Hoenn Badges (+ Steven in Emerald) | 386 National Dex, 14 Frontier Symbols (Emerald) / 100-Win Gold Shield, 20 Contest Ribbons, Trainer Hill, Trick House, TMs/HMs, Berries |
| **Gen III (Kanto)** | **FireRed**, **LeafGreen** | 4-Star Gold Card, 8 Kanto Badges, Sevii Network Machine | 386 National Dex, 28 Unown, League Rematch, 4-Island Stickers (200 HoF / 300 Eggs / 100 Link), 50 TMs + 7 HMs, Key Tools |
| **Gen IV (Sinnoh)** | **Diamond**, **Pearl**, **Platinum** | 5-Star Black Card, 8 Sinnoh Badges, Stark Mountain | 493 National Dex, 28 Unown, 10 Frontier Prints & 20 Villa Furniture (Platinum), 5 Master Super Contests, 25 Pokétch Apps, Ribbon Syndicate, 16 Plates |
| **Gen IV (Johto)** | **HeartGold**, **SoulSilver** | 5-Star Black Card, 16 Johto & Kanto Badges, Red at Mt. Silver | 493 National Dex, 28 Unown, 10 Frontier Prints, 40 Pokéathlon Trophies, 16 Gym Leader Dojo Rematches, 92 TMs + 8 HMs |
| **Gen V (Unova)** | **Black**, **White** | 5-Rank White/Black Card (Story Clear, 636 Dex, 100 Musical Props, Entree Lv. 30/30, 49 Subway Wins), 8 Unova Badges | 649 National Dex, 8 Seasonal Deerling/Sawsbuck Forms, All 3 Super Subway Lines + 105/203 Streaks, Abyssal Ruins Relic Crown, 95 TMs + 6 HMs |
| **Gen V (Unova Sequels)** | **Black 2**, **White 2** | 5-Rank Black/White Card (HoF, 636 Dex, 40 Pokéstar Movies, PWT Champions, Entree Lv. 30/30), 8 Unova Badges | 649 National Dex, 297 New Unova Dex (Oval & Shiny Charms), 255 Medal Rally, Black Tower / White Treehollow Area 10, All PWT Brackets, Join Avenue Rank 100, Unova Link Keys, 95 TMs + 6 HMs |
| **Gen VI (Kalos)** | **X**, **Y** | Gold Trainer Card (Hall of Fame, 454 Kalos Dex, 50-Win Super Maison Streak), 8 Kalos Badges, Looker Bureau Epilogue | 705/721 National Dex (Oval & Shiny Charms), Kalos-Born Gold Crowns, 18 Vivillon Patterns, All 5 Maison Trophies + 100/200 Streaks, Battle Chateau Grand Duke/Duchess, 28 Mega Stones, Style 255, 4 Restaurants, 5 Skate Tricks, 30 Super Training Regimens, 17 Lv. 3 O-Powers, 100 TMs + 5 HMs |

---

## Features

- **Multi-Save Profiles & Global Completion %:** Organize saves into named profiles (one save per game per profile), jump between games without re-dropping files, overwrite/refresh saves as you keep playing, and view an aggregate completion percentage per profile across Official 100% and Absolute 100% modes.
- **Global Living Dex (`#001`–`#721`):** Cross-game Pokédex across all saves in the active profile with Caught / Stored / Seen Only / Missing counters, Gen I–VI filters, and a clickable **Details** drawer listing every game save and Party/PC Box specimen for that species.
- **Drag-and-Drop Multi-Game Inspection:** Drop GB/GBC `.sav` (32 KB), GBA `.sav` (128 KB), NDS `.sav` (512 KB), DeSmuME `.dsv`, or decrypted 3DS `main` files anywhere in the window (or use the file picker). Version is auto-detected—and original saves are never modified.
- **Persistent Trainer Card Header:** Displays the active game's official logo, Trainer Name, Trainer ID, Playtime, Money, all 8 or 16 regional Gym Badge sprites (Kanto, Johto, Hoenn, Sinnoh, Unova, Kalos), 3/4/5 Trainer Card Stars/Ranks, and an instant **Official 100% ↔ Absolute 100%** mode toggle.
- **Adaptive Overview Dashboard:** Completion ring, 3/4/5-Star Trainer Card progress strip, Active Party showcase with battle sprites (including Shiny, Pokérus infected/cured, and Shiny Leaf/Crown icons), game-specific telemetry tiles, and the 5 next closest milestones.
- **Virtualized 151 / 251 / 386 / 493 / 649 / 721 Pokédex:** Sprite-first grid with clear Caught / Seen Only / Missing contrast, instant search by name, Dex number, or type, adaptive Regional & National filter pills, and **Icons / Battle** + **Shiny** sprite toggles.
- **Data-Driven Milestones:** Expandable category cards with Gym Badge, Legendary battle, and item sprites driven purely by JSON manifests.
- **Honest Unverified Handling:** Any milestone whose save flag/offset cannot be verified directly from `PKHeX.Core` metadata is tagged `"unverified": true` and surfaced cleanly with an `UNVERIFIED` badge instead of guessing offsets.

---

## Architecture

`PKHeX.Core` is strictly isolated inside `PokeLog/Services/` and `PokeLog/Engine/` (enforced in CI). The WPF UI, ViewModels, and domain models interact exclusively with PokéLog's clean types.

```text
pokelog/
├── .github/workflows/            # Windows CI (build, xUnit tests, isolation check) & Release packaging
├── docs/screenshots/             # Application screenshots
├── PokeLog.sln                   # Solution file
├── PokeLog/
│   ├── ARCHITECTURE.md           # Save offset mapping, PKHeX boundary, and rule engine specification
│   ├── DESIGN_SYSTEM.md          # Dark-mode tokens, typography, and WPF-UI conventions
│   ├── Data/*.json               # Declarative completion manifests for all 20 Gen I–V games
│   ├── Models/                   # ManifestModels, EvaluationResult, SaveSnapshot, ProfileModels, LivingDexModels
│   ├── Services/                 # PokemonSaveService, ProfileService, LivingDexService
│   ├── Engine/                   # CompletionEvaluator (28 declarative rule primitives)
│   ├── ViewModels/               # Main, Profile, LivingDex, Overview, Pokedex, Milestones (CommunityToolkit.Mvvm)
│   ├── Views/                    # MainWindow, ProfilePage, LivingDexPage, OverviewPage, PokedexPage, MilestonesPage
│   ├── Converters/               # XAML binding converters
│   └── Assets/                   # AppIcon.ico, Logo.png, 20 game logos, #001–#649 Pokémon, item & 42 Gym Badge sprites
└── PokeLog.Tests/                # xUnit test suite (manifests, multi-game evaluators, profiles, Living Dex)
```

Supported rule primitives in [`CompletionEvaluator`](PokeLog/Engine/CompletionEvaluator.cs):
`event_flag`, `event_work`, `badge`, `hall_of_fame`, `pokedex_count`, `pokedex_species`, `pokemon_scan`, `battle_frontier`, `pokeathlon`, `bag_item`, `game_record`, `museum_paintings`, `joyful_minigames`, `trainer_hill`, `decoration`, `underground`, `poketch`, `villa_furniture`, `battle_subway`, `musical_props`, `entralink`, `medal`, `pwt`, `join_avenue`, `key_system`, `gen1_misc`, `gen2_misc`, and `composite` (`all_of`, `any_of`, `count_at_least`).

See [`PokeLog/ARCHITECTURE.md`](PokeLog/ARCHITECTURE.md) and [`PokeLog/DESIGN_SYSTEM.md`](PokeLog/DESIGN_SYSTEM.md) for full technical and visual specifications.

---

## Getting Started

### Prerequisites

- Windows 10 or Windows 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (only required when building from source):

```powershell
winget install Microsoft.DotNet.SDK.10 --accept-source-agreements --accept-package-agreements
```

### Build & Run

```powershell
git clone https://github.com/andreixmanu/pokelog.git
cd pokelog
dotnet restore PokeLog.sln
dotnet build PokeLog.sln
dotnet run --project PokeLog/PokeLog.csproj
```

### Run Tests

```powershell
dotnet test PokeLog.Tests/PokeLog.Tests.csproj --verbosity normal
```

### Publish a Standalone Single-File Executable

```powershell
dotnet publish PokeLog/PokeLog.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/PokeLog-win-x64
```

---

## Contributing

Contributions—especially verified event flags/offsets for currently unverified entries—are welcome. See [`CONTRIBUTING.md`](CONTRIBUTING.md) for guidelines.

## Credits

- **[PKHeX](https://github.com/kwsch/PKHeX)** by Kaphotics and contributors — `PKHeX.Core` Generation I–V save parsing engine, Champion Ribbon (`hall-of-fame`), and Choice Scarf item sprites.
- **[PKForge](https://github.com/sofianeelhor/PKForge)** by Sofiane El Hor — curated Gen I–V game logos, Pokédex item icon, milestone item icon set, and Pokérus status sprites (see [`PokeLog/Assets/Sprites/ATTRIBUTION.md`](PokeLog/Assets/Sprites/ATTRIBUTION.md)).
- **[SteamGridDB](https://www.steamgriddb.com)** community contributors — transparent Gen I–V Pokémon game logos (curated via PKForge).
- **[PokéSprite](https://github.com/msikma/pokesprite)** (MIT License) — Pokémon box/menu icons (`#001`–`#649`), Egg sprite, Poké Ball, Shiny stars, Shiny Leaf, and Leaf Crown sprites.
- **[PokeAPI/sprites](https://github.com/PokeAPI/sprites)** (BSD-3-Clause) — Pokémon battle sprites (`#001`–`#649`), 42 regional Gym Badges (Hoenn, Kanto, Sinnoh, Johto, Unova), and in-game item sprites.
- **[Bulbagarden Archives](https://archives.bulbagarden.net)** — Pokérus infected and cured status sprites.
- **[WPF-UI](https://github.com/lepoco/wpfui)** — Windows 11 Fluent UI shell and controls.
- **[CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet)** — MVVM source generators.

Pokémon, Pokémon character names, logos, and game titles are trademarks of Nintendo, Creatures Inc., and GAME FREAK Inc. PokéLog is an independent fan project and is not affiliated with or endorsed by them.

## License

Released under the [MIT License](LICENSE).
