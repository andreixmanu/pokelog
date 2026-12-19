# PokéLog — Design System

PokéLog adopts a **dark-mode-first Windows 11 Fluent** aesthetic powered by **WPF-UI (`4.3`)**, themed with **HeartGold Amber/Gold**, **Muted Slate**, and **strictly semantic error Crimson** for instant readability across dense completion telemetry.

---

## 1. Color Tokens

All color tokens are defined centrally in `App.xaml` and consumed via `StaticResource` brushes across all pages.

| Token Name | Hex | Role |
|---|---|---|
| `AppBackgroundBrush` | `#0E1116` | Primary window canvas & page background |
| `SurfaceElevatedBrush` | `#161B22` | Cards, Trainer Header Bar, Navigation containers, Floating Toasts |
| `SurfaceHoverBrush` | `#1D2430` | Interactive row hover, filter pills |
| `SurfaceInsetBrush` | `#11161D` | Deep inset wells (progress bar tracks, badge slots, drop zone interior) |
| `BorderSubtleBrush` | `#262E3B` | `1px` crisp structural borders around cards |
| `BorderStrongBrush` | `#394457` | Focused inputs, active drop targets, floating toast borders |
| `SubtleDividerBrush` | `#10FFFFFF` | `1px` translucent vertical dividers between Hero KPI columns and Header Bar sections |
| `HeartGoldAccentBrush` | `#F5B041` | **Primary Accent** — Completed items (`Done`, `8/8`), Trainer Card Stars, completion ring, in-progress highlights, Official 100% |
| `HeartGoldMutedBrush` | `#29F5B041` | Soft translucent gold fill for completed `Done` pills & selected segments |
| `PriorityHighlightBgBrush` | `#14F5B041` | Subtle gold-tinted background for the `#1` priority item in **Next Up** |
| `PriorityHighlightBorderBrush` | `#66F5B041` | Subtle gold-tinted border for the `#1` priority item and `Done` pills |
| `SlateMutedBrush` | `#8B949E` | **Neutral State Accent** — Not Started / Locked / Missing states (`0 / 10`, `Upcoming`, `Locked`), zero-value KPIs, muted headers |
| `SlatePillBgBrush` | `#1C8B949E` | Subtle dark pill background for `Upcoming` / Not Started status chips |
| `SlatePillBorderBrush` | `#338B949E` | Subtle border for muted slate status chips |
| `CrimsonAccentBrush` | `#E05252` | **Error Accent (Strictly Reserved)** — Actual errors, invalid saves, and warning callouts only (never for "Not Started" or "Missing") |
| `CrimsonMutedBrush` | `#26E05252` | Soft translucent crimson fill for error banners only |
| `SuccessAccentBrush` | `#3FB950` | Toast confirmation checkmarks & verified success states |
| `SuccessMutedBrush` | `#243FB950` | Soft green circular badge behind floating toast check icons |
| `WarningAccentBrush` | `#D29922` | "Seen Only" Pokédex state & `"unverified": true` manifest badges |
| `WarningMutedBrush` | `#26D29922` | Soft amber fill for Seen / Unverified indicators |
| `KantoAccentBrush` | `#58A6FF` | Kanto region accents & informational highlights |
| `TextPrimaryBrush` | `#F0F4F8` | Headings, Trainer Name, active KPI numbers, primary labels |
| `TextSecondaryBrush` | `#9BA7B8` | Subtitles, milestone descriptions, held item names |
| `TextMutedBrush` | `#667387` | Inactive icons, hints, `None` placeholders, secondary metadata |

### Semantic State Mapping

