<p align="center">
  <img src="PokeLog/Assets/Logo.png" alt="PokéLog" width="128" />
</p>

<h1 align="center">PokéLog</h1>

<p align="center">
  Pokémon HeartGold save file checker &amp; 100% completion tracker for Windows 11.
</p>

<p align="center">
  <a href="https://github.com/andreixmanu/pokelog/actions/workflows/ci.yml"><img src="https://github.com/andreixmanu/pokelog/actions/workflows/ci.yml/badge.svg" alt="CI" /></a>
  <a href="https://github.com/andreixmanu/pokelog/releases"><img src="https://img.shields.io/github/v/release/andreixmanu/pokelog?color=F5B041" alt="Release" /></a>
  <a href="https://dotnet.microsoft.com/download/dotnet/10.0"><img src="https://img.shields.io/badge/.NET-10.0-512BD4" alt=".NET 10" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-F5B041.svg" alt="MIT License" /></a>
</p>

**PokéLog** inspects raw `.sav` (512 KB) and DeSmuME `.dsv` saves read-only to track both **Official 100%** (5-Star Black Trainer Card) and **Absolute 100%** mastery progress. Download the latest Windows build from [GitHub Releases](https://github.com/andreixmanu/pokelog/releases) or build from source below.

Built on `.NET 10`, [PKHeX.Core](https://github.com/kwsch/PKHeX), [WPF-UI](https://github.com/lepoco/wpfui), and [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet), PokéLog evaluates every completion goal through a declarative JSON manifest ([`PokeLog/Data/heartgold.json`](PokeLog/Data/heartgold.json)).

---

## Features

- **Drag-and-Drop Save Inspection:** Drop raw 512 KB `.sav` or DeSmuME `.dsv` files anywhere in the window (or use the file picker). Saves are opened read-only and never modified.
- **Persistent Trainer Card Header:** Displays Trainer Name, Version, Trainer ID, Playtime, Money, all 16 Johto/Kanto Gym Badge sprites, 5 Trainer Card Stars, and an instant **Official 100% ↔ Absolute 100%** mode toggle.
- **Overview Dashboard:** Completion ring, 5-Star Black Trainer Card progress strip, Active Party showcase with HeartGold/SoulSilver battle sprites (including Shiny & Shiny Leaf/Crown icons), and the 5 next closest milestones.
- **Virtualized 493 Pokédex:** Sprite-first grid with instant search by name, Dex number (`#001`–`#493`), or type, filter pills (`All`, `Caught`, `Seen Only`, `Missing`, `Johto`, `National (484)`, `National (493)`), and **Icons / Battle** + **Shiny** sprite toggles.
- **Data-Driven Milestones:** Expandable category cards with Gym Badge and Legendary battle sprites for Trainer Card Stars, Gym Badges, Bosses & Legendaries, Battle Frontier, Pokéathlon Dome, and Collectibles, with search and a Remaining filter.
- **Honest Unverified Handling:** Any HeartGold milestone whose save flag/offset cannot be verified directly from `PKHeX.Core` metadata is tagged `"unverified": true` and surfaced cleanly with an `UNVERIFIED` badge instead of guessing offsets.

---

## Completion Tiers

| Scope | Official 100% | Absolute 100% |
|---|---|---|
| **5-Star Black Trainer Card** (HoF, Leaf Crown, 10 Pokéathlon Records, Battle Tower 100-Win Streak, 484 National Dex) | Included | Included |
| **16 Gym Badges** (8 Johto + 8 Kanto) | Included | Included |
| **Defeat Red at Mt. Silver** | Included | Included |
| **Full 493 National Pokédex** (including all 9 Mythicals) & **254 Johto Dex** | — | Included |
| **All 28 Unown Forms** & **4 Ruins of Alph Wall Chambers** | — | Included |
| **All HeartGold Legendaries, Roamers & Notable Static Encounters** | — | Included |
| **All 16 Gym Leader Fighting Dojo Rematches** | — | Included |
| **All 10 Battle Frontier Prints** (Silver & Gold across Tower, Factory, Arcade, Castle, Hall) | — | Included |
| **All 40 Pokéathlon Basement Trophies** (Solidarity, Trust, Potential, Friendship) & **27 Data Cards** | — | Included |
| **All 92 TMs, 8 HMs & 24 Permanent Key Items** | — | Included |
| **Elite Four Rematch** & **62 Commemorative Photos** | — | Tracked as `unverified` |

---

## Architecture

`PKHeX.Core` is strictly isolated inside `PokeLog/Services/` and `PokeLog/Engine/` (enforced in CI). The WPF UI, ViewModels, and domain models interact exclusively with PokéLog's clean types.

```text
pokelog/
├── .github/workflows/            # Windows CI (build, xUnit tests, isolation check) & Release packaging
├── PokeLog.sln                   # Solution file
├── PokeLog/
│   ├── ARCHITECTURE.md           # Save offset mapping, PKHeX boundary, and rule engine specification
│   ├── DESIGN_SYSTEM.md          # HeartGold dark-mode tokens, typography, and WPF-UI conventions
│   ├── Data/heartgold.json       # Declarative completion manifest
│   ├── Models/                   # ManifestModels, EvaluationResult, SaveSnapshot (zero PKHeX imports)
│   ├── Services/                 # HeartGoldSaveService (SaveUtil -> SAV4HGSS)
│   ├── Engine/                   # CompletionEvaluator (10 declarative rule primitives)
│   ├── ViewModels/               # Main, Overview, Pokedex, Milestones (CommunityToolkit.Mvvm)
│   ├── Views/                    # MainWindow, OverviewPage, PokedexPage, MilestonesPage (WPF-UI)
│   ├── Converters/               # XAML binding converters
│   └── Assets/AppIcon.ico        # Application icon
└── PokeLog.Tests/                # xUnit test suite (manifest, all rule primitives, .sav/.dsv loading)
```

Supported rule primitives in [`CompletionEvaluator`](PokeLog/Engine/CompletionEvaluator.cs):
`event_flag`, `event_work`, `badge`, `pokedex_count`, `pokedex_species`, `pokemon_scan`, `battle_frontier`, `pokeathlon`, `bag_item`, and `composite` (`all_of`, `any_of`, `count_at_least`).

See [`PokeLog/ARCHITECTURE.md`](PokeLog/ARCHITECTURE.md) and [`PokeLog/DESIGN_SYSTEM.md`](PokeLog/DESIGN_SYSTEM.md) for full technical and visual specifications.

---

## Getting Started

### Prerequisites

- Windows 10 or Windows 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0):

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

### Publish a Standalone Build

```powershell
dotnet publish PokeLog/PokeLog.csproj -c Release -r win-x64 --no-self-contained -o publish/PokeLog-win-x64
```

---

## Contributing

Contributions—especially verified HeartGold event flags/offsets for currently unverified entries—are welcome. See [`CONTRIBUTING.md`](CONTRIBUTING.md) for guidelines.

## Disclaimer & Acknowledgments

- Powered by [PKHeX.Core](https://github.com/kwsch/PKHeX) for Generation 4 save parsing, [WPF-UI](https://github.com/lepoco/wpfui) for the Windows 11 Fluent shell, [PokéSprite](https://github.com/msikma/pokesprite) (MIT) for box/party and status sprites, and [PokeAPI/sprites](https://github.com/PokeAPI/sprites) for HeartGold/SoulSilver battle sprites and Gym Badges.
- Pokémon and Pokémon HeartGold are trademarks of Nintendo, Creatures Inc., and GAME FREAK Inc. PokéLog is an independent fan project and is not affiliated with or endorsed by them.

## License

Released under the [MIT License](LICENSE).
