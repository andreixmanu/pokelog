# PokéLog — Design System

PokéLog adopts a **dark-mode-first Windows 11 Fluent** aesthetic powered by **WPF-UI (`4.3`)**, themed with subtle **HeartGold Amber/Gold** and **Pokédex Crimson** accents for instant readability across dense completion telemetry.

---

## 1. Color Tokens

All color tokens are defined centrally in `App.xaml` and consumed via `StaticResource` brushes across all pages.

| Token Name | Hex | Role |
|---|---|---|
| `AppBackgroundBrush` | `#0E1116` | Primary window canvas & page background |
| `SurfaceElevatedBrush` | `#161B22` | Cards, Trainer Card Header, Navigation containers, Expander headers |
| `SurfaceHoverBrush` | `#1D2430` | Interactive row hover, filter pills, nested stat wells |
| `SurfaceInsetBrush` | `#11161D` | Deep inset wells (progress bar tracks, badges tray, drop zone interior) |
| `BorderSubtleBrush` | `#262E3B` | `1px` crisp structural borders around cards and dividers |
| `BorderStrongBrush` | `#394457` | Focused inputs, active drop targets, hovered pills |
| `HeartGoldAccentBrush` | `#F5B041` | **Primary Accent** — Completed items, Trainer Card Stars, completion ring, Official 100% highlight |
| `HeartGoldMutedBrush` | `#29F5B041` | Soft translucent gold fill for completed badges & selected pills |
| `CrimsonAccentBrush` | `#E05252` | **Secondary Accent** — Missing Pokédex entries, incomplete milestones, error callouts |
| `CrimsonMutedBrush` | `#26E05252` | Soft translucent crimson fill for missing pills & error banners |
| `SuccessAccentBrush` | `#3FB950` | Caught status indicators & verified completion checkmarks |
| `SuccessMutedBrush` | `#243FB950` | Soft green fill for "Caught" pills |
| `WarningAccentBrush` | `#D29922` | "Seen Only" Pokédex state & `"unverified": true` manifest badges |
| `WarningMutedBrush` | `#26D29922` | Soft amber fill for Seen / Unverified indicators |
| `KantoAccentBrush` | `#58A6FF` | Kanto badges accent, Absolute 100% tier tag, informational highlights |
| `TextPrimaryBrush` | `#F0F4F8` | Headings, Trainer Name, primary labels |
| `TextSecondaryBrush` | `#9BA7B8` | Subtitles, milestone descriptions, filter labels |
| `TextMutedBrush` | `#667387` | Inactive icons, hints, secondary metadata |

---

## 2. Typography

| Role | Font Family | Size | Weight | Usage |
|---|---|---|---|---|
| **Display / Page Title** | `Segoe UI Variable Display, Segoe UI` | `22px` | SemiBold | Page headers, Trainer Name |
| **Section Heading** | `Segoe UI Variable Display, Segoe UI` | `15px` | SemiBold | Card titles, Expander headers |
| **Body Primary** | `Segoe UI Variable Text, Segoe UI` | `13px` | Regular / Medium | Milestone titles, species names, descriptions |
| **Caption / Pill** | `Segoe UI Variable Text, Segoe UI` | `11.5px` | Medium / SemiBold | Status chips, badge labels, hints |
| **Numeric / Monospace** | `Cascadia Mono, Consolas, Courier New` | `12px`–`28px` | Regular / Bold | Dex numbers (`#001`–`#493`), TID (`00000`), Playtime (`HH:MM`), Money (`₽`), win streaks, ratios (`484 / 493`), completion `%` |

---

## 3. Layout & Spacing Conventions

- **Grid unit:** `4px` base scale (`4`, `8`, `12`, `16`, `20`, `24`).
- **Card geometry:** `CornerRadius="10"`, `Background="{StaticResource SurfaceElevatedBrush}"`, `BorderBrush="{StaticResource BorderSubtleBrush}"`, `BorderThickness="1"`, `Padding="16"`.
- **Compact pills / chips:** `CornerRadius="6"` or full capsule `CornerRadius="12"`, `Padding="10,4"`, `1px` border.
- **Progress bars:** Thin `6px` height, `CornerRadius="3"`, `SurfaceInsetBrush` track, `HeartGoldAccentBrush` fill (or `SuccessAccentBrush` at 100%).
- **Completion ring:** Custom vector arc (`ProgressRing` / `Path`) centered in the Overview hero card displaying the active tier's percentage in bold monospace (`Cascadia Mono`).

---

## 4. WPF-UI 4.3 Shell Conventions

- **Root Window:** `ui:FluentWindow` with `WindowBackdropType="Mica"`, `ExtendsContentIntoTitleBar="True"`, and `ui:TitleBar`.
- **Dark Theme Enforcement:** `App.xaml` merges `<ui:ThemesDictionary Theme="Dark" />` and `<ui:ControlsDictionary />` before PokéLog's custom token dictionary. `App.xaml.cs` reinforces `ApplicationThemeManager.Apply(ApplicationTheme.Dark)` on startup.
- **Persistent Trainer Card Header:** Rendered directly beneath the title bar whenever a save is loaded (`HasSave == true`), showing:
  - Trainer Name, Game Version pill (`HeartGold` / `SoulSilver`), Trainer ID (`TID`), Playtime, Money (`₽`)
  - 5 Trainer Card Stars (gold lit vs. muted outline)
  - Compact 16-Badge matrix (8 Johto in Gold, 8 Kanto in Blue, unearned dimmed)
  - Segmented toggle between **Official 100%** and **Absolute 100%** + quick "Load Another Save" button
- **Navigation (`ui:NavigationView`):**
  - Left pane (`PaneDisplayMode="Left"`) with `Overview`, `Pokédex`, and `Milestones` items.
  - Pages switch cleanly via ViewModel-bound content/navigation without duplicating state.
- **Empty / Landing State:**
  - Centered dashed-border drag-and-drop surface (`AllowDrop="True"`) accepting `.sav` and `.dsv` files, featuring visual highlight on `DragEnter` / `DragOver`, a primary **Browse Save File...** button, and clear inline validation messages if an unsupported save is dropped.
- **Virtualization:**
  - The Pokédex view uses a virtualized `ListBox` / `ItemsControl` (`VirtualizingStackPanel.IsVirtualizing="True"`, `VirtualizationMode="Recycling"`) so filtering and searching across all 493 entries remains instantaneous.
- **Unverified State Design:**
  - Any milestone flagged `"unverified": true` in `heartgold.json` displays a distinct amber `Warning20` icon + `UNVERIFIED` pill with its technical reason tooltip, visually separated from genuine incomplete items (`Crimson`).
