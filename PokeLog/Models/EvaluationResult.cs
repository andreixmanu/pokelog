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

    public double ProgressFraction =>
        IsUnverified ? 0.0 :
        IsDone ? 1.0 :
        Target <= 0 ? 0.0 :
        Math.Clamp((double)Current / Target, 0.0, 1.0);

    public double ProgressPercent => ProgressFraction * 100.0;

    public bool IsAbsoluteOnly => string.Equals(Tier, "absolute_100", StringComparison.OrdinalIgnoreCase);

    public string StatusLabel =>
        IsUnverified ? "Unverified" :
        IsDone ? "Completed" :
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

    public double CompletionPercent =>
        VerifiedCount == 0 ? 0.0 : (double)CompletedCount / VerifiedCount * 100.0;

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
