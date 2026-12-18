using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PokeLog.Models;

namespace PokeLog.ViewModels;

/// <summary>
/// ViewModel for OverviewPage: completion ring, 5-Star Trainer Card strip,
/// sprite-first Active Party showcase, and next closest milestones.
/// </summary>
public sealed partial class OverviewViewModel : ObservableObject
{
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
    private string _badgesQuickDisplay = "0 / 16";

    [ObservableProperty]
    private string _highlightStat1Label = "Tower Streak";

    [ObservableProperty]
    private string _highlightStat1Value = "0";

    [ObservableProperty]
    private string _highlightStat1Tooltip = string.Empty;

    [ObservableProperty]
    private string _highlightStat2Label = "Pokéathlon";

    [ObservableProperty]
    private string _highlightStat2Value = "0";

    [ObservableProperty]
    private string _highlightStat2Tooltip = string.Empty;

    [ObservableProperty]
    private bool _hasParty;

    [ObservableProperty]
    private bool _hasNextMilestones;

    public ObservableCollection<EvaluationResult> TrainerCardStars { get; } = [];
    public ObservableCollection<EvaluationResult> NextClosestMilestones { get; } = [];
    public ObservableCollection<PartyMember> PartyMembers { get; } = [];

    public void Update(SaveSnapshot snapshot, TierEvaluation tier)
    {
        TierName = tier.TierName;
        CompletionPercent = Math.Clamp(tier.CompletionPercent, 0.0, 100.0);
        FormattedPercent = tier.FormattedPercent;
        CompletedRatioDisplay = $"{tier.CompletedCount} / {tier.VerifiedCount}";

        EarnedStarsCount = tier.EarnedStarCount;
        TrainerCardStarColumns = Math.Max(1, tier.TrainerCardStars.Count);

        HasUnverifiedItems = tier.UnverifiedCount > 0;
        UnverifiedBadgeText = tier.UnverifiedCount > 0
            ? $"+{tier.UnverifiedCount} unverified"
            : string.Empty;

        bool isHoennOfficial = tier.TierId == "official_100" && snapshot.Pokedex.RegionalDexName == "Hoenn";
        if (isHoennOfficial)
        {
            PokedexQuickLabel = "Hoenn Dex";
            PokedexQuickDisplay = $"{snapshot.Pokedex.RegionalCaught} / {snapshot.Pokedex.RegionalTotal}";
        }
        else if (tier.TierId == "absolute_100")
        {
            PokedexQuickLabel = "Pokédex";
            PokedexQuickDisplay = $"{snapshot.Pokedex.NationalCaught} / {snapshot.Pokedex.MaxSpeciesId}";
        }
        else
        {
            PokedexQuickLabel = "Pokédex";
            PokedexQuickDisplay = $"{snapshot.Pokedex.Official484Caught} / {snapshot.Pokedex.Official484Total}";
        }

        BadgesQuickDisplay = $"{snapshot.Trainer.TotalBadgeCount} / {snapshot.Trainer.MaxBadgeCount}";

        HighlightStat1Label = snapshot.HighlightStat1Label;
        HighlightStat1Value = snapshot.HighlightStat1Value;
        HighlightStat1Tooltip = snapshot.HighlightStat1Tooltip;

        HighlightStat2Label = snapshot.HighlightStat2Label;
        HighlightStat2Value = snapshot.HighlightStat2Value;
        HighlightStat2Tooltip = snapshot.HighlightStat2Tooltip;

        TrainerCardStars.Clear();
        foreach (var star in tier.TrainerCardStars)
            TrainerCardStars.Add(star);

        NextClosestMilestones.Clear();
        foreach (var next in tier.NextClosestMilestones)
            NextClosestMilestones.Add(next);
        HasNextMilestones = NextClosestMilestones.Count > 0;

        PartyMembers.Clear();
        foreach (var member in snapshot.Party)
            PartyMembers.Add(member);
        HasParty = PartyMembers.Count > 0;
    }

    public void Clear()
    {
        CompletionPercent = 0;
        FormattedPercent = "0.0%";
        CompletedRatioDisplay = "0 / 0";
        EarnedStarsCount = 0;
        TrainerCardStarColumns = 5;
        HasUnverifiedItems = false;
        UnverifiedBadgeText = string.Empty;
        PokedexQuickLabel = "Pokédex";
        PokedexQuickDisplay = "0 / 484";
        BadgesQuickDisplay = "0 / 16";
        HighlightStat1Label = "Tower Streak";
        HighlightStat1Value = "0";
        HighlightStat1Tooltip = string.Empty;
        HighlightStat2Label = "Pokéathlon";
        HighlightStat2Value = "0";
        HighlightStat2Tooltip = string.Empty;
        TrainerCardStars.Clear();
        NextClosestMilestones.Clear();
        PartyMembers.Clear();
        HasParty = false;
        HasNextMilestones = false;
    }
}
