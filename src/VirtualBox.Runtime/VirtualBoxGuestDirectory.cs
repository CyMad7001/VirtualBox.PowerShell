using System;
using System.Collections.Generic;
using System.Linq;

namespace VirtualBox.Runtime;

/// <summary>Owns an open guest directory COM interface and exposes incremental enumeration.</summary>
public sealed class VirtualBoxGuestDirectory : IDisposable
{
    private readonly object _sync = new object();
    private IDisposable? _lease;
    private readonly Func<VirtualBoxGuestDirectoryEntry?> _readNext;
    private readonly Action _rewind;
    private readonly Action _close;
    private Action? _onDisposed;
    private readonly Func<IReadOnlyCollection<VirtualBoxGuestDirectoryEventType>, VirtualBoxGuestDirectoryEventSubscription>? _subscribeEvents;
    private List<IDisposable>? _children;

    internal VirtualBoxGuestDirectory(IDisposable lease, string path, string filter,
        Func<VirtualBoxGuestDirectoryEntry?> readNext, Action rewind, Action close,
        Func<IReadOnlyCollection<VirtualBoxGuestDirectoryEventType>, VirtualBoxGuestDirectoryEventSubscription>? subscribeEvents = null)
    {
        _lease = lease ?? throw new ArgumentNullException(nameof(lease));
        Path = path ?? throw new ArgumentNullException(nameof(path));
        Filter = filter ?? throw new ArgumentNullException(nameof(filter));
        _readNext = readNext ?? throw new ArgumentNullException(nameof(readNext));
        _rewind = rewind ?? throw new ArgumentNullException(nameof(rewind));
        _close = close ?? throw new ArgumentNullException(nameof(close));
        _subscribeEvents = subscribeEvents;
    }

    public string Path { get; }
    public string Filter { get; }

    /// <summary>Registers a listener for notifications raised by this open guest-directory object.</summary>
    /// <remarks>Directory event sources require VirtualBox 7.1.8 or later.</remarks>
    public VirtualBoxGuestDirectoryEventSubscription SubscribeEvents(IEnumerable<VirtualBoxGuestDirectoryEventType>? eventTypes = null)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            var selected = new List<VirtualBoxGuestDirectoryEventType>();
            if (eventTypes is null)
            {
                selected.Add(VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRegistered);
                selected.Add(VirtualBoxGuestDirectoryEventType.OnGuestDirectoryStateChanged);
                selected.Add(VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRead);
            }
            else
            {
                foreach (var eventType in eventTypes)
                {
                    if (!Enum.IsDefined(typeof(VirtualBoxGuestDirectoryEventType), eventType))
                        throw new ArgumentOutOfRangeException(nameof(eventTypes), eventType, "The event type is not a supported guest-directory notification.");
                    if (selected.Contains(eventType))
                        throw new ArgumentException("Guest-directory event types cannot contain duplicates.", nameof(eventTypes));
                    selected.Add(eventType);
                }
                if (selected.Count == 0) throw new ArgumentException("At least one guest-directory event type is required.", nameof(eventTypes));
            }

            var subscribe = _subscribeEvents ?? throw new NotSupportedException("Guest-directory event subscriptions require VirtualBox 7.1.8 or later.");
            var subscription = subscribe(selected.AsReadOnly());
            (_children ??= new List<IDisposable>()).Add(subscription);
            return subscription;
        }
    }

    /// <summary>Reads the next directory entry, or null when enumeration is complete.</summary>
    public VirtualBoxGuestDirectoryEntry? ReadNext()
    { lock (_sync) { ThrowIfDisposed(); return _readNext(); } }

    /// <summary>Reads up to the requested number of entries without closing the directory.</summary>
    public IReadOnlyList<VirtualBoxGuestDirectoryEntry> Read(uint maximumEntries)
    {
        if (maximumEntries > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(maximumEntries));
        lock (_sync)
        {
            ThrowIfDisposed();
            var entries = new List<VirtualBoxGuestDirectoryEntry>();
            while (entries.Count < maximumEntries)
            {
                var entry = _readNext();
                if (entry is null) break;
                entries.Add(entry);
            }
            return entries.AsReadOnly();
        }
    }

    /// <summary>Resets enumeration to the first matching entry.</summary>
    public void Rewind() { lock (_sync) { ThrowIfDisposed(); _rewind(); } }

    private void ThrowIfDisposed() { if (_lease is null) throw new ObjectDisposedException(nameof(VirtualBoxGuestDirectory)); }
    internal void AttachOnDisposed(Action callback) { lock (_sync) { ThrowIfDisposed(); _onDisposed = callback; } }
    public void Close() => Dispose();

    public void Dispose()
    {
        IDisposable? lease; Action? callback; IDisposable[] children;
        lock (_sync) { lease = _lease; _lease = null; callback = _onDisposed; _onDisposed = null; children = _children?.ToArray() ?? Array.Empty<IDisposable>(); _children = null; }
        if (lease is null) return;
        Exception? failure = null;
        foreach (var child in children) { try { child.Dispose(); } catch (Exception ex) { failure ??= ex; } }
        try { _close(); } catch (Exception ex) { failure ??= ex; }
        try { lease.Dispose(); } catch (Exception ex) { failure ??= ex; }
        try { callback?.Invoke(); } catch (Exception ex) { failure ??= ex; }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
