using PKHeX.Core;
using PokeLog.Models;

namespace PokeLog.Services;

/// <summary>
/// Backwards-compatible facade delegating to PokemonSaveService for HeartGold and all supported Gen III/IV games.
/// </summary>
public sealed class HeartGoldSaveService
{
    private readonly PokemonSaveService _inner = new();

    public GameManifest LoadManifest(string gameId = "heartgold") => _inner.LoadManifest(gameId);

    public SaveAnalysisResult LoadSave(string filePath) => _inner.LoadSave(filePath);

    internal SaveAnalysisResult AnalyzeSave(SaveFile sav, string filePath) => _inner.AnalyzeSave(sav, filePath);
}