| State | Text / Icon Color | Pill / Badge Fill | Usage |
|---|---|---|---|
| **Not Started / Locked / Missing** | `SlateMutedBrush` (`#8B949E`) | `SlatePillBgBrush` (`#1C8B949E`) | `0 / 10`, `Upcoming`, `Locked`, zero-value KPIs, unowned Dex entries |
| **In Progress / Active** | `HeartGoldAccentBrush` (`#F5B041`) or `TextPrimaryBrush` (`#F0F4F8`) | `#1CF5B041` | Active progress (`24 / 484`, `Active`, non-zero KPIs) |
| **Completed** | `HeartGoldAccentBrush` (`#F5B041`) | `HeartGoldMutedBrush` (`#29F5B041`) | `Done` pills, `8 / 8` complete KPIs, earned Trainer Card Stars |
| **Error** | `CrimsonAccentBrush` (`#E05252`) | `CrimsonMutedBrush` (`#26E05252`) | Save load failures, unsupported files, I/O errors only |

---

## 2. Typography

| Role | Font Family | Size | Weight | Usage |
|---|---|---|---|---|
| **Display / Page Title** | `Segoe UI Variable Display, Segoe UI` | `20px`–`22px` | SemiBold | Page headers, Trainer Name, Tier Title |
| **Section Heading** | `Segoe UI Variable Display, Segoe UI` | `14.5px`–`15px` | SemiBold | Card titles (`Party`, `Next Up • 5 Targets`), Expander headers |
| **Body Primary** | `Segoe UI Variable Text, Segoe UI` | `12.5px`–`13px` | Regular / SemiBold | Milestone titles, species names, toast copy |
| **Caption / Pill** | `Segoe UI Variable Text, Segoe UI` | `10.5px`–`11.5px` | Medium / SemiBold | Status pills, regional badge headers, KPI subtitles |
| **Numeric / Monospace** | `Cascadia Mono, Consolas, Courier New` | `10.5px`–`20px` | Regular / Bold | Dex numbers (`#001`–`#493`), TID (`00000`), Playtime (`HH:MM`), Money (`₽`), KPI targets (`0 / 100`, `0 / 10`), completion `%` |

---

## 3. Layout, Dividers & Component Specs

- **Grid unit:** `4px` base scale (`4`, `8`, `12`, `16`, `20`, `24`).
- **Card geometry:** `CornerRadius="10"`, `Background="{StaticResource SurfaceElevatedBrush}"`, `BorderBrush="{StaticResource BorderSubtleBrush}"`, `BorderThickness="1"`, `Padding="14"`–`"20"`.
- **Subtle Vertical Dividers:** `Width="1"`, `Background="{StaticResource SubtleDividerBrush}"` (`#10FFFFFF`) used between Hero KPI columns and Trainer Header Bar sections to avoid nested box-in-a-box flatness.
- **Progress bars:**
  - `GoldProgressBarStyle`: `Height="6"`, `CornerRadius="3"`, `SurfaceInsetBrush` track, `HeartGoldAccentBrush` fill.
  - `ThinProgressBarStyle`: `Height="4"`, `CornerRadius="2"`, used under Hero KPIs, 5-Star Milestone cards, and multi-step Next Up targets.
- **Floating Toast Overlay (`MainWindow.xaml`):**
  - Anchored bottom-right (`HorizontalAlignment="Right"`, `VerticalAlignment="Bottom"`, `Margin="0,0,24,24"`, `Panel.ZIndex="90"`), never pushes layout content.
  - Rounded elevated card (`CornerRadius="10"`, `BorderStrongBrush`, soft drop shadow), `26×26` `SuccessMutedBrush` circular icon well with `CheckmarkCircle20`, message text, and `×` dismiss button.
  - Auto-dismisses after **3.5 seconds** with smooth cubic-eased fade-in (`180ms`, Y `+10 → 0`) and fade-out (`220ms`, Y `0 → +6`).
- **Hero Completion Card (`OverviewPage.xaml`):**
  - **Ambient Game Glow:** `168×168` radial gradient (`7.5%` center opacity `#14RRGGBB` → transparent) behind the `104×104` `ui:ProgressRing`, tinted to the active game's signature accent color (`GameIdToAmbientGlowConverter`).
  - **Unified KPI Columns:** 4 stat columns (`Pokédex`, `Badges`, and 2 game-adaptive highlights with explicit targets like `0 / 100` and `0 / 10`) separated by `1px` `#10FFFFFF` vertical dividers, each with a small muted icon, unified KPI color treatment (`KpiProgressToBrushConverter`), `4px` progress bar, and concise status subtitle (e.g. `Johto Complete`).
