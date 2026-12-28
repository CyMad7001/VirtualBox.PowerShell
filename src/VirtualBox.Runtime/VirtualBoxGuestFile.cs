using System;
using System.Collections.Generic;

namespace VirtualBox.Runtime;

/// <summary>Owns an open guest-file COM interface and exposes sequential file operations.</summary>
public sealed class VirtualBoxGuestFile : IDisposable
{
    private readonly object _sync = new object();
    private IDisposable? _lease;
    private readonly Action _close;
    private readonly Func<uint, uint, byte[]> _read;
    private readonly Func<byte[], uint, uint> _write;
    private readonly Func<long, VirtualBoxGuestFileSeekOrigin, long> _seek;
    private readonly Func<long> _getSize;
    private readonly Action<long> _setSize;
    private readonly Func<VirtualBoxGuestFileHandleInformation>? _getInformation;
    private readonly Func<VirtualBoxGuestFileInformation>? _queryInfo;
    private readonly Action<string, uint>? _setAcl;
    private readonly Func<long, uint, uint, byte[]>? _readAt;
    private readonly Func<long, byte[], uint, long>? _writeAt;
    private Action? _onDisposed;
    private readonly Func<IReadOnlyCollection<VirtualBoxGuestFileEventType>, VirtualBoxGuestFileEventSubscription>? _subscribeEvents;
    private List<IDisposable>? _children;

    internal VirtualBoxGuestFile(IDisposable lease, Action close, Func<uint, uint, byte[]> read,
        Func<byte[], uint, uint> write, Func<long, VirtualBoxGuestFileSeekOrigin, long> seek,
        Func<long> getSize, Action<long> setSize, Func<VirtualBoxGuestFileHandleInformation>? getInformation = null, Func<VirtualBoxGuestFileInformation>? queryInfo = null, Action<string, uint>? setAcl = null,
        Func<long, uint, uint, byte[]>? readAt = null, Func<long, byte[], uint, long>? writeAt = null,
        Func<IReadOnlyCollection<VirtualBoxGuestFileEventType>, VirtualBoxGuestFileEventSubscription>? subscribeEvents = null)
    {
        _lease = lease ?? throw new ArgumentNullException(nameof(lease));
        _close = close ?? throw new ArgumentNullException(nameof(close));
        _read = read ?? throw new ArgumentNullException(nameof(read));
        _write = write ?? throw new ArgumentNullException(nameof(write));
        _seek = seek ?? throw new ArgumentNullException(nameof(seek));
        _getSize = getSize ?? throw new ArgumentNullException(nameof(getSize));
        _setSize = setSize ?? throw new ArgumentNullException(nameof(setSize));
        _getInformation = getInformation;
        _queryInfo = queryInfo;
        _setAcl = setAcl;
        _readAt = readAt;
        _writeAt = writeAt;
        _subscribeEvents = subscribeEvents;
    }

    /// <summary>Reads up to the requested number of bytes at the current file position.</summary>
    public byte[] Read(uint count, uint timeoutMilliseconds = 30000)
    {
        if (count > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(count), "A single managed read cannot exceed Int32.MaxValue bytes.");
        lock (_sync) { ThrowIfDisposed(); return _read(count, timeoutMilliseconds); }
    }

    /// <summary>Reads bytes at an explicit 64-bit offset without changing the current file position.</summary>
    public byte[] ReadAt(long offset, uint count, uint timeoutMilliseconds = 30000)
    {
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (count > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(count), "A single managed read cannot exceed Int32.MaxValue bytes.");
        if (offset > long.MaxValue - count) throw new OverflowException("The requested guest-file range exceeds the supported 64-bit offset range.");
        lock (_sync)
        {
            ThrowIfDisposed();
            var bytes = (_readAt ?? throw new NotSupportedException("Explicit-offset reads are unavailable for this guest-file handle."))(offset, count, timeoutMilliseconds);
            if (bytes is null) throw new InvalidOperationException("The guest file reader returned no byte array.");
            if (bytes.Length > count) throw new InvalidOperationException("The guest file reader returned more bytes than requested.");
            return bytes;
        }
    }

