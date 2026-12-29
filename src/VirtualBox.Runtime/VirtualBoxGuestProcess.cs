using System;
using System.Collections.Generic;
using System.Linq;

namespace VirtualBox.Runtime;

/// <summary>Owns a guest process COM reference returned by IGuestSession.ProcessCreate.</summary>
public sealed class VirtualBoxGuestProcess : IDisposable
{
    private readonly object _sync = new object();
    private IDisposable? _lease;
    private readonly Func<uint> _getProcessId;
    private readonly Func<int> _getStatus;
    private readonly Func<int> _getExitCode;
    private readonly Func<uint, uint, int> _waitFor;
    private readonly Action _terminate;
    private readonly Func<VirtualBoxGuestProcessStreamHandle, uint, uint, byte[]>? _readOutput;
    private readonly Func<byte[], bool, uint, uint>? _writeInput;
    private readonly Func<string>? _getExecutablePath;
    private readonly Func<string>? _getName;
    private readonly Func<IReadOnlyList<string>>? _getArguments;
    private readonly Func<IReadOnlyList<string>>? _getEnvironment;
    private readonly Func<IReadOnlyList<VirtualBoxGuestProcessWaitForFlag>, uint, VirtualBoxGuestProcessWaitResult>? _waitForAny;
    private readonly Func<IReadOnlyCollection<VirtualBoxGuestProcessEventType>, VirtualBoxGuestProcessEventSubscription>? _subscribeEvents;
    private List<IDisposable>? _children;

    internal VirtualBoxGuestProcess(IDisposable lease, Func<uint> getProcessId,
        Func<int> getStatus, Func<int> getExitCode, Func<uint, uint, int> waitFor, Action terminate,
        Func<VirtualBoxGuestProcessStreamHandle, uint, uint, byte[]>? readOutput = null,
        Func<byte[], bool, uint, uint>? writeInput = null,
        Func<string>? getExecutablePath = null, Func<string>? getName = null,
        Func<IReadOnlyList<string>>? getArguments = null, Func<IReadOnlyList<string>>? getEnvironment = null,
        Func<IReadOnlyList<VirtualBoxGuestProcessWaitForFlag>, uint, VirtualBoxGuestProcessWaitResult>? waitForAny = null,
        Func<IReadOnlyCollection<VirtualBoxGuestProcessEventType>, VirtualBoxGuestProcessEventSubscription>? subscribeEvents = null)
    {
        _lease = lease ?? throw new ArgumentNullException(nameof(lease));
        _getProcessId = getProcessId ?? throw new ArgumentNullException(nameof(getProcessId));
        _getStatus = getStatus ?? throw new ArgumentNullException(nameof(getStatus));
        _getExitCode = getExitCode ?? throw new ArgumentNullException(nameof(getExitCode));
        _waitFor = waitFor ?? throw new ArgumentNullException(nameof(waitFor));
        _terminate = terminate ?? throw new ArgumentNullException(nameof(terminate));
        _readOutput = readOutput;
        _writeInput = writeInput;
        _getExecutablePath = getExecutablePath;
        _getName = getName;
        _getArguments = getArguments;
        _getEnvironment = getEnvironment;
        _waitForAny = waitForAny;
        _subscribeEvents = subscribeEvents;
    }

    /// <summary>Gets the process identifier assigned by the guest operating system.</summary>
    public uint ProcessId { get { lock (_sync) { ThrowIfDisposed(); return _getProcessId(); } } }

    /// <summary>Gets the VirtualBox ProcessStatus numeric value.</summary>
    public int Status { get { lock (_sync) { ThrowIfDisposed(); return _getStatus(); } } }

    /// <summary>Gets the typed VirtualBox Guest Control process status.</summary>
    /// <remarks>Unknown future SDK values remain representable as unnamed enum values; <see cref="Status"/> retains the raw integer.</remarks>
    public VirtualBoxGuestProcessStatus StatusKind
    { get { lock (_sync) { ThrowIfDisposed(); return (VirtualBoxGuestProcessStatus)_getStatus(); } } }

