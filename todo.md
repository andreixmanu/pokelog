# PokéLog Feature Ideas & Roadmap

A backlog of ideas to implement gradually across `PokeLog.Core`, `PokeLog` (Windows WPF), and `PokeLog.Android`.

---

## 1. High-Impact QoL & Save Workflow

- [ ] **Auto-Watch / Live Refresh for Emulator Saves**
  - Use `FileSystemWatcher` (with debounce) on `ProfileSaveEntry.OriginalFilePath` to auto-reload saves when mGBA, MelonDS, DeSmuME, or Citra/Azahar writes to disk.
  - Pop a toast notification when a new milestone is unlocked or a new Living Dex species is caught.
- [x] **Save History & Session Diff ("What Changed")**
  - Record an entry with upload/update timestamp every time a save is imported or refreshed in a profile.
  - Diff the new save against the previous version (playtime, Official/Absolute %, badges, Pokédex caught/seen, newly earned milestones, party changes, money, etc.) and show what changed.
  - Persist history inside `profiles.json` and include it in `.pkl` profile backup/restore.
- [ ] **Auto-Scan Emulator Save Folders**
  - Let users point PokéLog at a RetroArch / mGBA / MelonDS / Citra saves directory to bulk-import and match all detected Gen I–VI saves into a profile in one click.

---

## 2. Living Dex & Collector Upgrades

- [ ] **Form & Gender Living Dex Mode**
  - Expand beyond `SpeciesId` and `IsShiny` to track forms (Unown A–?, Vivillon patterns, Deoxys, Rotom, Deerling/Sawsbuck, Furfrou, Flabébé colors, etc.) and gender differences.
  - Add a dedicated Shiny Living Dex progress view.
- [ ] **Origin Mark / "Home-Game" Living Dex Filter**
  - Track whether each Living Dex entry was caught in its native generation/game (using OT / Met Game from `PKHeX.Core`).
- [ ] **"Where Can I Catch What's Missing?" Guide**
  - Cross-reference missing Living Dex species against the games already in the active profile to show which saves can catch them, plus flag version exclusives and trade evolutions.
- [ ] **Shiny Showcase / Trophy Room**
  - Dedicated view listing every shiny across all saves in a profile with met location, game of origin, Poké Ball, nature, level, and ribbons.

---

## 3. Deeper Save Inspection (Zero-Write, Powered by `PKHeX.Core`)

- [ ] **Ribbon Master Tracker**
  - Track obtainable ribbons from Gen III → Gen VI on individual Pokémon (Contest, Battle Tower/Maison, Champion, Legend Ribbon, etc.) and highlight missing ribbons before transferring up.
- [ ] **PC Box Viewer & Cross-Save Search**
  - Visually browse PC boxes (sprites, held items, shiny stars) and search across all saves in a profile (e.g., find a specific Pokémon, held item, or Pokérus).
- [ ] **Pokémon Inspector Drawer (Party & PC)**
  - Click any party member or stored specimen to inspect moves, ability, nature, EVs/IVs, friendship, ribbons, and met date/location.
- [ ] **Hall of Fame History**
  - Display a timeline of past Championship teams stored in Gen III–VI saves across the profile.
- [ ] **Bag / Key Items & TMs Checklist**
  - Track collected TMs/HMs, Mega Stones (Gen VI), Berries, and Poké Balls per save.

---

## 4. Progress Visualization & Sharing

- [ ] **Progress History Charts & Playtime Analytics**
  - Visualize completion % and total playtime growth over time using the recorded save history snapshots.
- [ ] **Shareable Trainer Card / Completion Poster Export**
  - Export a clean PNG summary card (Trainer info, Badges, Party sprites, Official/Absolute %, Living Dex count) for sharing.
- [ ] **Custom Checklists / Challenge Modes**
  - Optional overlays on top of the JSON manifests for challenges like **Professor Oak Challenge** (max Dex before each Gym Badge) or **Nuzlocke / SoulLink** encounter and graveyard tracking.

---

## 5. Generation Expansion & Platform Features

- [ ] **Gen VII Support (Sun, Moon, Ultra Sun, Ultra Moon)**
  - Expand from Gen I–VI (`#001`–`#721`) to Gen VII (`#001`–`#807`), including Z-Crystals, Island Trials, Battle Tree, Totem Stickers, and Mantine Surf.
- [ ] **Cloud Sync for `.pkl` Profiles**
  - Optional one-click sync of `.pkl` backups via Google Drive / OneDrive / Syncthing folder so Windows and Android stay in sync automatically.
- [ ] **Android Dual-Screen Companion Enhancements**
  - Leverage `SecondScreenRoutes` for live companion modes (e.g., pinning Next Closest Goals or Missing Regional Dex on the secondary display while browsing Overview/Pokédex on the primary screen).
- [ ] **Cross-Platform Desktop (Linux / macOS / Steam Deck)**
  - Add an Avalonia or MAUI desktop target reusing `PokeLog.Core` for non-Windows and handheld Linux users.
