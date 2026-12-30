using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PokeLog.Models;

namespace PokeLog.ViewModels;

/// <summary>
/// Presentation wrapper for a single prioritized recommendation in the Overview "Next Up" panel.
/// </summary>
public sealed class NextUpMilestoneItem
{
    public required EvaluationResult Result { get; init; }
    public bool IsTopPriority { get; init; }
    public required string Title { get; init; }
    public required string Subtitle { get; init; }
    public required string StatusPillText { get; init; }
    public required string StatusTone { get; init; }
    public double ProgressPercent => Result.ProgressPercent;
    public bool ShowProgressBar => Result.Target > 1 || Result.Current > 0;
    public string? SpriteUri => Result.SpriteUri;
    public bool HasSprite => Result.HasSprite;
    public double SpriteOpacity => IsTopPriority ? 0.95 : Result.SpriteOpacity;
    public string TooltipText => Result.TooltipText;
}

/// <summary>
/// ViewModel for OverviewPage: ambient hero completion card, 5-Star Trainer Card strip,
/// type-tinted Active Party showcase, and diversified "Next Up" targets.
/// </summary>
public sealed partial class OverviewViewModel : ObservableObject
{
    [ObservableProperty]
    private string _gameId = "heartgold";

    [ObservableProperty]
    private string _tierName = "Official 100%";

    [ObservableProperty]
    private double _completionPercent;

    [ObservableProperty]
    private string _formattedPercent = "0.0%";

    [ObservableProperty]
    private string _completedRatioDisplay = "0 / 0";

    [ObservableProperty]
    private int _earnedStarsCount;

    [ObservableProperty]
    private int _trainerCardStarColumns = 5;

    [ObservableProperty]
    private bool _hasUnverifiedItems;

    [ObservableProperty]
    private string _unverifiedBadgeText = string.Empty;

    [ObservableProperty]
    private string _pokedexQuickLabel = "Pokédex";

    [ObservableProperty]
    private string _pokedexQuickDisplay = "0 / 484";

    [ObservableProperty]
    private double _pokedexQuickPercent;

    [ObservableProperty]
    private string _pokedexQuickSubtitle = "Not Started";

    [ObservableProperty]
    private string _badgesQuickDisplay = "0 / 16";

    [ObservableProperty]
    private double _badgesQuickPercent;

    [ObservableProperty]
    private string _badgesQuickSubtitle = "Not Started";

    [ObservableProperty]
    private string _highlightStat1Label = "Tower Streak";

    [ObservableProperty]
    private string _highlightStat1Value = "0 / 100";

    [ObservableProperty]
    private string _highlightStat1Tooltip = string.Empty;

    [ObservableProperty]
    private double _highlightStat1Percent;

    [ObservableProperty]
    private string _highlightStat1Subtitle = "Not Started";

    [ObservableProperty]
    private string _highlightStat1Icon = "Trophy20";

    [ObservableProperty]
    private string _highlightStat2Label = "Pokéathlon";

    [ObservableProperty]
    private string _highlightStat2Value = "0 / 10";

    [ObservableProperty]
    private string _highlightStat2Tooltip = string.Empty;

    [ObservableProperty]
    private double _highlightStat2Percent;

    [ObservableProperty]
    private string _highlightStat2Subtitle = "Not Started";

    [ObservableProperty]
    private string _highlightStat2Icon = "Ribbon20";

    [ObservableProperty]
    private bool _hasParty;

    [ObservableProperty]
    private bool _hasNextMilestones;

    [ObservableProperty]
    private string _nextUpHeader = "Next Up";

    public ObservableCollection<EvaluationResult> TrainerCardStars { get; } = [];
    public ObservableCollection<NextUpMilestoneItem> NextClosestMilestones { get; } = [];
    public ObservableCollection<PartyMember> PartyMembers { get; } = [];

