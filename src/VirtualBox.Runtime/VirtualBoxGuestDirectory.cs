using System;
using System.Collections.Generic;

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

    internal VirtualBoxGuestDirectory(IDisposable lease, string path, string filter,
        Func<VirtualBoxGuestDirectoryEntry?> readNext, Action rewind, Action close)
    {
        _lease = lease ?? throw new ArgumentNullException(nameof(lease));
        Path = path ?? throw new ArgumentNullException(nameof(path));
        Filter = filter ?? throw new ArgumentNullException(nameof(filter));
        _readNext = readNext ?? throw new ArgumentNullException(nameof(readNext));
        _rewind = rewind ?? throw new ArgumentNullException(nameof(rewind));
        _close = close ?? throw new ArgumentNullException(nameof(close));
    }

    public string Path { get; }
    public string Filter { get; }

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
        IDisposable? lease; Action? callback;
        lock (_sync) { lease = _lease; _lease = null; callback = _onDisposed; _onDisposed = null; }
        if (lease is null) return;
        Exception? failure = null;
        try { _close(); } catch (Exception ex) { failure = ex; }
        try { lease.Dispose(); } catch (Exception ex) { failure ??= ex; }
        try { callback?.Invoke(); } catch (Exception ex) { failure ??= ex; }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
