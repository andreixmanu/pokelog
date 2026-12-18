<p align="center">
  <img src="PokeLog/Assets/Logo.png" alt="PokéLog" width="128" />
</p>

<h1 align="center">PokéLog</h1>

<p align="center">
  Pokémon Gen I–V save file checker &amp; 100% completion tracker for Windows.
</p>

<p align="center">
  <a href="https://github.com/andreixmanu/pokelog/releases"><img src="https://img.shields.io/github/v/release/andreixmanu/pokelog?color=F5B041" alt="Release" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-F5B041.svg" alt="MIT License" /></a>
</p>

Drop any Pokémon Gen I–V `.sav` or DeSmuME `.dsv` save file into **PokéLog** to track both **Official 100%** (Trainer Card) and **Absolute 100%** completion across all 20 mainline games. Your save files are opened read-only and are never modified.

**[Download PokéLog for Windows](https://github.com/andreixmanu/pokelog/releases)** — standalone `PokeLog.exe`, no installer required (Windows 10 / 11).

<p align="center">
  <img src="docs/screenshots/overview-heartgold.png" alt="PokéLog — Pokémon HeartGold Overview" width="100%" />
</p>

---

## Features

- **All 20 Gen I–V Games:** Red, Blue, Yellow, Gold, Silver, Crystal, Ruby, Sapphire, Emerald, FireRed, LeafGreen, Diamond, Pearl, Platinum, HeartGold, SoulSilver, Black, White, Black 2, and White 2.
- **Read-Only Drag & Drop:** Drop `.sav` or `.dsv` files straight into the window. The game version is detected automatically and your saves are never altered.
- **Official & Absolute 100% Modes:** Switch anytime between Trainer Card goals (Official 100%) and full mastery checklists (Absolute 100%).
- **Multi-Save Profiles:** Group saves into named profiles (one per game), refresh them as you play, and track your combined completion percentage.
- **Global Living Dex (`#001`–`#649`):** Track Caught, Stored, Seen, and Missing Pokémon across every save in your profile, with a details drawer showing which game and box each Pokémon is in.
- **Interactive Pokédex:** Filter by generation, region, or status, search by name, number, or type, and toggle Shiny and Icon/Battle sprites.
- **Visual Overview & Milestones:** View your Trainer Card, Badges, Active Party (with Shiny & Pokérus indicators), next closest goals, and categorized checklists.

---

## Screenshots

<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/profile-dashboard.png" alt="Multi-Save Profile Dashboard" width="100%" />
      <p align="center"><sub><b>Multi-Save Profiles</b> — Global Completion %, Living Dex summary &amp; per-game cards</sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/living-dex.png" alt="Global Living Dex with Details Drawer" width="100%" />
      <p align="center"><sub><b>Global Living Dex (#001–#649)</b> — Cross-save tracking with clickable Species Details</sub></p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/pokedex.png" alt="Pokédex Grid" width="100%" />
      <p align="center"><sub><b>Pokédex Grid</b> — Caught, Seen Only &amp; Missing filters with Icon/Battle &amp; Shiny toggles</sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/milestones.png" alt="Absolute 100% Milestones" width="100%" />
      <p align="center"><sub><b>Milestones</b> — Official &amp; Absolute 100% checklists with badge &amp; Legendary sprites</sub></p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/overview-emerald.png" alt="Pokémon Emerald Overview" width="100%" />
      <p align="center"><sub><b>Game Overview (Emerald)</b> — Trainer Card, Badges, Active Party &amp; Frontier progress</sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/landing.png" alt="Landing Drop Zone" width="100%" />
      <p align="center"><sub><b>Landing Screen</b> — Read-only drag-and-drop for <code>.sav</code> and <code>.dsv</code> saves</sub></p>
    </td>
  </tr>
</table>

---

## Supported Games

| Generation | Games | Highlights Tracked |
|---|---|---|
| **Gen I** | Red, Blue, Yellow | 8 Badges, Hall of Fame, 151 Pokédex, Legendaries, Pikachu Friendship &amp; Beach (Yellow), HMs &amp; Key Items |
| **Gen II** | Gold, Silver, Crystal | 16 Badges, Red at Mt. Silver, 251 Pokédex, 26 Unown, Ruins of Alph, GS Ball / Odd Egg / Blue Card (Crystal), TMs &amp; HMs |
| **Gen III** | Ruby, Sapphire, Emerald, FireRed, LeafGreen | 4-Star Gold Card, 386 Pokédex, Battle Frontier / Trainer Hill, Contests, Sevii Islands &amp; 4-Island Stickers, TMs &amp; Berries |
| **Gen IV** | Diamond, Pearl, Platinum, HeartGold, SoulSilver | 5-Star Black Card, 493 Pokédex, Battle Frontier, Pokéathlon, Super Contests, Pokétch, Villa Furniture, Gym Rematches |
| **Gen V** | Black, White, Black 2, White 2 | 5-Rank Trainer Card, 649 Pokédex, Battle Subway, Musical Props, Entralink, 255 Medals, PWT, Pokéstar Studios, Join Avenue, Black Tower / White Treehollow |

---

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

Released under the [MIT License](LICENSE). For architecture and build instructions, see [`DEVELOPMENT.md`](DEVELOPMENT.md).