    public void Update(SaveSnapshot snapshot, TierEvaluation tier)
    {
        GameId = snapshot.Trainer.GameId;
        TierName = tier.TierName;
        CompletionPercent = Math.Clamp(tier.CompletionPercent, 0.0, 100.0);
        FormattedPercent = tier.FormattedPercent;
        CompletedRatioDisplay = $"{tier.CompletedCount} / {tier.VerifiedCount}";

        EarnedStarsCount = tier.EarnedStarCount;
        TrainerCardStarColumns = tier.TrainerCardStars.Count > 5 ? 5 : Math.Max(1, tier.TrainerCardStars.Count);

        HasUnverifiedItems = tier.UnverifiedCount > 0;
        UnverifiedBadgeText = tier.UnverifiedCount > 0
            ? $"+{tier.UnverifiedCount} unverified"
            : string.Empty;

        int dexCurrent;
        int dexTarget;
        bool isRegionalOfficial = tier.TierId == "official_100" && snapshot.Pokedex.RegionalDexName is "Hoenn" or "Kalos";
        if (isRegionalOfficial)
        {
            PokedexQuickLabel = $"{snapshot.Pokedex.RegionalDexName} Dex";
            dexCurrent = snapshot.Pokedex.RegionalCaught;
            dexTarget = Math.Max(1, snapshot.Pokedex.RegionalTotal);
        }
        else if (tier.TierId == "absolute_100")
        {
            PokedexQuickLabel = "Pokédex";
            dexCurrent = snapshot.Pokedex.NationalCaught;
            dexTarget = Math.Max(1, snapshot.Pokedex.MaxSpeciesId);
        }
        else
        {
            PokedexQuickLabel = "Pokédex";
            dexCurrent = snapshot.Pokedex.Official484Caught;
            dexTarget = Math.Max(1, snapshot.Pokedex.Official484Total);
        }

        PokedexQuickDisplay = $"{dexCurrent} / {dexTarget}";
        PokedexQuickPercent = Math.Clamp((double)dexCurrent / dexTarget * 100.0, 0.0, 100.0);
        PokedexQuickSubtitle = dexCurrent >= dexTarget
            ? "Dex Complete"
            : dexCurrent > 0
                ? $"{PokedexQuickPercent:F1}% caught"
                : "Not Started";

        int badgeCurrent = snapshot.Trainer.TotalBadgeCount;
        int badgeMax = Math.Max(1, snapshot.Trainer.MaxBadgeCount);
        BadgesQuickDisplay = $"{badgeCurrent} / {badgeMax}";
        BadgesQuickPercent = Math.Clamp((double)badgeCurrent / badgeMax * 100.0, 0.0, 100.0);
        BadgesQuickSubtitle = BuildBadgeSubtitle(snapshot.Trainer);

        HighlightStat1Label = snapshot.HighlightStat1Label;
        HighlightStat1Value = snapshot.HighlightStat1Value;
        HighlightStat1Tooltip = snapshot.HighlightStat1Tooltip;
        HighlightStat1Percent = snapshot.HighlightStat1Target > 0
            ? Math.Clamp((double)snapshot.HighlightStat1Current / snapshot.HighlightStat1Target * 100.0, 0.0, 100.0)
            : 0.0;
        HighlightStat1Subtitle = snapshot.HighlightStat1Subtitle;
        HighlightStat1Icon = snapshot.HighlightStat1Icon;

        HighlightStat2Label = snapshot.HighlightStat2Label;
        HighlightStat2Value = snapshot.HighlightStat2Value;
        HighlightStat2Tooltip = snapshot.HighlightStat2Tooltip;
        HighlightStat2Percent = snapshot.HighlightStat2Target > 0
            ? Math.Clamp((double)snapshot.HighlightStat2Current / snapshot.HighlightStat2Target * 100.0, 0.0, 100.0)
            : 0.0;
        HighlightStat2Subtitle = snapshot.HighlightStat2Subtitle;
        HighlightStat2Icon = snapshot.HighlightStat2Icon;

        TrainerCardStars.Clear();
        foreach (var star in tier.TrainerCardStars)
            TrainerCardStars.Add(star);

        NextClosestMilestones.Clear();
        for (int i = 0; i < tier.NextClosestMilestones.Count; i++)
            NextClosestMilestones.Add(BuildNextUpItem(tier.NextClosestMilestones[i], isTopPriority: i == 0));

        HasNextMilestones = NextClosestMilestones.Count > 0;
        NextUpHeader = NextClosestMilestones.Count switch
        {
            0 => "Next Up",
            1 => "Next Up • 1 Target",
            int count => $"Next Up • {count} Targets",
        };

        PartyMembers.Clear();
        foreach (var member in snapshot.Party)
            PartyMembers.Add(member);
        HasParty = PartyMembers.Count > 0;
    }

