<p align="center">
  <img src="PokeLog/Assets/Logo.png" alt="PokéLog" width="128" />
</p>

<h1 align="center">PokéLog</h1>

<p align="center">
  Pokémon Gen I–VI save file checker &amp; 100% completion tracker for Windows &amp; Android.
</p>

<p align="center">
  <a href="https://github.com/andreixmanu/pokelog/releases"><img src="https://img.shields.io/github/v/release/andreixmanu/pokelog?color=F5B041" alt="Release" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/License-MIT-F5B041.svg" alt="MIT License" /></a>
</p>

Drop any Pokémon Gen I–VI `.sav`, DeSmuME `.dsv`, or decrypted 3DS `main` save file into **PokéLog** to track both **Official 100%** (Trainer Card) and **Absolute 100%** completion across all 24 mainline games. Your save files are opened read-only and are never modified.

**[Download PokéLog for Windows](https://github.com/andreixmanu/pokelog/releases)** — standalone `PokeLog.exe`, no installer required (Windows 10 / 11).

<p align="center">
  <img src="docs/screenshots/overview-heartgold.png" alt="PokéLog — Pokémon HeartGold Overview" width="100%" />
</p>

---

## Features

- **All 24 Gen I–VI Games:** Red, Blue, Yellow, Gold, Silver, Crystal, Ruby, Sapphire, Emerald, FireRed, LeafGreen, Diamond, Pearl, Platinum, HeartGold, SoulSilver, Black, White, Black 2, White 2, X, Y, Omega Ruby, and Alpha Sapphire.
- **Read-Only Drag & Drop:** Drop `.sav`, `.dsv`, or 3DS `main` files straight into the window. The game version is detected automatically and your saves are never altered.
- **Official & Absolute 100% Modes:** Switch anytime between Trainer Card goals (Official 100%) and full mastery checklists (Absolute 100%).
- **Multi-Save Profiles:** Group saves into named profiles (one per game), refresh them as you play, and track your combined completion percentage.
- **Seamless Updates & Profile Backups (`.pkl`):** Update to any new release whenever you want—PokéLog stores your profiles and data in `%LocalAppData%\PokeLog\profiles\` outside `PokeLog.exe`. You can also export and import portable `.pkl` profile backups anytime (or drag and drop them into the window).
- **Global Living Dex (`#001`–`#721`):** Track Caught, Stored, Seen, and Missing Pokémon across every save in your profile, with a details drawer showing which game and box each Pokémon is in plus a direct Bulbapedia link.
- **Interactive Pokédex:** Filter by generation, region, or status, search by name, number, or type, and toggle Shiny and Icon/Battle sprites.
- **Visual Overview & Milestones:** View your Trainer Card, Badges, Active Party (with Shiny & Pokérus indicators), next closest goals, and categorized checklists.

---

## Screenshots

### Windows

<table>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/profile-dashboard.png" alt="Multi-Save Profile Dashboard" width="100%" />
      <p align="center"><sub><b>Multi-Save Profiles</b> — Global Completion %, Living Dex summary, Gen I–VI game cards, Save History &amp; <code>.pkl</code> Backup/Restore</sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/living-dex.png" alt="Global Living Dex with Details Drawer" width="100%" />
      <p align="center"><sub><b>Global Living Dex (#001–#721)</b> — Cross-save tracking with clickable Species Details &amp; Bulbapedia links</sub></p>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <img src="docs/screenshots/box-viewer.png" alt="PC Box Viewer" width="100%" />
      <p align="center"><sub><b>PC Box Viewer &amp; Cross-Save Search</b> — Browse per-game boxes or search across every save by species, item, move, or Pokérus</sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/shiny-showcase.png" alt="Shiny Showcase Trophy Room" width="100%" />
      <p align="center"><sub><b>Shiny Showcase</b> — Trophy room displaying all Shiny Pokémon across every save in your profile</sub></p>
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
      <p align="center"><sub><b>Game Overview (Emerald)</b> — Trainer Card, Hoenn Badges, Party &amp; Battle Frontier progress</sub></p>
    </td>
    <td width="50%">
      <img src="docs/screenshots/landing.png" alt="Landing Drop Zone" width="100%" />
      <p align="center"><sub><b>Empty Profile &amp; Drop Zone</b> — Read-only drag-and-drop for all 24 Gen I–VI games (<code>.sav</code>, <code>.dsv</code>, 3DS <code>main</code> &amp; <code>.pkl</code>)</sub></p>
    </td>
  </tr>
</table>

### Android

<table>
  <tr>
    <td width="33%">
      <img src="docs/screenshots/android-overview.png" alt="PokéLog Android — Game Overview" width="100%" />
      <p align="center"><sub><b>Overview</b> — Trainer Card, Badges, Active Party &amp; Stars</sub></p>
    </td>
    <td width="33%">
      <img src="docs/screenshots/android-detail.png" alt="PokéLog Android — Pokémon Detail Modal" width="100%" />
      <p align="center"><sub><b>Pokémon Details</b> — Moves, IVs/EVs, Copies &amp; Where to Catch</sub></p>
    </td>
    <td width="33%">
      <img src="docs/screenshots/android-boxes.png" alt="PokéLog Android — PC Boxes" width="100%" />
      <p align="center"><sub><b>PC Boxes</b> — Per-game box viewer &amp; cross-save search</sub></p>
    </td>
  </tr>
  <tr>
    <td width="33%">
      <img src="docs/screenshots/android-profile.png" alt="PokéLog Android — Multi-Save Profiles & Dual-Screen Mode" width="100%" />
      <p align="center"><sub><b>Profiles &amp; Display Mode</b> — Multi-save tracking &amp; dual-screen handheld support</sub></p>
    </td>
    <td width="33%">
      <img src="docs/screenshots/android-livingdex.png" alt="PokéLog Android — Global Living Dex" width="100%" />
      <p align="center"><sub><b>Global Living Dex</b> — All 721 species across your saves</sub></p>
    </td>
    <td width="33%">
      <img src="docs/screenshots/android-milestones.png" alt="PokéLog Android — Milestones" width="100%" />
      <p align="center"><sub><b>Milestones</b> — Official &amp; Absolute 100% checklists</sub></p>
    </td>
  </tr>
</table>

---

## Profiles, Updates & Backups

PokéLog stores your profiles and imported save copies in Windows' user data folder rather than next to `PokeLog.exe`:

```text
%LocalAppData%\PokeLog\profiles\
```

(`C:\Users\<YourUser>\AppData\Local\PokeLog\profiles\`)

- **Seamless Updates:** Because your data lives outside the executable, you can download and run any new release of `PokeLog.exe` at any time and your existing profiles and saves will be picked up automatically.
- **Portable Backups (`.pkl`):** Use **Backup** and **Restore** on the Profile page (or drag and drop a `.pkl` file onto the window) to export a profile and all its saves into a single portable archive—ideal for moving to another PC, syncing to Google Drive/USB, or keeping a snapshot before reinstalling Windows.

---

## Credits

- **[PKHeX](https://github.com/kwsch/PKHeX)** by Kaphotics and contributors — `PKHeX.Core` Generation I–VI save parsing engine, Champion Ribbon (`hall-of-fame`), and Choice Scarf item sprites.
- **[PKForge](https://github.com/sofianeelhor/PKForge)** by Sofiane El Hor — curated Gen I–VI game logos, Pokédex item icon, milestone item icon set, and Pokérus status sprites (see [`PokeLog/Assets/Sprites/ATTRIBUTION.md`](PokeLog/Assets/Sprites/ATTRIBUTION.md)).
- **[SteamGridDB](https://www.steamgriddb.com)** community contributors — transparent Gen I–VI Pokémon game logos (curated via PKForge).
- **[PokéSprite](https://github.com/msikma/pokesprite)** (MIT License) — Pokémon box/menu icons (`#001`–`#721`), Egg sprite, Poké Ball, Shiny stars, Shiny Leaf, and Leaf Crown sprites.
- **[PokeAPI/sprites](https://github.com/PokeAPI/sprites)** (BSD-3-Clause) — Pokémon battle sprites (`#001`–`#721`), 50 regional Gym Badges (Hoenn, Kanto, Sinnoh, Johto, Unova, Kalos), and in-game item sprites.
- **[Bulbagarden Archives](https://archives.bulbagarden.net)** — Pokérus infected and cured status sprites.
- **[WPF-UI](https://github.com/lepoco/wpfui)** — Windows 11 Fluent UI shell and controls.
- **[CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet)** — MVVM source generators.

Pokémon, Pokémon character names, logos, and game titles are trademarks of Nintendo, Creatures Inc., and GAME FREAK Inc. PokéLog is an independent fan project and is not affiliated with or endorsed by them.

## License

Released under the [MIT License](LICENSE). For architecture and build instructions, see [`DEVELOPMENT.md`](DEVELOPMENT.md).
