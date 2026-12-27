using System;

namespace VirtualBox.Runtime;

/// <summary>Owns an authenticated IGuestSession COM reference and closes it exactly once.</summary>
public sealed class VirtualBoxGuestSession : IDisposable
{
    private readonly object _sync = new object();
    private IDisposable? _lease;
    private readonly Action _close;
    private readonly Func<VirtualBoxGuestSessionInformation> _getInformation;
    private readonly Func<string, bool>? _fileExists;
    private readonly Func<string, bool>? _directoryExists;
    private readonly Func<string, long>? _getFileSize;
    private readonly Func<string, long>? _getFreeSpace;
    private Action? _onDisposed;

    internal VirtualBoxGuestSession(IDisposable lease, Action close,
        Func<VirtualBoxGuestSessionInformation> getInformation,
        Func<string, bool>? fileExists = null, Func<string, bool>? directoryExists = null, Func<string, long>? getFileSize = null, Func<string, long>? getFreeSpace = null)
    {
        _lease = lease ?? throw new ArgumentNullException(nameof(lease));
        _close = close ?? throw new ArgumentNullException(nameof(close));
        _getInformation = getInformation ?? throw new ArgumentNullException(nameof(getInformation));
        _fileExists = fileExists;
        _directoryExists = directoryExists;
        _getFileSize = getFileSize;
        _getFreeSpace = getFreeSpace;
    }

    /// <summary>Reads the authenticated guest-session identity and status.</summary>
    public VirtualBoxGuestSessionInformation GetInformation()
    { lock (_sync) { ThrowIfDisposed(); return _getInformation(); } }

    /// <summary>Checks whether a file exists in the guest filesystem, following symbolic links.</summary>
    public bool FileExists(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_fileExists ?? throw new NotSupportedException("Guest file queries are unavailable for this session."))(path); }
    }

    /// <summary>Checks whether a directory exists in the guest filesystem, following symbolic links.</summary>
    public bool DirectoryExists(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest directory path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_directoryExists ?? throw new NotSupportedException("Guest directory queries are unavailable for this session."))(path); }
    }

    /// <summary>Gets the size of a file in the guest filesystem, following symbolic links.</summary>
    public long GetFileSize(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest file path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_getFileSize ?? throw new NotSupportedException("Guest file-size queries are unavailable for this session."))(path); }
    }

    /// <summary>Gets free bytes on the guest filesystem containing the specified path (VirtualBox 7.0+).</summary>
    public long GetFreeSpace(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A guest filesystem path is required.", nameof(path));
        lock (_sync) { ThrowIfDisposed(); return (_getFreeSpace ?? throw new NotSupportedException("Guest filesystem free-space queries require VirtualBox 7.0 or later."))(path); }
    }

    private void ThrowIfDisposed()
    { if (_lease is null) throw new ObjectDisposedException(nameof(VirtualBoxGuestSession)); }

    internal void AttachOnDisposed(Action callback)
    { lock (_sync) { ThrowIfDisposed(); _onDisposed = callback; } }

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
