using System;
using System.Runtime.InteropServices;
using System.Threading;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

public sealed class VirtualBoxProgress : IDisposable
{
    private IProgress? _progress;
    private ISession? _session;
    private Action? _releaseSessionAction;

    internal VirtualBoxProgress(IProgress progress, ISession? session = null, Action? releaseSessionAction = null)
    {
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _session = session;
        _releaseSessionAction = releaseSessionAction;
    }

    public uint Percent
    {
        get
        {
            HResult.ThrowIfFailed(Raw.Percent(out var value), "IProgress.Percent");
            return value;
        }
    }

    public bool IsCompleted
    {
        get
        {
            HResult.ThrowIfFailed(Raw.Completed(out var value), "IProgress.Completed");
            return value != 0;
        }
    }

    public string Description
    {
        get
        {
            HResult.ThrowIfFailed(Raw.Description(out var pointer), "IProgress.Description");
            using var value = BStrHandle.FromOwned(pointer);
            return value.ToManagedString();
        }
    }

    public void WaitForCompletion(int timeoutMilliseconds = -1)
    {
        HResult.ThrowIfFailed(Raw.WaitForCompletion(timeoutMilliseconds), "IProgress.WaitForCompletion");
        HResult.ThrowIfFailed(Raw.Completed(out var completed), "IProgress.Completed");
        if (completed == 0) throw new TimeoutException($"VirtualBox operation did not complete within {timeoutMilliseconds} ms.");
        try
        {
            HResult.ThrowIfFailed(Raw.ResultCode(out var resultCode), "IProgress.ResultCode");
            HResult.ThrowIfFailed(resultCode, "VirtualBox asynchronous operation");
        }
        finally { ReleaseSession(); }
    }

    public void Cancel() => HResult.ThrowIfFailed(Raw.Cancel(), "IProgress.Cancel");

    public void Dispose()
    {
        try
        {
            if (_session is not null && _progress is not null && !IsCompleted)
                WaitForCompletion(-1);
            else
                ReleaseSession();
        }
        finally
        {
            ReleaseSession();
            var progress = Interlocked.Exchange(ref _progress, null);
            ComObjectMarshaller.Release(progress);
        }
    }

    private IProgress Raw => _progress ?? throw new ObjectDisposedException(nameof(VirtualBoxProgress));

    private void ReleaseSession()
    {
        var releaseAction = Interlocked.Exchange(ref _releaseSessionAction, null);
        try { releaseAction?.Invoke(); }
        finally
        {
            var session = Interlocked.Exchange(ref _session, null);
            ComObjectMarshaller.Release(session);
        }
    }
}
