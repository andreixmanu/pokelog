<p align="center">
  <img src="PokeLog/Assets/Logo.png" alt="PokéLog" width="128" />
</p>

<h1 align="center">PokéLog</h1>

<p align="center">
  Pokémon Gen III &amp; IV save file checker &amp; 100% completion tracker for Windows 11.
</p>

<p align="center">
  <a href="https://github.com/andreixmanu/pokelog/actions/workflows/ci.yml"><img src="https://github.com/andreixmanu/pokelog/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <a href="https://github.com/andreixmanu/pokelog/releases"><img src="https://img.shields.io/github/v/release/andreixmanu/pokelog?color=F5B041" alt="Release" /></a>
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET-10.0-512BD4" alt=".NET 10" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-F5B041.svg" alt="MIT License" /></a>
</p>

**PokéLog** inspects raw `.sav` (GBA 128 KB / NDS 512 KB) and DeSmuME `.dsv` saves read-only across **all 10 Generation III & Generation IV mainline games** to track both **Official 100%** (4-Star Gold / 5-Star Black Trainer Card) and **Absolute 100%** mastery progress. Download the standalone Windows `.exe` from [GitHub Releases](https://github.com/andreixmanu/pokelog/releases) or build from source below.

Built on `.NET 10`, [PKHeX.Core](https://github.com/kwsch/PKHeX), [WPF-UI](https://github.com/lepoco/wpfui), and [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), PokéLog auto-detects the game version and evaluates every completion goal through declarative JSON manifests under [`PokeLog/Data/`](PokeLog/Data/).

<p align="center">
  <img src="docs/screenshots/overview-heartgold.png" alt="PokéLog — Pokémon HeartGold Overview" width="100%" />
</p>

---

## Screenshots

<table>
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
      <p align="center"><sub><b>Landing Screen</b> — Read-only drag-and-drop for GBA/NDS <code>.sav</code> and DeSmuME <code>.dsv</code> saves</sub></p>
    </td>
  </tr>
</table>

---

## What's New

- **Full Generation III & IV Support (10 Games):** Added Ruby, Sapphire, Emerald, FireRed, LeafGreen, Diamond, Pearl, Platinum, and SoulSilver alongside HeartGold, complete with paired-version detection and dedicated declarative completion manifests.
- **Regional Gym Badge & Battle Sprites:** Added 32 Gym Badge sprites covering Hoenn, Kanto, Sinnoh, and Johto, plus battle sprites for Active Party cards, Pokédex Battle/Shiny view, and Legendary milestone rows.
- **Clearer Pokédex Status Contrast:** Redesigned Pokédex tiles to clearly distinguish **Caught** (gold highlight + Poké Ball), **Seen Only** (cool-blue highlight + eye icon), and **Missing** (dimmed silhouette) at a glance.
- **Standalone Windows Executable:** Releases ship directly as a single-file `PokeLog.exe` with no installer required.

---

## Supported Games

| Generation | Games | Official 100% | Absolute 100% Highlights |
|---|---|---|---|
| **Gen III (Hoenn)** | **Ruby**, **Sapphire**, **Emerald** | 4-Star Gold Card, 8 Hoenn Badges (+ Steven in Emerald) | 386 National Dex, 14 Frontier Symbols (Emerald) / 100-Win Gold Shield, 20 Contest Ribbons, Trainer Hill, Trick House, TMs/HMs, Berries |
| **Gen III (Kanto)** | **FireRed**, **LeafGreen** | 4-Star Gold Card, 8 Kanto Badges, Sevii Network Machine | 386 National Dex, 28 Unown, League Rematch, 4-Island Stickers (200 HoF / 300 Eggs / 100 Link), 50 TMs + 7 HMs, Key Tools |
| **Gen IV (Sinnoh)** | **Diamond**, **Pearl**, **Platinum** | 5-Star Black Card, 8 Sinnoh Badges, Stark Mountain | 493 National Dex, 28 Unown, 10 Frontier Prints & 20 Villa Furniture (Platinum), 5 Master Super Contests, 25 Pokétch Apps, Ribbon Syndicate, 16 Plates |
| **Gen IV (Johto)** | **HeartGold**, **SoulSilver** | 5-Star Black Card, 16 Johto & Kanto Badges, Red at Mt. Silver | 493 National Dex, 28 Unown, 10 Frontier Prints, 40 Pokéathlon Trophies, 16 Gym Leader Dojo Rematches, 92 TMs + 8 HMs |

---

## Features

- **Drag-and-Drop Multi-Game Inspection:** Drop GBA `.sav` (128 KB), NDS `.sav` (512 KB), or DeSmuME `.dsv` files anywhere in the window (or use the file picker). Version is auto-detected—including paired versions like Diamond/Pearl, Ruby/Sapphire, and FireRed/LeafGreen—and saves are never modified.
- **Persistent Trainer Card Header:** Displays Trainer Name, Version, Trainer ID, Playtime, Money, all 8 or 16 regional Gym Badge sprites (Hoenn, Kanto, Sinnoh, Johto), 4/5 Trainer Card Stars, and an instant **Official 100% ↔ Absolute 100%** mode toggle.
- **Adaptive Overview Dashboard:** Completion ring, 4/5-Star Trainer Card progress strip, Active Party showcase with battle sprites (including Shiny & Shiny Leaf/Crown icons), game-specific telemetry tiles, and the 5 next closest milestones.
- **Virtualized 386 / 493 Pokédex:** Sprite-first grid with clear Caught / Seen Only / Missing contrast, instant search by name, Dex number, or type, adaptive Regional & National filter pills, and **Icons / Battle** + **Shiny** sprite toggles.
- **Data-Driven Milestones:** Expandable category cards with Gym Badge and Legendary battle sprites driven purely by JSON manifests.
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
│   ├── Data/*.json               # Declarative completion manifests for all 10 Gen III & IV games
│   ├── Models/                   # ManifestModels, EvaluationResult, SaveSnapshot (zero PKHeX imports)
│   ├── Services/                 # PokemonSaveService (SaveUtil -> SAV3 / SAV4 + paired version detection)
│   ├── Engine/                   # CompletionEvaluator (19 declarative rule primitives)
│   ├── ViewModels/               # Main, Overview, Pokedex, Milestones (CommunityToolkit.Mvvm)
│   ├── Views/                    # MainWindow, OverviewPage, PokedexPage, MilestonesPage (WPF-UI)
│   ├── Converters/               # XAML binding converters
│   └── Assets/                   # AppIcon.ico, Logo.png, Pokémon & 32 Gym Badge sprites
└── PokeLog.Tests/                # xUnit test suite (manifests, multi-game evaluators, .sav/.dsv loading)
```

Supported rule primitives in [`CompletionEvaluator`](PokeLog/Engine/CompletionEvaluator.cs):
`event_flag`, `event_work`, `badge`, `hall_of_fame`, `pokedex_count`, `pokedex_species`, `pokemon_scan`, `battle_frontier`, `pokeathlon`, `bag_item`, `game_record`, `museum_paintings`, `joyful_minigames`, `trainer_hill`, `decoration`, `underground`, `poketch`, `villa_furniture`, and `composite` (`all_of`, `any_of`, `count_at_least`).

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

## Disclaimer & Acknowledgments

- Powered by [PKHeX.Core](https://github.com/kwsch/PKHeX) for Generation III & IV save parsing, [WPF-UI](https://github.com/lepoco/wpfui) for the Windows 11 Fluent shell, [PokéSprite](https://github.com/msikma/pokesprite) (MIT) for box/party and status sprites, and [PokeAPI/sprites](https://github.com/PokeAPI/sprites) for battle sprites and regional Gym Badges.
- Pokémon and its game titles are trademarks of Nintendo, Creatures Inc., and GAME FREAK Inc. PokéLog is an independent fan project and is not affiliated with or endorsed by them.

## License

Released under the [MIT License](LICENSE).
