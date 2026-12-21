namespace PokeLog.Android.Services;

/// <summary>
/// Shared UI state for the floating bottom tab bar (active route and scroll-driven visibility).
/// </summary>
public sealed class TabBarVisibilityService
{
    private const double TopRevealThreshold = 24;
    private const double ScrollDeltaThreshold = 8;

    private string _currentRoute = "profile";
    private bool _isBarVisible = true;

    public string CurrentRoute => _currentRoute;
    public bool IsBarVisible => _isBarVisible;

    public event EventHandler? StateChanged;

    public void SetActiveRoute(string? route)
    {
        if (string.IsNullOrWhiteSpace(route))
            return;

        string normalized = NormalizeRoute(route);
        bool changed = !string.Equals(_currentRoute, normalized, StringComparison.OrdinalIgnoreCase);
        _currentRoute = normalized;

        if (!_isBarVisible)
        {
            _isBarVisible = true;
            changed = true;
        }

        if (changed)
            StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Show()
    {
        if (_isBarVisible)
            return;

        _isBarVisible = true;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Hide()
    {
        if (!_isBarVisible)
            return;

        _isBarVisible = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Updates bar visibility from vertical scroll offset changes.
    /// </summary>
    public void ReportScrollOffset(double currentOffset, ref double lastOffset)
    {
        if (currentOffset <= TopRevealThreshold)
        {
            lastOffset = Math.Max(0, currentOffset);
            Show();
            return;
        }

        double delta = currentOffset - lastOffset;
        if (Math.Abs(delta) < ScrollDeltaThreshold)
            return;

        lastOffset = currentOffset;
        if (delta > 0)
            Hide();
        else
            Show();
    }

    private static string NormalizeRoute(string route)
    {
        string trimmed = route.Trim().Trim('/');
        int slashIndex = trimmed.IndexOf('/');
        if (slashIndex >= 0)
            trimmed = trimmed[..slashIndex];

        return trimmed.ToLowerInvariant();
    }
}
