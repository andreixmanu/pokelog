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
    private bool _hasUnverifiedItems;

    [ObservableProperty]
    private string _unverifiedBadgeText = string.Empty;

    [ObservableProperty]
    private string _pokedexQuickDisplay = "0 / 484";

    [ObservableProperty]
    private string _badgesQuickDisplay = "0 / 16";

    [ObservableProperty]
    private string _battleTowerQuickDisplay = "0";

    [ObservableProperty]
    private string _battleTowerTooltip = string.Empty;

    [ObservableProperty]
    private string _pokeathlonScoreDisplay = "0";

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

        HasUnverifiedItems = tier.UnverifiedCount > 0;
        UnverifiedBadgeText = tier.UnverifiedCount > 0
            ? $"+{tier.UnverifiedCount} unverified"
            : string.Empty;

        PokedexQuickDisplay = tier.TierId == "absolute_100"
            ? $"{snapshot.Pokedex.NationalCaught} / 493"
            : $"{snapshot.Pokedex.Official484Caught} / 484";
        BadgesQuickDisplay = $"{snapshot.Trainer.TotalBadgeCount} / 16";
        int towerBest = Math.Max(snapshot.BattleTowerSinglesMaxStreak, snapshot.BattleTowerDoublesMaxStreak);
        BattleTowerQuickDisplay = $"{towerBest}";
        BattleTowerTooltip = $"Battle Tower Best Streak — Singles: {snapshot.BattleTowerSinglesMaxStreak} · Doubles: {snapshot.BattleTowerDoublesMaxStreak}";
        PokeathlonScoreDisplay = $"{snapshot.PokeathlonGlobalScore:N0}";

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
        HasUnverifiedItems = false;
        UnverifiedBadgeText = string.Empty;
        PokedexQuickDisplay = "0 / 484";
        BadgesQuickDisplay = "0 / 16";
        BattleTowerQuickDisplay = "0";
        BattleTowerTooltip = string.Empty;
        PokeathlonScoreDisplay = "0";
        TrainerCardStars.Clear();
        NextClosestMilestones.Clear();
        PartyMembers.Clear();
        HasParty = false;
        HasNextMilestones = false;
    }
}
