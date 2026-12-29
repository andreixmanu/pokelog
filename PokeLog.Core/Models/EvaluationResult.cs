namespace PokeLog.Models;

/// <summary>
/// Uniform runtime evaluation result for a single checklist item.
/// </summary>
public sealed class EvaluationResult
{
    public required string ItemId { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required string CategoryId { get; init; }
    public required string CategoryName { get; init; }
    public required string Tier { get; init; }
    public string Group { get; init; } = string.Empty;
    public bool IsTrainerCardStar { get; init; }
    public int? StarIndex { get; init; }

    public bool IsDone { get; init; }
    public bool IsUnverified { get; init; }
    public string? UnverifiedReason { get; init; }

    public int Current { get; init; }
    public int Target { get; init; }
    public required string DisplayProgress { get; init; }
    public string? DetailNote { get; init; }
    public int? SpriteSpeciesId { get; init; }
    public bool SpriteShiny { get; init; }
    public string? BadgeSprite { get; init; }
    public string? ItemSprite { get; init; }

    public bool HasSprite =>
        !string.IsNullOrWhiteSpace(BadgeSprite)
        || SpriteSpeciesId is >= 1 and <= LivingDexReport.NationalTotal
        || !string.IsNullOrWhiteSpace(ItemSprite);

    public string? SpriteUri =>
        !string.IsNullOrWhiteSpace(BadgeSprite)
            ? $"badges/{BadgeSprite.ToLowerInvariant()}.png"
            : SpriteSpeciesId is >= 1 and <= LivingDexReport.NationalTotal
                ? $"battle/{(SpriteShiny ? "shiny" : "regular")}/{SpriteSpeciesId.Value:D3}.png"
                : !string.IsNullOrWhiteSpace(ItemSprite)
                    ? $"items/{ItemSprite.ToLowerInvariant()}.png"
                    : null;

    public double SpriteOpacity => IsDone ? 1.0 : 0.45;

    public bool HasMultiStepProgress => !IsUnverified && Target > 1;

    public string TooltipText =>
        string.IsNullOrWhiteSpace(DetailNote)
            ? Description
            : $"{Description}\n{DetailNote}";

    public double ProgressFraction =>
        IsUnverified ? 0.0 :
        IsDone ? 1.0 :
        Target <= 0 ? 0.0 :
        Math.Clamp((double)Current / Target, 0.0, 1.0);

    public double ProgressPercent => ProgressFraction * 100.0;

    public bool IsAbsoluteOnly => string.Equals(Tier, "absolute_100", StringComparison.OrdinalIgnoreCase);

    public string StatusLabel =>
        IsUnverified ? "Unverified" :
        IsDone ? "Done" :
        Current > 0 ? "In Progress" :
        "Incomplete";

    public string TierBadgeLabel => IsAbsoluteOnly ? "Absolute" : "Official";
}

/// <summary>
/// Grouped evaluation summary for a single milestone category within a tier.
/// </summary>
public sealed class CategoryEvaluation
{
    public required string CategoryId { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public required string Icon { get; init; }
    public required IReadOnlyList<EvaluationResult> Items { get; init; }

    public int CompletedCount => Items.Count(i => !i.IsUnverified && i.IsDone);
    public int VerifiedCount => Items.Count(i => !i.IsUnverified);
    public int UnverifiedCount => Items.Count(i => i.IsUnverified);
    public int TotalCount => Items.Count;

    public double CompletionPercent =>
        VerifiedCount == 0 ? 0.0 : (double)CompletedCount / VerifiedCount * 100.0;

    public bool IsFullyCompleted => VerifiedCount > 0 && CompletedCount == VerifiedCount;

    public string DisplaySummary =>
        UnverifiedCount > 0
            ? $"{CompletedCount} / {VerifiedCount} (+{UnverifiedCount} unverified)"
            : $"{CompletedCount} / {VerifiedCount}";
}

/// <summary>
/// Full completion metrics for a specific tier (Official 100% or Absolute 100%).
/// </summary>
public sealed class TierEvaluation
{
    public required string TierId { get; init; }
    public required string TierName { get; init; }
    public required string TierSubtitle { get; init; }

    public required IReadOnlyList<CategoryEvaluation> Categories { get; init; }
    public required IReadOnlyList<EvaluationResult> TrainerCardStars { get; init; }
    public required IReadOnlyList<EvaluationResult> NextClosestMilestones { get; init; }

    public int CompletedCount { get; init; }
    public int VerifiedCount { get; init; }
    public int UnverifiedCount { get; init; }
    public int TotalCount => VerifiedCount + UnverifiedCount;

    public int EarnedStarCount => TrainerCardStars.Count(s => s.IsDone);

    public double CompletionPercent
    {
        get
        {
            if (VerifiedCount == 0)
                return 0.0;

            double progressSum = Categories
                .SelectMany(c => c.Items)
                .Where(i => !i.IsUnverified)
                .Sum(i => i.ProgressFraction);

            if (progressSum <= 0.0 && CompletedCount > 0)
                progressSum = CompletedCount;

            return Math.Clamp(progressSum / VerifiedCount * 100.0, 0.0, 100.0);
        }
    }

    public string FormattedPercent => $"{CompletionPercent:F1}%";

    public string ProgressSummary =>
        UnverifiedCount > 0
            ? $"{CompletedCount} / {VerifiedCount} verified ({UnverifiedCount} unverified)"
            : $"{CompletedCount} / {VerifiedCount} completed";
}

/// <summary>
/// Aggregate completion report across both Official 100% and Absolute 100% tiers.
/// </summary>
public sealed class CompletionReport
{
    public required string GameTitle { get; init; }
    public required string ManifestVersion { get; init; }
    public required TierEvaluation OfficialTier { get; init; }
    public required TierEvaluation AbsoluteTier { get; init; }
    public required IReadOnlyDictionary<string, EvaluationResult> ResultsById { get; init; }
}