    public void Clear()
    {
        GameId = "heartgold";
        TierName = string.Empty;
        CompletionPercent = 0;
        FormattedPercent = "0.0%";
        CompletedRatioDisplay = "0 / 0";
        EarnedStarsCount = 0;
        TrainerCardStarColumns = 5;
        HasUnverifiedItems = false;
        UnverifiedBadgeText = string.Empty;
        PokedexQuickLabel = "Pokédex";
        PokedexQuickDisplay = "0 / 484";
        PokedexQuickPercent = 0;
        PokedexQuickSubtitle = "Not Started";
        BadgesQuickDisplay = "0 / 16";
        BadgesQuickPercent = 0;
        BadgesQuickSubtitle = "Not Started";
        HighlightStat1Label = "Tower Streak";
        HighlightStat1Value = "0 / 100";
        HighlightStat1Tooltip = string.Empty;
        HighlightStat1Percent = 0;
        HighlightStat1Subtitle = "Not Started";
        HighlightStat1Icon = "Trophy20";
        HighlightStat2Label = "Pokéathlon";
        HighlightStat2Value = "0 / 10";
        HighlightStat2Tooltip = string.Empty;
        HighlightStat2Percent = 0;
        HighlightStat2Subtitle = "Not Started";
        HighlightStat2Icon = "Ribbon20";
        TrainerCardStars.Clear();
        NextClosestMilestones.Clear();
        PartyMembers.Clear();
        HasParty = false;
        HasNextMilestones = false;
        NextUpHeader = "Next Up";
    }

    private static string BuildBadgeSubtitle(TrainerProfile trainer)
    {
        if (trainer.TotalBadgeCount == 0)
            return "Not Started";

        if (trainer.TotalBadgeCount >= trainer.MaxBadgeCount)
            return "All Earned";

        if (trainer.HasSecondaryBadges)
        {
            if (trainer.PrimaryBadgeCount >= trainer.PrimaryBadgeMax && trainer.SecondaryBadgeCount == 0)
                return $"{trainer.PrimaryRegionName} Complete";
            if (trainer.PrimaryBadgeCount >= trainer.PrimaryBadgeMax)
                return $"{trainer.SecondaryRegionName} {trainer.SecondaryBadgeCount}/{trainer.SecondaryBadgeMax}";
            return $"{trainer.PrimaryRegionName} {trainer.PrimaryBadgeCount}/{trainer.PrimaryBadgeMax}";
        }

        return $"{trainer.PrimaryRegionName} League";
    }

    private static NextUpMilestoneItem BuildNextUpItem(EvaluationResult result, bool isTopPriority)
    {
        string pillText;
        string pillTone;

        if (isTopPriority)
        {
            pillText = result.Target > 1 && result.Current > 0
                ? result.DisplayProgress
                : "Target";
            pillTone = "Priority";
        }
        else if (result.Current > 0)
        {
            pillText = result.Target > 1 ? result.DisplayProgress : "Active";
            pillTone = "Active";
        }
        else if (result.Target > 1)
        {
            pillText = FormatCompactRatio(result);
            pillTone = "Muted";
        }
        else
        {
            pillText = "Upcoming";
            pillTone = "Muted";
        }

        string subtitle = BuildConciseSubtitle(result);

        return new NextUpMilestoneItem
        {
            Result = result,
            IsTopPriority = isTopPriority,
            Title = result.Title,
            Subtitle = subtitle,
            StatusPillText = pillText,
            StatusTone = pillTone,
        };
    }

    private static string FormatCompactRatio(EvaluationResult result)
    {
        string raw = result.DisplayProgress.Trim();
        if (raw.Length > 0 && raw.Contains('/'))
        {
            // Title-case trailing unit word if present (e.g. "0 / 5 leaves" -> "0 / 5 Leaves")
            int lastSpace = raw.LastIndexOf(' ');
            if (lastSpace > 0 && lastSpace < raw.Length - 1 && char.IsLower(raw[lastSpace + 1]))
            {
                return string.Concat(
                    raw.AsSpan(0, lastSpace + 1),
                    char.ToUpperInvariant(raw[lastSpace + 1]).ToString(),
                    raw.AsSpan(lastSpace + 2));
            }

            return raw;
        }

        return $"{result.Current} / {result.Target}";
    }

    private static string BuildConciseSubtitle(EvaluationResult result)
    {
        if (!string.IsNullOrWhiteSpace(result.DetailNote)
            && !string.Equals(result.DetailNote, "No Pokémon with Shiny Leaves found yet", StringComparison.OrdinalIgnoreCase))
        {
            return result.DetailNote;
        }

        if (!string.IsNullOrWhiteSpace(result.Description))
            return result.Description;

        return !string.IsNullOrWhiteSpace(result.Group) ? result.Group : result.CategoryName;
    }
}
