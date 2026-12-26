using System;

namespace VirtualBox.Runtime;

/// <summary>Owns the IToken returned by IMedium.LockRead or IMedium.LockWrite.</summary>
/// <remarks>Dispose this handle to abandon and release the medium lock. The finalizer makes a best-effort Abandon attempt; explicit disposal is required for deterministic release.</remarks>
public sealed class VirtualBoxMediumLock : IDisposable
{
    private sealed class TokenState
    {
        public TokenState(IDisposable tokenLease, Action abandon, Action onDisposed)
        {
            TokenLease = tokenLease;
            Abandon = abandon;
            OnDisposed = onDisposed;
        }

        public IDisposable TokenLease { get; }
        public Action Abandon { get; }
        public Action OnDisposed { get; }
    }

    private readonly object _sync = new();
    private TokenState? _state;

    internal VirtualBoxMediumLock(
        IDisposable tokenLease,
        Action abandon,
        Action onDisposed,
        VirtualBoxMediumLockMode mode)
    {
        _state = new TokenState(
            tokenLease ?? throw new ArgumentNullException(nameof(tokenLease)),
            abandon ?? throw new ArgumentNullException(nameof(abandon)),
            onDisposed ?? throw new ArgumentNullException(nameof(onDisposed)));
        Mode = mode;
    }

    /// <summary>Gets whether this handle owns a read or write lock.</summary>
    public VirtualBoxMediumLockMode Mode { get; }

    /// <summary>Gets whether the token has already been abandoned and released.</summary>
    public bool IsDisposed
    {
        get { lock (_sync) return _state is null; }
    }

    /// <summary>Abandons the token and releases the medium lock.</summary>
    public void Dispose()
    {
        lock (_sync)
        {
            var state = _state;
            if (state is null)
            {
                GC.SuppressFinalize(this);
                return;
            }

            // Keep the token and owner guard intact if Abandon fails so callers can retry.
            state.Abandon();
            _state = null;
            try { state.TokenLease.Dispose(); }
            finally
            {
                try { state.OnDisposed(); }
                finally { GC.SuppressFinalize(this); }
            }
        }
    }

    ~VirtualBoxMediumLock()
    {
        try
        {
            lock (_sync)
            {
                var state = _state;
                if (state is null) return;
                state.Abandon();
                _state = null;
                try { state.TokenLease.Dispose(); }
                finally { state.OnDisposed(); }
            }
        }
        catch { }
    }
}
