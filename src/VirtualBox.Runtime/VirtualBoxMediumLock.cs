using System;
using System.Threading;

namespace VirtualBox.Runtime;

/// <summary>Owns the IToken returned by IMedium.LockRead or IMedium.LockWrite.</summary>
/// <remarks>Dispose this handle to abandon and release the medium lock. The finalizer releases the token reference if disposal is omitted.</remarks>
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
    public bool IsDisposed => Volatile.Read(ref _state) is null;

    /// <summary>Abandons the token and releases the medium lock.</summary>
    public void Dispose()
    {
        try
        {
            DisposeCore(abandon: true);
        }
        finally
        {
            GC.SuppressFinalize(this);
        }
    }

    ~VirtualBoxMediumLock()
    {
        try { DisposeCore(abandon: false); }
        catch { }
    }

    private void DisposeCore(bool abandon)
    {
        var state = Interlocked.Exchange(ref _state, null);
        if (state is null) return;

        try
        {
            if (abandon) state.Abandon();
        }
        finally
        {
            try { state.TokenLease.Dispose(); }
            finally { state.OnDisposed(); }
        }
    }
}
