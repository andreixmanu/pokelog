namespace PokeLog.Models;

/// <summary>
/// Selectable app accent theme option (<c>"dynamic"</c> or a fixed game ID).
/// </summary>
public sealed record AccentThemeOption(string Id, string Label, string HexColor, bool IsDynamic = false)
{
    public override string ToString() => Label;
}

/// <summary>
/// Central palette of game accent colors shared by Windows, Android, and theme selection.
/// </summary>
public static class ThemeCatalog
{
    public const string DynamicId = "dynamic";
    public const string DefaultHex = "#E5B552";

    public static IReadOnlyList<AccentThemeOption> Options { get; } =
    [
        new(DynamicId, "Dynamic (Follow Loaded Save)", DefaultHex, IsDynamic: true),
        new("red", "Red", "#E05252"),
        new("blue", "Blue", "#58A6FF"),
        new("yellow", "Yellow", "#F2CC60"),
        new("gold", "Gold", "#E5B53B"),
        new("silver", "Silver", "#B0C4DE"),
        new("crystal", "Crystal", "#64D2FF"),
        new("ruby", "Ruby", "#E05252"),
        new("sapphire", "Sapphire", "#58A6FF"),
        new("emerald", "Emerald", "#3FB950"),
        new("firered", "FireRed", "#E05252"),
        new("leafgreen", "LeafGreen", "#4CC38A"),
        new("diamond", "Diamond", "#6CB4EE"),
        new("pearl", "Pearl", "#E6A4B4"),
        new("platinum", "Platinum", "#B8C4D0"),
        new("heartgold", "HeartGold", "#E5B552"),
        new("soulsilver", "SoulSilver", "#A8C4E0"),
        new("black", "Black", "#7A8699"),
        new("white", "White", "#D0D7DE"),
        new("black2", "Black 2", "#7A8699"),
        new("white2", "White 2", "#D0D7DE"),
        new("x", "X", "#3B82F6"),
        new("y", "Y", "#E05252"),
        new("omegaruby", "Omega Ruby", "#DC3C3C"),
        new("alphasapphire", "Alpha Sapphire", "#3A8FE6"),
        new("sun", "Sun", "#F58220"),
        new("moon", "Moon", "#6091F5"),
        new("ultrasun", "Ultra Sun", "#F56419"),
        new("ultramoon", "Ultra Moon", "#7873F5"),
        new("sword", "Sword", "#38BDF8"),
        new("shield", "Shield", "#F43F5E"),
        new("brilliantdiamond", "Brilliant Diamond", "#60A5FA"),
        new("shiningpearl", "Shining Pearl", "#EC78AF"),
        new("legendsarceus", "Legends: Arceus", "#F5C341"),
        new("scarlet", "Scarlet", "#EF4444"),
        new("violet", "Violet", "#A855F7"),
        new("legendsza", "Legends: Z-A", "#34D399"),
    ];

    public static AccentThemeOption FindOption(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return Options[0];

        return Options.FirstOrDefault(o => string.Equals(o.Id, id.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? Options[0];
    }

    public static string NormalizeThemeId(string? id) => FindOption(id).Id;

    public static string ResolveHexColor(string? themeId, string? activeGameId)
    {
        var option = FindOption(themeId);
        if (!option.IsDynamic)
            return option.HexColor;

        if (string.IsNullOrWhiteSpace(activeGameId))
            return DefaultHex;

        var gameOption = Options.FirstOrDefault(o =>
            !o.IsDynamic && string.Equals(o.Id, activeGameId.Trim(), StringComparison.OrdinalIgnoreCase));
        return gameOption?.HexColor ?? DefaultHex;
    }

    public static string ResolveGameHex(string? gameIdOrName)
    {
        if (string.IsNullOrWhiteSpace(gameIdOrName))
            return DefaultHex;

        string key = gameIdOrName
            .Trim()
            .ToLowerInvariant()
            .Replace("pokémon ", string.Empty)
            .Replace("pokemon ", string.Empty)
            .Replace(":", string.Empty)
            .Replace("-", string.Empty)
            .Replace(" ", string.Empty);

        var match = Options.FirstOrDefault(o =>
            !o.IsDynamic && string.Equals(o.Id, key, StringComparison.OrdinalIgnoreCase));
        return match?.HexColor ?? DefaultHex;
    }
}