    /// <summary>Writes all supplied bytes at an explicit 64-bit offset without changing the current file position.</summary>
    public long WriteAt(long offset, byte[] contents, uint timeoutMilliseconds = 30000, uint bufferSize = 65536)
    {
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset));
        if (contents is null) throw new ArgumentNullException(nameof(contents));
        if (bufferSize == 0) throw new ArgumentOutOfRangeException(nameof(bufferSize));
        if (contents.LongLength > long.MaxValue - offset) throw new OverflowException("The guest-file write range exceeds the supported 64-bit offset range.");
        lock (_sync)
        {
            ThrowIfDisposed();
            var write = _writeAt ?? throw new NotSupportedException("Explicit-offset writes are unavailable for this guest-file handle.");
            long total = 0;
            while (total < contents.LongLength)
            {
                var count = (int)Math.Min((long)bufferSize, contents.LongLength - total);
                var segment = new byte[count];
                Array.Copy(contents, checked((int)total), segment, 0, count);
                var written = write(checked(offset + total), segment, timeoutMilliseconds);
                if (written == 0) throw new System.IO.IOException("The guest file writer made no forward progress.");
                if (written < 0 || written > count) throw new InvalidOperationException("The guest file writer reported an invalid number of bytes written.");
                total = checked(total + written);
            }
            return total;
        }
    }

    /// <summary>Writes all supplied bytes at the current file position, retrying partial writes.</summary>
    public long Write(byte[] contents, uint timeoutMilliseconds = 30000, uint bufferSize = 65536)
    {
        if (contents is null) throw new ArgumentNullException(nameof(contents));
        if (bufferSize == 0) throw new ArgumentOutOfRangeException(nameof(bufferSize));
        lock (_sync)
        {
            ThrowIfDisposed();
            long total = 0;
            while (total < contents.LongLength)
            {
                var count = (int)Math.Min((long)bufferSize, contents.LongLength - total);
                var segment = new byte[count];
                Array.Copy(contents, checked((int)total), segment, 0, count);
                var written = _write(segment, timeoutMilliseconds);
                if (written == 0) throw new System.IO.IOException("The guest file writer made no forward progress.");
                if (written > (uint)count) throw new InvalidOperationException("The guest file writer reported more bytes than supplied.");
                total = checked(total + written);
            }
            return total;
        }
    }

    /// <summary>Moves the current file position and returns the resulting absolute byte offset.</summary>
    public long Seek(long offset, VirtualBoxGuestFileSeekOrigin origin = VirtualBoxGuestFileSeekOrigin.Begin)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxGuestFileSeekOrigin), origin)) throw new ArgumentOutOfRangeException(nameof(origin));
        lock (_sync) { ThrowIfDisposed(); return _seek(offset, origin); }
    }

    /// <summary>Gets a snapshot of the open guest-file handle metadata and lifecycle status.</summary>
    public VirtualBoxGuestFileHandleInformation GetInformation()
    { lock (_sync) { ThrowIfDisposed(); return (_getInformation ?? throw new NotSupportedException("Guest-file handle metadata is unavailable."))(); } }

    /// <summary>Sets the guest file ACL using the guest operating system's ACL representation.</summary>
    public void SetAcl(string acl, uint mode)
    {
        if (string.IsNullOrWhiteSpace(acl)) throw new ArgumentException("A guest file ACL is required.", nameof(acl));
        lock (_sync) { ThrowIfDisposed(); (_setAcl ?? throw new NotSupportedException("Setting ACLs through this guest-file handle is unavailable."))(acl, mode); }
    }

    /// <summary>Queries the guest filesystem metadata for the file represented by this handle.</summary>
    public VirtualBoxGuestFileInformation QueryInfo()
    { lock (_sync) { ThrowIfDisposed(); return (_queryInfo ?? throw new NotSupportedException("Guest-file object information is unavailable."))(); } }

    /// <summary>Registers a listener for notifications raised by this open guest-file object.</summary>
    public VirtualBoxGuestFileEventSubscription SubscribeEvents(IEnumerable<VirtualBoxGuestFileEventType>? eventTypes = null)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            var selected = new List<VirtualBoxGuestFileEventType>();
            if (eventTypes is null)
            {
                selected.Add(VirtualBoxGuestFileEventType.OnGuestFileStateChanged);
                selected.Add(VirtualBoxGuestFileEventType.OnGuestFileOffsetChanged);
                selected.Add(VirtualBoxGuestFileEventType.OnGuestFileRead);
                selected.Add(VirtualBoxGuestFileEventType.OnGuestFileWrite);
                selected.Add(VirtualBoxGuestFileEventType.OnGuestFileSizeChanged);
            }
            else
            {
                foreach (var eventType in eventTypes)
                {
                    if (!Enum.IsDefined(typeof(VirtualBoxGuestFileEventType), eventType))
                        throw new ArgumentOutOfRangeException(nameof(eventTypes), eventType, "The event type is not a supported guest-file notification.");
                    if (selected.Contains(eventType))
                        throw new ArgumentException("Guest-file event types cannot contain duplicates.", nameof(eventTypes));
                    selected.Add(eventType);
                }
                if (selected.Count == 0) throw new ArgumentException("At least one guest-file event type is required.", nameof(eventTypes));
            }

            var subscribe = _subscribeEvents ?? throw new NotSupportedException("Guest-file event subscriptions are unavailable for this handle.");
            var subscription = subscribe(selected);
            (_children ??= new List<IDisposable>()).Add(subscription);
            return subscription;
        }
    }

    /// <summary>Gets the current length of the guest file in bytes.</summary>
    public long GetSize()
    { lock (_sync) { ThrowIfDisposed(); return _getSize(); } }

    /// <summary>Changes the length of the open guest file.</summary>
    public void SetSize(long size)
    {
        if (size < 0) throw new ArgumentOutOfRangeException(nameof(size));
        lock (_sync) { ThrowIfDisposed(); _setSize(size); }
    }

    private void ThrowIfDisposed()
    { if (_lease is null) throw new ObjectDisposedException(nameof(VirtualBoxGuestFile)); }

    internal void AttachOnDisposed(Action callback)
    { lock (_sync) { ThrowIfDisposed(); _onDisposed = callback; } }

    public void Close() => Dispose();

    public void Dispose()
    {
        IDisposable? lease; Action? callback; IDisposable[] children;
        lock (_sync)
        {
            lease = _lease; _lease = null;
            callback = _onDisposed; _onDisposed = null;
            children = _children?.ToArray() ?? Array.Empty<IDisposable>();
            _children = null;
        }
        if (lease is null) return;
        Exception? failure = null;
        foreach (var child in children)
        {
            try { child.Dispose(); } catch (Exception ex) { failure ??= ex; }
        }
        try { _close(); } catch (Exception ex) { failure ??= ex; }
        try { lease.Dispose(); } catch (Exception ex) { failure ??= ex; }
        try { callback?.Invoke(); } catch (Exception ex) { failure ??= ex; }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
