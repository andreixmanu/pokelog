using PokeLog.Models;
using PokeLog.ViewModels;
using Xunit;

namespace PokeLog.Tests;

public sealed class BoxViewerSafetyTests
{
    [Fact]
    public void EmptyState_DefaultsAndCommands_DoNotThrow()
    {
        var vm = new BoxViewerViewModel();

        Assert.False(vm.HasSaves);
        Assert.False(vm.IsShowingBox);
        Assert.False(vm.IsSearching);
        Assert.Equal(-1, vm.SelectedBoxIndex);
        Assert.Empty(vm.BoxOptions);
        Assert.Empty(vm.BoxSlots);

        vm.PrevBoxCommand.Execute(null);
        vm.NextBoxCommand.Execute(null);
        Assert.Equal(-1, vm.SelectedBoxIndex);
    }

    [Fact]
    public void NullSearchQuery_DoesNotThrow()
    {
        var vm = new BoxViewerViewModel();
        vm.Load([CreateSnapshot("HeartGold")]);

        var ex = Record.Exception(() => vm.SearchQuery = null!);

        Assert.Null(ex);
        Assert.False(vm.IsSearching);
        Assert.True(vm.IsShowingBox);
    }

    [Fact]
    public void NullSelectedSave_DoesNotThrow()
    {
        var vm = new BoxViewerViewModel();
        vm.Load([CreateSnapshot("HeartGold")]);

        var ex = Record.Exception(() => vm.SelectedSave = null!);

        Assert.Null(ex);
        Assert.Empty(vm.BoxOptions);
        Assert.Empty(vm.BoxSlots);
        Assert.Equal(-1, vm.SelectedBoxIndex);
    }

    [Fact]
    public void OutOfRangeSelectedBoxIndex_DoesNotThrow()
    {
        var vm = new BoxViewerViewModel();
        vm.SelectedBoxIndex = 99;
        vm.SelectedBoxIndex = -5;

        vm.Load([CreateSnapshot("HeartGold")]);
        vm.SelectedBoxIndex = 99;
        Assert.NotEmpty(vm.BoxSlots);

        vm.SelectedBoxIndex = -5;
        Assert.NotEmpty(vm.BoxSlots);
    }

    [Fact]
    public void ReloadEmptyAndSearchCycle_DoesNotThrow()
    {
        var vm = new BoxViewerViewModel();
        vm.Load([CreateSnapshot("HeartGold")]);
        vm.SearchQuery = "pkrs";
        Assert.True(vm.IsSearching);

        vm.Load([]);
        Assert.False(vm.HasSaves);
        Assert.False(vm.IsShowingBox);
        Assert.Equal(-1, vm.SelectedBoxIndex);

        var ex = Record.Exception(() =>
        {
            vm.SearchQuery = null!;
            vm.SelectedSave = null!;
            vm.PrevBoxCommand.Execute(null);
            vm.NextBoxCommand.Execute(null);
        });
        Assert.Null(ex);
    }

    [Fact]
    public void InspectorSelection_PopulatesStats_AndClearsOnEmptyReload()
    {
        var vm = new BoxViewerViewModel();
        var snap = CreateSnapshot("HeartGold");
        vm.Load([snap]);

        Assert.True(vm.HasSelectedPokemon);
        Assert.Equal("Sparky", vm.SelectedPokemon!.DisplayName);
        Assert.Equal(50, vm.SelectedPokemon.Level);

        vm.Load([]);
        Assert.False(vm.HasSelectedPokemon);
        Assert.Null(vm.SelectedPokemon);
    }

    [Fact]
    public void PokedexViewModel_RegionalScopeToggle_FiltersAndUpdatesLabel()
    {
        var vm = new PokedexViewModel();
        vm.Load(new PokedexProgress
        {
            RegionalDexName = "Sinnoh",
            MaxSpeciesId = 493,
            Entries =
            [
                new DexEntry { SpeciesId = 1, Name = "Bulbasaur", Type1 = "Grass", IsRegional = false, Status = DexEntryStatus.Caught, IsCaught = true },
                new DexEntry { SpeciesId = 387, Name = "Turtwig", Type1 = "Grass", IsRegional = true, Status = DexEntryStatus.Caught, IsCaught = true },
                new DexEntry { SpeciesId = 390, Name = "Chimchar", Type1 = "Fire", IsRegional = true, Status = DexEntryStatus.SeenOnly, IsSeen = true },
            ],
        });

        Assert.False(vm.IsRegionalScope);
        Assert.Equal("National", vm.ScopeLabel);
        Assert.Equal("3 / 3", vm.CounterDisplay);

        vm.IsRegionalScope = true;
        Assert.Equal("Regional", vm.ScopeLabel);
        Assert.Equal("2 / 2", vm.CounterDisplay);

        vm.SetFilterCommand.Execute("SeenOnly");
        Assert.Single(vm.FlatItems);
        Assert.Equal("Chimchar", vm.FlatItems[0].Entry.Name);
        Assert.Equal("1 / 2", vm.CounterDisplay);
    }

    private static SaveSnapshot CreateSnapshot(string gameName) =>
        new()
        {
            Trainer = new TrainerProfile
            {
                Name = "Andrei",
                GameVersionName = gameName,
                FilePath = "test.sav",
                FileName = "test.sav",
                Badges = [],
            },
            Pokedex = new PokedexProgress
            {
                Entries =
                [
                    new DexEntry { SpeciesId = 25, Name = "Pikachu", Type1 = "Electric", Status = DexEntryStatus.Caught, IsCaught = true },
                ],
            },
            Party = [],
            Boxes = [new BoxInfo(1, "Box 1", 0, 30)],
            OwnedPokemon =
            [
                new OwnedPokemon
                {
                    SpeciesId = 25,
                    Nickname = "Sparky",
                    IsNicknamed = true,
                    Level = 50,
                    Box = 1,
                    Slot = 0,
                    HasPokerus = true,
                    Moves = ["Thunderbolt"],
                },
            ],
        };
}
