# Development Guide

[![CI](https://github.com/andreixmanu/pokelog/actions/workflows/ci.yml/badge.svg)](https://github.com/andreixmanu/pokelog/actions/workflows/ci.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/download/dotnet/10.0)

PokéLog is built on `.NET 10`, [PKHeX.Core](https://github.com/kwsch/PKHeX), [WPF-UI](https://github.com/lepoco/wpfui), and [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet). It auto-detects raw `.sav` (GB/GBC 32 KB / GBA 128 KB / NDS 512 KB) and DeSmuME `.dsv` saves across all 20 Generation I–V mainline games and evaluates completion goals through declarative JSON manifests under [`PokeLog/Data/`](PokeLog/Data/).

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

### Rule Primitives

Supported rule primitives in [`CompletionEvaluator`](PokeLog/Engine/CompletionEvaluator.cs):

`event_flag`, `event_work`, `badge`, `hall_of_fame`, `pokedex_count`, `pokedex_species`, `pokemon_scan`, `battle_frontier`, `pokeathlon`, `bag_item`, `game_record`, `museum_paintings`, `joyful_minigames`, `trainer_hill`, `decoration`, `underground`, `poketch`, `villa_furniture`, `battle_subway`, `musical_props`, `entralink`, `medal`, `pwt`, `join_avenue`, `key_system`, `gen1_misc`, `gen2_misc`, and `composite` (`all_of`, `any_of`, `count_at_least`).

Any milestone whose save flag or offset cannot be verified directly from `PKHeX.Core` metadata is tagged `"unverified": true` and surfaced cleanly with an `UNVERIFIED` badge instead of guessing offsets.

### Technical Specifications

- [`PokeLog/ARCHITECTURE.md`](PokeLog/ARCHITECTURE.md) — Save offset mapping, `PKHeX.Core` boundary, and rule engine specification
- [`PokeLog/DESIGN_SYSTEM.md`](PokeLog/DESIGN_SYSTEM.md) — Dark-mode tokens, typography, and WPF-UI conventions
- [`CONTRIBUTING.md`](CONTRIBUTING.md) — Contribution guidelines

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

### Publish a Standalone Single-File Executable

```powershell
dotnet publish PokeLog/PokeLog.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/PokeLog-win-x64
```
