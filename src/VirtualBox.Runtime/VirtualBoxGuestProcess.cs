using System;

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

    internal VirtualBoxGuestProcess(IDisposable lease, Func<uint> getProcessId,
        Func<int> getStatus, Func<int> getExitCode, Func<uint, uint, int> waitFor, Action terminate)
    {
        _lease = lease ?? throw new ArgumentNullException(nameof(lease));
        _getProcessId = getProcessId ?? throw new ArgumentNullException(nameof(getProcessId));
        _getStatus = getStatus ?? throw new ArgumentNullException(nameof(getStatus));
        _getExitCode = getExitCode ?? throw new ArgumentNullException(nameof(getExitCode));
        _waitFor = waitFor ?? throw new ArgumentNullException(nameof(waitFor));
        _terminate = terminate ?? throw new ArgumentNullException(nameof(terminate));
    }

    /// <summary>Gets the process identifier assigned by the guest operating system.</summary>
    public uint ProcessId { get { lock (_sync) { ThrowIfDisposed(); return _getProcessId(); } } }

    /// <summary>Gets the VirtualBox ProcessStatus numeric value.</summary>
    public int Status { get { lock (_sync) { ThrowIfDisposed(); return _getStatus(); } } }

    /// <summary>Gets the process exit code. VirtualBox may reject this query before termination.</summary>
    public int ExitCode { get { lock (_sync) { ThrowIfDisposed(); return _getExitCode(); } } }

    /// <summary>Waits for the process to terminate; returns false if the timeout expires.</summary>
    public bool WaitForExit(uint timeoutMilliseconds = 30000)
    {
        lock (_sync) { ThrowIfDisposed(); return _waitFor(2, timeoutMilliseconds) == 2; }
    }

    /// <summary>Requests immediate termination of the guest process.</summary>
    public void Terminate() { lock (_sync) { ThrowIfDisposed(); _terminate(); } }

    private void ThrowIfDisposed()
    { if (_lease is null) throw new ObjectDisposedException(nameof(VirtualBoxGuestProcess)); }

    public void Dispose()
    {
        IDisposable? lease;
        lock (_sync) { lease = _lease; _lease = null; }
        lease?.Dispose();
    }
}
