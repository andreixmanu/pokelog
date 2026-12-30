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

    public MilestoneCategoryGroupViewModel(CategoryEvaluation evaluation, string query = "", bool incompleteOnly = false)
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

        ApplyFilter(query, incompleteOnly);
    }

    public void ApplyFilter(string? query, bool incompleteOnly)
    {
        Items.Clear();
        string q = (query ?? string.Empty).Trim();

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
/// ViewModel for MilestonesPage: grouped expandable checklists driven by game manifests.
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

    public event EventHandler? CategoriesRebuilt;

    public void Update(TierEvaluation tier)
    {
        _currentTier = tier;
        ActiveTierName = tier.TierName;
        TotalSummaryText = tier.ProgressSummary;
        HasUnverifiedWarning = tier.UnverifiedCount > 0;
        UnverifiedSummaryText = tier.UnverifiedCount > 0
            ? $"{tier.UnverifiedCount} checklist entry(s) cannot be verified directly from save-file metadata and are marked Unverified."
            : string.Empty;

        RebuildCategories(preserveExpanded: false);
    }

    private bool _isResetting;

    public void Clear()
    {
        _isResetting = true;
        try
        {
            _currentTier = null;
            ActiveTierName = "Official 100%";
            TotalSummaryText = "0 / 0 completed";
            SearchQuery = string.Empty;
            ShowIncompleteOnly = false;
            HasUnverifiedWarning = false;
            UnverifiedSummaryText = string.Empty;
            Categories.Clear();
        }
        finally
        {
            _isResetting = false;
        }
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

    partial void OnSearchQueryChanged(string value) => RebuildCategories(preserveExpanded: true);

    partial void OnShowIncompleteOnlyChanged(bool value) => RebuildCategories(preserveExpanded: true);

    private void RebuildCategories(bool preserveExpanded)
    {
        if (_isResetting)
            return;

        if (_currentTier is null)
        {
            Categories.Clear();
            CategoriesRebuilt?.Invoke(this, EventArgs.Empty);
            return;
        }

        var expandedStates = preserveExpanded
            ? Categories.ToDictionary(c => c.CategoryId, c => c.IsExpanded)
            : null;
        Categories.Clear();

        foreach (var cat in _currentTier.Categories)
        {
            var groupVm = new MilestoneCategoryGroupViewModel(cat, SearchQuery, ShowIncompleteOnly);
            if (expandedStates is not null && expandedStates.TryGetValue(cat.CategoryId, out bool wasExpanded))
                groupVm.IsExpanded = wasExpanded;

            if (groupVm.VisibleItemCount > 0)
                Categories.Add(groupVm);
        }

        CategoriesRebuilt?.Invoke(this, EventArgs.Empty);
    }
}
