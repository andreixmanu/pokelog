namespace PokeLog.DualScreen;

/// <summary>
/// Logical page currently driving the companion display.
/// </summary>
public enum SecondScreenOwner
{
    Idle = 0,
    Profile = 1,
    LivingDex = 2,
    Overview = 3,
    Pokedex = 4,
    Milestones = 5,
    BoxViewer = 6,
}

/// <summary>
/// Lightweight ownership stack so the secondary display is always a pure function of the
/// top-most active page or modal overlay. Releasing a parent claim cascades to child overlays.
/// </summary>
public sealed class SecondScreenRoutes
{
    private readonly List<SecondScreenClaim> _stack = [];
    private readonly object _gate = new();

    public SecondScreenOwner Current
    {
        get
        {
            lock (_gate)
                return _stack.Count > 0 ? _stack[^1].Owner : SecondScreenOwner.Idle;
        }
    }

    public event EventHandler<SecondScreenOwner>? CurrentChanged;

    public SecondScreenClaim CreateClaim(SecondScreenOwner owner) => new(this, owner, parent: null);

    public SecondScreenClaim OpenOverlay(SecondScreenClaim parent, SecondScreenOwner overlayOwner)
    {
        var child = new SecondScreenClaim(this, overlayOwner, parent);
        child.Activate();
        return child;
    }

    internal void Activate(SecondScreenClaim claim)
    {
        SecondScreenOwner before;
        SecondScreenOwner after;

        lock (_gate)
        {
            before = _stack.Count > 0 ? _stack[^1].Owner : SecondScreenOwner.Idle;
            _stack.Remove(claim);
            _stack.Add(claim);
            after = _stack[^1].Owner;
        }

        if (before != after)
            CurrentChanged?.Invoke(this, after);
    }

    internal void Release(SecondScreenClaim claim)
    {
        SecondScreenOwner before;
        SecondScreenOwner after;

        lock (_gate)
        {
            before = _stack.Count > 0 ? _stack[^1].Owner : SecondScreenOwner.Idle;
            RemoveWithDescendantsLocked(claim);
            after = _stack.Count > 0 ? _stack[^1].Owner : SecondScreenOwner.Idle;
        }

        if (before != after)
            CurrentChanged?.Invoke(this, after);
    }

    private void RemoveWithDescendantsLocked(SecondScreenClaim target)
    {
        // Collect target and any descendant overlays attached to it.
        var toRemove = new HashSet<SecondScreenClaim> { target };
        bool added;
        do
        {
            added = false;
            foreach (var item in _stack)
            {
                if (item.Parent is not null && toRemove.Contains(item.Parent) && toRemove.Add(item))
                    added = true;
            }
        }
        while (added);

        _stack.RemoveAll(toRemove.Contains);
    }
}

public sealed class SecondScreenClaim : IDisposable
{
    private readonly SecondScreenRoutes _routes;

    internal SecondScreenClaim(SecondScreenRoutes routes, SecondScreenOwner owner, SecondScreenClaim? parent)
    {
        _routes = routes;
        Owner = owner;
        Parent = parent;
    }

    public SecondScreenOwner Owner { get; }
    internal SecondScreenClaim? Parent { get; }

    public void Activate() => _routes.Activate(this);

    public void Release() => _routes.Release(this);

    public void Dispose() => Release();
}
