using System;
using System.Runtime.InteropServices;
using System.Threading;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

public sealed class VirtualBoxProgress : IDisposable
{
    private readonly object _lifetimeSync = new object();
    private IProgress? _progress;
    private ISession? _session;
    private Action? _releaseSessionAction;
    private Action? _completionAction;
    private readonly bool _waitForCompletionOnDispose;

    internal VirtualBoxProgress(IProgress progress, ISession? session = null, Action? releaseSessionAction = null, Action? completionAction = null, bool waitForCompletionOnDispose = false)
    {
        _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        _session = session;
        _releaseSessionAction = releaseSessionAction;
        _completionAction = completionAction;
        _waitForCompletionOnDispose = waitForCompletionOnDispose;
    }

    /// <summary>
    /// Queries this operation for a generated, release-matched progress COM interface
    /// and returns an independently owned lease.
    /// </summary>
    /// <typeparam name="TInterface">A generated COM interface with an explicit Guid attribute.</typeparam>
    /// <remarks>
    /// The returned lease must be disposed. This lease does not extend the associated session lifetime;
    /// keep this progress wrapper alive while invoking progress operations.
    /// </remarks>
    public ComObjectLease<TInterface> GetInterface<TInterface>() where TInterface : class
    {
        lock (_lifetimeSync)
        {
            var progress = _progress ?? throw new ObjectDisposedException(nameof(VirtualBoxProgress));
            var pointer = ComObjectMarshaller.GetInterfacePointer(progress, typeof(TInterface));
            var typedInterface = ComObjectMarshaller.FromOwnedIUnknown<TInterface>(pointer);
            return new ComObjectLease<TInterface>(typedInterface);
        }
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
        WaitForCompletion(Raw, timeoutMilliseconds);
        NotifyCompletion();
    }

    public void Cancel() => HResult.ThrowIfFailed(Raw.Cancel(), "IProgress.Cancel");

    public void Dispose()
    {
        IProgress? progress;
        lock (_lifetimeSync)
        {
            progress = _progress;
            _progress = null;
        }
        try
        {
            // Keep the operation session alive until the progress COM object has
            // been released. VirtualBox's own VBoxManage client follows this
            // order: it drops the operation progress reference before unlocking
            // the session. Unlocking first can leave VBoxHeadless holding the VM
            // lock after SaveState has reported completion (notably on 6.1).
            if (progress is not null && (_session is not null || _waitForCompletionOnDispose))
            {
                HResult.ThrowIfFailed(progress.Completed(out var completed), "IProgress.Completed");
                if (completed == 0)
                    WaitForCompletion(progress, -1);
                NotifyCompletion();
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

    private void NotifyCompletion()
    {
        var completionAction = Interlocked.Exchange(ref _completionAction, null);
        completionAction?.Invoke();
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
