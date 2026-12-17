## Summary
- Brief bullet list of changes.

## Checklist
- [ ] `dotnet build PokeLog.sln --configuration Release --warnaserror` succeeds
- [ ] `dotnet test PokeLog.Tests/PokeLog.Tests.csproj` passes
- [ ] `PKHeX.Core` remains strictly isolated to `PokeLog/Services/` and `PokeLog/Engine/`
- [ ] No hardcoded checklists added in XAML or ViewModels (manifest-driven in `PokeLog/Data/heartgold.json`)
- [ ] Any unverified save offsets/flags are explicitly tagged `"unverified": true`
- [ ] No personal `.sav` / `.dsv` files included