    /// <summary>Gets the process exit code. VirtualBox may reject this query before termination.</summary>
    public int ExitCode { get { lock (_sync) { ThrowIfDisposed(); return _getExitCode(); } } }

    /// <summary>Waits for the process to terminate; returns false if the timeout expires.</summary>
    public bool WaitForExit(uint timeoutMilliseconds = 30000)
    {
        lock (_sync) { ThrowIfDisposed(); return _waitFor(2, timeoutMilliseconds) == 2; }
    }

    /// <summary>Waits for any one of the requested process events using IProcess.WaitForArray.</summary>
    public VirtualBoxGuestProcessWaitResult WaitForAny(IEnumerable<VirtualBoxGuestProcessWaitForFlag> waitForFlags, uint timeoutMilliseconds = 30000)
    {
        if (waitForFlags is null) throw new ArgumentNullException(nameof(waitForFlags));
        var flags = new List<VirtualBoxGuestProcessWaitForFlag>();
        var seen = new HashSet<VirtualBoxGuestProcessWaitForFlag>();
        foreach (var flag in waitForFlags)
        {
            if (flag == VirtualBoxGuestProcessWaitForFlag.None || !Enum.IsDefined(typeof(VirtualBoxGuestProcessWaitForFlag), flag))
                throw new ArgumentOutOfRangeException(nameof(waitForFlags), "Wait flags must be defined, non-zero values.");
            if (seen.Add(flag)) flags.Add(flag);
        }
        if (flags.Count == 0) throw new ArgumentException("At least one process wait flag is required.", nameof(waitForFlags));
        lock (_sync) { ThrowIfDisposed(); var snapshot = new VirtualBoxGuestProcessWaitForFlag[flags.Count]; flags.CopyTo(snapshot); return (_waitForAny ?? throw new NotSupportedException("Guest process wait-array operations are unavailable."))(Array.AsReadOnly(snapshot), timeoutMilliseconds); }
    }

    /// <summary>Gets the executable path supplied to the guest process.</summary>
    public string ExecutablePath
    { get { lock (_sync) { ThrowIfDisposed(); return (_getExecutablePath ?? throw new NotSupportedException("Guest process executable-path queries are unavailable."))(); } } }

    /// <summary>Gets the guest process name.</summary>
    public string Name
    { get { lock (_sync) { ThrowIfDisposed(); return (_getName ?? throw new NotSupportedException("Guest process name queries are unavailable."))(); } } }

    /// <summary>Gets a read-only snapshot of the process argument vector.</summary>
    public IReadOnlyList<string> Arguments
    { get { lock (_sync) { ThrowIfDisposed(); return Snapshot((_getArguments ?? throw new NotSupportedException("Guest process argument queries are unavailable."))()); } } }

    /// <summary>Gets a read-only snapshot of the process environment entries (NAME=value).</summary>
    public IReadOnlyList<string> Environment
    { get { lock (_sync) { ThrowIfDisposed(); return Snapshot((_getEnvironment ?? throw new NotSupportedException("Guest process environment queries are unavailable."))()); } } }

    /// <summary>Registers a listener for notifications raised by this guest process.</summary>
    public VirtualBoxGuestProcessEventSubscription SubscribeEvents(IEnumerable<VirtualBoxGuestProcessEventType>? eventTypes = null)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            var selected = new List<VirtualBoxGuestProcessEventType>();
            if (eventTypes is null)
            {
                selected.Add(VirtualBoxGuestProcessEventType.OnGuestProcessRegistered);
                selected.Add(VirtualBoxGuestProcessEventType.OnGuestProcessStateChanged);
                selected.Add(VirtualBoxGuestProcessEventType.OnGuestProcessInputNotify);
                selected.Add(VirtualBoxGuestProcessEventType.OnGuestProcessOutput);
            }
            else
            {
                foreach (var eventType in eventTypes)
                {
                    if (!Enum.IsDefined(typeof(VirtualBoxGuestProcessEventType), eventType))
                        throw new ArgumentOutOfRangeException(nameof(eventTypes), eventType, "The event type is not a supported guest-process notification.");
                    if (selected.Contains(eventType))
                        throw new ArgumentException("Guest-process event types cannot contain duplicates.", nameof(eventTypes));
                    selected.Add(eventType);
                }
                if (selected.Count == 0) throw new ArgumentException("At least one guest-process event type is required.", nameof(eventTypes));
            }

