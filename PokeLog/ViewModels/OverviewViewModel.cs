using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PokeLog.Models;

namespace PokeLog.ViewModels;

/// <summary>
/// ViewModel for OverviewPage: overall completion ring, 5-Star Trainer Card cards,
/// active Party summary, and next closest milestones.
/// </summary>
public sealed partial class OverviewViewModel : ObservableObject
{
    [ObservableProperty]
    private string _tierName = "Official 100%";

    [ObservableProperty]
    private string _tierSubtitle = "5-Star Black Trainer Card";

    [ObservableProperty]
    private double _completionPercent;

    [ObservableProperty]
    private string _formattedPercent = "0.0%";

    [ObservableProperty]
    private string _completedSummary = "0 / 0 completed";

    [ObservableProperty]
    private int _earnedStarsCount;

    [ObservableProperty]
    private string _starsSummaryDisplay = "0 / 5 Stars";

    [ObservableProperty]
    private bool _hasUnverifiedItems;

    [ObservableProperty]
    private string _unverifiedNotice = string.Empty;

    [ObservableProperty]
    private string _battleTowerSummary = "0 singles · 0 doubles";

    [ObservableProperty]
    private string _pokeathlonScoreDisplay = "0 pts";

    [ObservableProperty]
    private string _pokedexQuickDisplay = "0 / 484";

    [ObservableProperty]
    private string _pcPokemonCountDisplay = "0 stored";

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
        TierSubtitle = tier.TierSubtitle;
        CompletionPercent = Math.Clamp(tier.CompletionPercent, 0.0, 100.0);
        FormattedPercent = tier.FormattedPercent;
        CompletedSummary = tier.ProgressSummary;

        EarnedStarsCount = tier.EarnedStarCount;
        StarsSummaryDisplay = $"{EarnedStarsCount} / 5 Stars";

        HasUnverifiedItems = tier.UnverifiedCount > 0;
        UnverifiedNotice = tier.UnverifiedCount > 0
            ? $"{tier.UnverifiedCount} item(s) marked unverified in manifest and excluded from completion %."
            : string.Empty;

        BattleTowerSummary = $"Singles {snapshot.BattleTowerSinglesMaxStreak} · Doubles {snapshot.BattleTowerDoublesMaxStreak}";
        PokeathlonScoreDisplay = $"{snapshot.PokeathlonGlobalScore:N0} pts";
        PokedexQuickDisplay = $"{snapshot.Pokedex.Official484Caught} / 484 ({snapshot.Pokedex.NationalCaught} / 493)";
        PcPokemonCountDisplay = $"{snapshot.PcPokemonCount} in PC";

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
        CompletedSummary = "0 / 0 completed";
        EarnedStarsCount = 0;
        StarsSummaryDisplay = "0 / 5 Stars";
        HasUnverifiedItems = false;
        UnverifiedNotice = string.Empty;
        TrainerCardStars.Clear();
        NextClosestMilestones.Clear();
        PartyMembers.Clear();
        HasParty = false;
        HasNextMilestones = false;
    }
}
