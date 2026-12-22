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

    public void WaitForCompletion(int timeoutMilliseconds = -1) =>
        WaitForCompletion(Raw, timeoutMilliseconds);

    public void Cancel() => HResult.ThrowIfFailed(Raw.Cancel(), "IProgress.Cancel");

    public void Dispose()
    {
        var progress = Interlocked.Exchange(ref _progress, null);
        try
        {
            // Keep the operation session alive until the progress COM object has
            // been released. VirtualBox's own VBoxManage client follows this
            // order: it drops the operation progress reference before unlocking
            // the session. Unlocking first can leave VBoxHeadless holding the VM
            // lock after SaveState has reported completion (notably on 6.1).
            if (_session is not null && progress is not null)
            {
                HResult.ThrowIfFailed(progress.Completed(out var completed), "IProgress.Completed");
                if (completed == 0)
                    WaitForCompletion(progress, -1);
            }
        }
        finally
        {
            ReleaseProgressThenSession(
                () => ComObjectMarshaller.Release(progress),
                ReleaseSession);
        }
    }

    internal static void ReleaseProgressThenSession(Action releaseProgress, Action releaseSession)
    {
        if (releaseProgress is null) throw new ArgumentNullException(nameof(releaseProgress));
        if (releaseSession is null) throw new ArgumentNullException(nameof(releaseSession));

        try { releaseProgress(); }
        finally { releaseSession(); }
    }

    private static void WaitForCompletion(IProgress progress, int timeoutMilliseconds)
    {
        HResult.ThrowIfFailed(progress.WaitForCompletion(timeoutMilliseconds), "IProgress.WaitForCompletion");
        HResult.ThrowIfFailed(progress.Completed(out var completed), "IProgress.Completed");
        if (completed == 0)
            throw new TimeoutException($"VirtualBox operation did not complete within {timeoutMilliseconds} ms.");

        HResult.ThrowIfFailed(progress.ResultCode(out var resultCode), "IProgress.ResultCode");
        HResult.ThrowIfFailed(resultCode, "VirtualBox asynchronous operation");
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
