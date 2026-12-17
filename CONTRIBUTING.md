# Contributing to PokéLog

Thanks for your interest in contributing to **PokéLog**!

## Prerequisites

- Windows 10/11 (to run the WPF UI) or Linux/macOS (for build verification)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (`winget install Microsoft.DotNet.SDK.10`)

## Local Development

```bash
git clone https://github.com/andreixmanu/pokelog.git
cd pokelog
dotnet restore PokeLog.sln
dotnet build PokeLog.sln --warnaserror
dotnet test PokeLog.Tests/PokeLog.Tests.csproj
dotnet run --project PokeLog/PokeLog.csproj
```

## Architectural Rules

1. **Keep `PKHeX.Core` isolated.** Only code inside `PokeLog/Services/` and `PokeLog/Engine/` may reference `PKHeX.Core`. `Models/`, `ViewModels/`, `Views/`, and `Converters/` must remain completely free of `PKHeX.Core` imports.
2. **Drive checklists from JSON.** Never hardcode HeartGold completion checklists in XAML or ViewModels. Add or update rules inside `PokeLog/Data/heartgold.json`.
3. **Never guess save offsets.** Every flag ID, work ID, or raw offset in `heartgold.json` or `CompletionEvaluator.cs` must be verified against `PKHeX.Core` metadata or `pokeheartgold` disassembly. Anything unverified must carry `"unverified": true` with an `unverifiedReason`.
4. **Never commit personal save files.** `.sav`, `.dsv`, and `.pk4` files are gitignored; unit tests synthesize in-memory `SAV4HGSS` fixtures instead.

## Adding or Verifying Manifest Rules

When verifying a previously unverified HeartGold entry (such as the post-16-badge Elite Four rematch or Photo Album entries):

1. Document the source offset/flag in `PokeLog/ARCHITECTURE.md`.
2. Update the entry in `PokeLog/Data/heartgold.json` (remove `"unverified": true` and attach its `rule`).
3. Add or update unit tests in `PokeLog.Tests/CompletionEvaluatorTests.cs`.

## Commit Style

Use concise [Conventional Commits](https://www.conventionalcommits.org/):

- `feat: add SoulSilver version banner styling`
- `fix: clamp Battle Tower streak above 9999`
- `chore: update PKHeX.Core package`

## Pull Requests

1. Fork the repository and create a topic branch from `main`.
2. Ensure `dotnet build PokeLog.sln --configuration Release --warnaserror` and `dotnet test` pass.
3. Open a pull request describing the change and how it was verified.
