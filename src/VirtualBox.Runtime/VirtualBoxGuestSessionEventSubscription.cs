using System;

namespace VirtualBox.Runtime;

/// <summary>Owns a listener registered with an open guest-session event source.</summary>
public sealed class VirtualBoxGuestSessionEventSubscription : IDisposable
{
    private readonly object _sync = new object();
    private IDisposable? _eventSourceLease;
    private IDisposable? _listenerLease;
    private IDisposable? _listenerPointer;
    private readonly Func<int, VirtualBoxGuestSessionEvent?> _wait;
    private readonly Action _unregister;

    internal VirtualBoxGuestSessionEventSubscription(
        IDisposable eventSourceLease, IDisposable listenerLease, IDisposable listenerPointer,
        Func<int, VirtualBoxGuestSessionEvent?> wait, Action unregister)
    {
        _eventSourceLease = eventSourceLease ?? throw new ArgumentNullException(nameof(eventSourceLease));
        _listenerLease = listenerLease ?? throw new ArgumentNullException(nameof(listenerLease));
        _listenerPointer = listenerPointer ?? throw new ArgumentNullException(nameof(listenerPointer));
        _wait = wait ?? throw new ArgumentNullException(nameof(wait));
        _unregister = unregister ?? throw new ArgumentNullException(nameof(unregister));
    }

    /// <summary>Waits for one event; returns null when the timeout expires without an event.</summary>
    public VirtualBoxGuestSessionEvent? WaitForEvent(uint timeoutMilliseconds = 30000)
    {
        if (timeoutMilliseconds > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds), "The COM event wait timeout cannot exceed Int32.MaxValue milliseconds.");
        lock (_sync)
        {
            ThrowIfDisposed();
            return _wait((int)timeoutMilliseconds);
        }
    }

    private void ThrowIfDisposed()
    {
        if (_eventSourceLease is null) throw new ObjectDisposedException(nameof(VirtualBoxGuestSessionEventSubscription));
    }

    public void Dispose()
    {
        IDisposable? source; IDisposable? listener; IDisposable? pointer;
        lock (_sync)
        {
            source = _eventSourceLease; _eventSourceLease = null;
            listener = _listenerLease; _listenerLease = null;
            pointer = _listenerPointer; _listenerPointer = null;
        }
        if (source is null) return;

        Exception? failure = null;
        try { _unregister(); } catch (Exception ex) { failure = ex; }
        try { pointer?.Dispose(); } catch (Exception ex) { failure ??= ex; }
        try { listener?.Dispose(); } catch (Exception ex) { failure ??= ex; }
        try { source.Dispose(); } catch (Exception ex) { failure ??= ex; }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