            var subscribe = _subscribeEvents ?? throw new NotSupportedException("Guest-process event subscriptions are unavailable for this process handle.");
            var subscription = subscribe(selected.AsReadOnly());
            (_children ??= new List<IDisposable>()).Add(subscription);
            return subscription;
        }
    }

    private static IReadOnlyList<string> Snapshot(IReadOnlyList<string> values)
    {
        var copy = new string[values.Count];
        for (var index = 0; index < values.Count; index++) copy[index] = values[index];
        return Array.AsReadOnly(copy);
    }

    /// <summary>Reads bytes from a captured standard-output or standard-error pipe.</summary>
    public byte[] ReadOutput(VirtualBoxGuestProcessStreamHandle stream, uint bytesToRead, uint timeoutMilliseconds = 30000)
    {
        if (stream != VirtualBoxGuestProcessStreamHandle.StandardOutput && stream != VirtualBoxGuestProcessStreamHandle.StandardError)
            throw new ArgumentOutOfRangeException(nameof(stream), "Only standard output and standard error can be read.");
        if (bytesToRead == 0) throw new ArgumentOutOfRangeException(nameof(bytesToRead), "The requested read size must be greater than zero.");
        lock (_sync) { ThrowIfDisposed(); return (_readOutput ?? throw new NotSupportedException("Guest process output reads are unavailable for this process."))(stream, bytesToRead, timeoutMilliseconds); }
    }

    /// <summary>Writes all supplied bytes to standard input, optionally sending EOF after the data.</summary>
    public uint WriteInput(byte[] contents, bool endOfFile = false, uint timeoutMilliseconds = 30000, uint bufferSize = 65536)
    {
        if (contents is null) throw new ArgumentNullException(nameof(contents));
        if (bufferSize == 0) throw new ArgumentOutOfRangeException(nameof(bufferSize), "The write buffer size must be greater than zero.");
        lock (_sync)
        {
            ThrowIfDisposed();
            var write = _writeInput ?? throw new NotSupportedException("Guest process standard-input writes are unavailable for this process.");
            uint totalWritten = 0;
            var offset = 0;
            while (offset < contents.Length)
            {
                var count = (int)Math.Min((ulong)bufferSize, (ulong)(contents.Length - offset));
                var chunk = new byte[count];
                Buffer.BlockCopy(contents, offset, chunk, 0, count);
                var written = write(chunk, false, timeoutMilliseconds);
                if (written == 0) throw new InvalidOperationException("The guest process accepted zero bytes before the input buffer was fully written.");
                if (written > (uint)count) throw new InvalidOperationException("The guest process reported more bytes written than were supplied.");
                offset = checked(offset + (int)written);
                totalWritten = checked(totalWritten + written);
            }
            if (endOfFile)
            {
                var written = write(Array.Empty<byte>(), true, timeoutMilliseconds);
                if (written != 0) throw new InvalidOperationException("An EOF-only write unexpectedly reported data bytes written.");
            }
            return totalWritten;
        }
    }

    /// <summary>Requests immediate termination of the guest process.</summary>
    public void Terminate() { lock (_sync) { ThrowIfDisposed(); _terminate(); } }

    private void ThrowIfDisposed()
    { if (_lease is null) throw new ObjectDisposedException(nameof(VirtualBoxGuestProcess)); }

    public void Dispose()
    {
        IDisposable? lease; IDisposable[] children;
        lock (_sync) { lease = _lease; _lease = null; children = _children?.ToArray() ?? Array.Empty<IDisposable>(); _children = null; }
        if (lease is null) return;
        Exception? failure = null;
        foreach (var child in children) { try { child.Dispose(); } catch (Exception ex) { failure ??= ex; } }
        try { lease.Dispose(); } catch (Exception ex) { failure ??= ex; }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
