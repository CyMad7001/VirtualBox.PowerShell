using System;

namespace VirtualBox.Runtime;

/// <summary>Owns an authenticated IGuestSession COM reference and closes it exactly once.</summary>
public sealed class VirtualBoxGuestSession : IDisposable
{
    private readonly object _sync=new object();
    private IDisposable? _lease;
    private readonly Action _close;
    private readonly Func<VirtualBoxGuestSessionInformation> _getInformation;
    private Action? _onDisposed;

    internal VirtualBoxGuestSession(IDisposable lease,Action close,Func<VirtualBoxGuestSessionInformation> getInformation)
    { _lease=lease??throw new ArgumentNullException(nameof(lease));_close=close??throw new ArgumentNullException(nameof(close));_getInformation=getInformation??throw new ArgumentNullException(nameof(getInformation)); }

    /// <summary>Reads the authenticated guest-session identity and status.</summary>
    public VirtualBoxGuestSessionInformation GetInformation()
    {lock(_sync){if(_lease is null)throw new ObjectDisposedException(nameof(VirtualBoxGuestSession));return _getInformation();}}

    internal void AttachOnDisposed(Action callback)
    {lock(_sync){if(_lease is null)throw new ObjectDisposedException(nameof(VirtualBoxGuestSession));_onDisposed=callback;}}

    public void Close()=>Dispose();

    public void Dispose()
    {
        IDisposable? lease;Action? callback;
        lock(_sync){lease=_lease;_lease=null;callback=_onDisposed;_onDisposed=null;}
        if(lease is null)return;
        Exception? failure=null;
        try{_close();}catch(Exception ex){failure=ex;}
        try{lease.Dispose();}catch(Exception ex){failure??=ex;}
        try{callback?.Invoke();}catch(Exception ex){failure??=ex;}
        if(failure is not null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}
