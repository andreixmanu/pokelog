using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PokeLog.Models;

namespace PokeLog.ViewModels;

/// <summary>
/// Expandable milestone category section displayed on MilestonesPage.
/// </summary>
public sealed partial class MilestoneCategoryGroupViewModel : ObservableObject
{
    private readonly IReadOnlyList<EvaluationResult> _allItems;

    public string CategoryId { get; }
    public string Name { get; }
    public string Description { get; }
    public string Icon { get; }
    public int CompletedCount { get; }
    public int VerifiedCount { get; }
    public int UnverifiedCount { get; }
    public double CompletionPercent { get; }
    public string DisplaySummary { get; }
    public bool IsFullyCompleted { get; }

    [ObservableProperty]
    private bool _isExpanded = true;

    [ObservableProperty]
    private int _visibleItemCount;

    public ObservableCollection<EvaluationResult> Items { get; } = [];

    public MilestoneCategoryGroupViewModel(CategoryEvaluation evaluation)
    {
        CategoryId = evaluation.CategoryId;
        Name = evaluation.Name;
        Description = evaluation.Description;
        Icon = evaluation.Icon;
        CompletedCount = evaluation.CompletedCount;
        VerifiedCount = evaluation.VerifiedCount;
        UnverifiedCount = evaluation.UnverifiedCount;
        CompletionPercent = evaluation.CompletionPercent;
        DisplaySummary = evaluation.DisplaySummary;
        IsFullyCompleted = evaluation.IsFullyCompleted;
        _allItems = evaluation.Items;

        ApplyFilter(string.Empty, false);
    }

    public void ApplyFilter(string query, bool incompleteOnly)
    {
        Items.Clear();
        string q = query.Trim();

        foreach (var item in _allItems)
        {
            if (incompleteOnly && item.IsDone)
                continue;

            if (!string.IsNullOrEmpty(q))
            {
                bool matches = item.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || item.Group.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || (item.DetailNote?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
                if (!matches)
                    continue;
            }

            Items.Add(item);
        }

        VisibleItemCount = Items.Count;
    }
}

/// <summary>
/// ViewModel for MilestonesPage: grouped expandable checklists driven entirely by heartgold.json.
/// </summary>
public sealed partial class MilestonesViewModel : ObservableObject
{
    private TierEvaluation? _currentTier;

    [ObservableProperty]
    private string _activeTierName = "Official 100%";

    [ObservableProperty]
    private string _totalSummaryText = "0 / 0 completed";

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _showIncompleteOnly;

    [ObservableProperty]
    private bool _hasUnverifiedWarning;

    [ObservableProperty]
    private string _unverifiedSummaryText = string.Empty;

    public ObservableCollection<MilestoneCategoryGroupViewModel> Categories { get; } = [];

    public void Update(TierEvaluation tier)
    {
        _currentTier = tier;
        ActiveTierName = tier.TierName;
        TotalSummaryText = tier.ProgressSummary;
        HasUnverifiedWarning = tier.UnverifiedCount > 0;
        UnverifiedSummaryText = tier.UnverifiedCount > 0
            ? $"{tier.UnverifiedCount} checklist entry(s) cannot be verified directly from PKHeX.Core metadata and are marked Unverified."
            : string.Empty;

        RebuildCategories();
    }

    public void Clear()
    {
        _currentTier = null;
        SearchQuery = string.Empty;
        ShowIncompleteOnly = false;
        HasUnverifiedWarning = false;
        UnverifiedSummaryText = string.Empty;
        Categories.Clear();
    }

    [RelayCommand]
    private void ExpandAll()
    {
        foreach (var cat in Categories)
            cat.IsExpanded = true;
    }

    [RelayCommand]
    private void CollapseAll()
    {
        foreach (var cat in Categories)
            cat.IsExpanded = false;
    }

    [RelayCommand]
    private void ToggleIncompleteOnly()
    {
        ShowIncompleteOnly = !ShowIncompleteOnly;
    }

    partial void OnSearchQueryChanged(string value) => ApplyFiltersToGroups();

    partial void OnShowIncompleteOnlyChanged(bool value) => ApplyFiltersToGroups();

    private void RebuildCategories()
    {
        Categories.Clear();
        if (_currentTier is null)
            return;

        foreach (var cat in _currentTier.Categories)
        {
            var groupVm = new MilestoneCategoryGroupViewModel(cat);
            groupVm.ApplyFilter(SearchQuery, ShowIncompleteOnly);
            if (groupVm.VisibleItemCount > 0)
                Categories.Add(groupVm);
        }
    }

    private void ApplyFiltersToGroups()
    {
        if (_currentTier is null)
            return;

        var expandedStates = Categories.ToDictionary(c => c.CategoryId, c => c.IsExpanded);
        Categories.Clear();

        foreach (var cat in _currentTier.Categories)
        {
            var groupVm = new MilestoneCategoryGroupViewModel(cat);
            if (expandedStates.TryGetValue(cat.CategoryId, out bool wasExpanded))
                groupVm.IsExpanded = wasExpanded;

            groupVm.ApplyFilter(SearchQuery, ShowIncompleteOnly);
            if (groupVm.VisibleItemCount > 0)
                Categories.Add(groupVm);
        }
    }
}