- **5-Star Milestone Strip (`OverviewPage.xaml`):**
  - 5-column horizontal `UniformGrid` with a `26×26` tinted top-left milestone icon (`StarItemToSymbolConverter`), top-right gold-tinted `Done` pill (when earned) or muted slate / warm amber ratio (when incomplete), title, and `4px` bottom progress bar.
- **Party Cards (`OverviewPage.xaml`):**
  - 2×3 `UniformGrid` with subtle primary-type radial gradient backgrounds (`PokemonTypeToCardBackgroundConverter`, `16%` type tint blended over `#11161D`) and subtle type-tinted borders (`PokemonTypeToCardBorderConverter`).
  - Top-left: `14×14` caught Poké Ball sprite directly left of `Lv. XX`.
  - Top-right: Pokérus, Shiny sparkle (`shiny-stars.png`), Leaf Crown (`leaf-crown.png`), and individual `11×11` Shiny Leaf indicators (`shiny-leaf.png`) for HGSS.
  - Bottom: Pokémon name + held item icon/sprite next to item name, or muted `None` when empty.
- **Smarter "Next Up" Panel (`OverviewPage.xaml`):**
  - Header displays target count (`Next Up • 5 Targets`).
  - `#1` priority item is highlighted with `PriorityHighlightBgBrush` (`#14F5B041`) and `PriorityHighlightBorderBrush` (`#66F5B041`).
  - Right-aligned status pills (`Target`, `Active`, `Upcoming`, or compact ratio like `0 / 5 Leaves`) with concise secondary subtitles on each row.
  - Recommendations are diversified in `CompletionEvaluator`: prioritize the next immediate Gym Badge, then mix in actionable non-badge milestones (Pokédex, Leaf Crown / Shiny Leaves, Battle Tower, Pokéathlon, etc.).

---

## 4. WPF-UI 4.3 Shell Conventions

- **Root Window:** `ui:FluentWindow` with `WindowBackdropType="Mica"`, `ExtendsContentIntoTitleBar="True"`, and `ui:TitleBar`.
- **Dark Theme Enforcement:** `App.xaml` merges `<ui:ThemesDictionary Theme="Dark" />` and `<ui:ControlsDictionary />` before PokéLog's custom token dictionary. `App.xaml.cs` reinforces `ApplicationThemeManager.Apply(ApplicationTheme.Dark)` on startup.
- **Persistent Trainer Header Bar (`MainWindow.xaml`):** Rendered directly beneath the title bar whenever a save is loaded (`HasSave == true`) in a clean left-to-right flow separated by `1px` `#10FFFFFF` dividers:
  1. **Game Logo + Trainer Name / Metadata** (`#TID`, Playtime, Money)
  2. **5-Star Rating** (5 stars + `X / 5 Stars` subtitle underneath)
  3. **Badge Showcase** (regional rows with muted headers such as `Johto (8/8)` and `Kanto (0/8)`, dimmed unearned silhouettes in `24×24` inset slots, and hover tooltips with Badge Name & Gym Leader)
  4. **Official / Absolute Toggle + Action Buttons** (Refresh, Open, Close)
- **Navigation (`ui:NavigationView`):**
  - Left pane (`PaneDisplayMode="Left"`) preserved as-is (`Profile`, `Living Dex`, `Overview`, `Pokédex`, `Milestones`).
- **Virtualization:**
  - The Pokédex view uses a virtualized `ListBox` / `ItemsControl` (`VirtualizingStackPanel.IsVirtualizing="True"`, `VirtualizationMode="Recycling"`) so filtering and searching across all entries remains instantaneous.
- **Unverified State Design:**
  - Any milestone flagged `"unverified": true` displays a distinct amber `Warning20` icon + `UNVERIFIED` pill with its technical reason tooltip, visually separated from genuine incomplete items (`SlateMutedBrush`).
