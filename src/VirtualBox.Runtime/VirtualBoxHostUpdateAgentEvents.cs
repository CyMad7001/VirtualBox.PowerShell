using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

/// <summary>Event categories emitted by VirtualBox 7.x host update agents.</summary>
public enum VirtualBoxHostUpdateAgentEventType
{
    OnUpdateAgentAvailable = 112,
    OnUpdateAgentError = 113,
    OnUpdateAgentSettingsChanged = 114,
    OnUpdateAgentStateChanged = 115
}

/// <summary>An immutable update-agent event and its category-specific payload.</summary>
public sealed class VirtualBoxHostUpdateAgentEvent
{
    internal VirtualBoxHostUpdateAgentEvent(VirtualBoxHostUpdateAgentEventType type,
        string? attributeHint = null, string? errorMessage = null, int? errorCode = null,
        string? version = null, int? channel = null, int? severity = null,
        string? downloadUrl = null, string? webUrl = null, string? releaseNotes = null, int? state = null)
    {
        Type = type; AttributeHint = attributeHint; ErrorMessage = errorMessage; ErrorCode = errorCode;
        Version = version; Channel = channel; Severity = severity; DownloadUrl = downloadUrl;
        WebUrl = webUrl; ReleaseNotes = releaseNotes; State = state;
    }

    public VirtualBoxHostUpdateAgentEventType Type { get; }
    public string? AttributeHint { get; }
    public string? ErrorMessage { get; }
    /// <summary>Raw IPRT-style error code supplied by VirtualBox.</summary>
    public int? ErrorCode { get; }
    public string? Version { get; }
    /// <summary>Raw VirtualBox UpdateChannel value.</summary>
    public int? Channel { get; }
    /// <summary>Raw VirtualBox UpdateSeverity value.</summary>
    public int? Severity { get; }
    public string? DownloadUrl { get; }
    public string? WebUrl { get; }
    public string? ReleaseNotes { get; }
    /// <summary>Raw VirtualBox UpdateState value.</summary>
    public int? State { get; }
}

/// <summary>Owns an event listener registered with a host update-agent event source.</summary>
public sealed class VirtualBoxHostUpdateAgentEventSubscription : IDisposable
{
    private readonly object _sync = new object();
    private IDisposable? _source;
    private IDisposable? _listener;
    private IDisposable? _pointer;
    private readonly Func<int, VirtualBoxHostUpdateAgentEvent?> _wait;
    private readonly Action _unregister;

    internal VirtualBoxHostUpdateAgentEventSubscription(IDisposable source, IDisposable listener, IDisposable pointer,
        Func<int, VirtualBoxHostUpdateAgentEvent?> wait, Action unregister)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _listener = listener ?? throw new ArgumentNullException(nameof(listener));
        _pointer = pointer ?? throw new ArgumentNullException(nameof(pointer));
        _wait = wait ?? throw new ArgumentNullException(nameof(wait));
        _unregister = unregister ?? throw new ArgumentNullException(nameof(unregister));
    }

    /// <summary>Waits for one event, returning null when the timeout expires.</summary>
    public VirtualBoxHostUpdateAgentEvent? WaitForEvent(uint timeoutMilliseconds = 30000)
    {
        if (timeoutMilliseconds > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds));
        lock (_sync)
        {
            if (_source is null) throw new ObjectDisposedException(nameof(VirtualBoxHostUpdateAgentEventSubscription));
            return _wait((int)timeoutMilliseconds);
        }
    }

    public void Dispose()
    {
        IDisposable? source; IDisposable? listener; IDisposable? pointer;
        lock (_sync) { source = _source; _source = null; listener = _listener; _listener = null; pointer = _pointer; _pointer = null; }
        if (source is null) return;
        Exception? failure = null;
        try { _unregister(); } catch (Exception ex) { failure = ex; }
        try { pointer?.Dispose(); } catch (Exception ex) { failure ??= ex; }
        try { listener?.Dispose(); } catch (Exception ex) { failure ??= ex; }
        try { source.Dispose(); } catch (Exception ex) { failure ??= ex; }
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
}

/// <summary>Subscribes to typed VirtualBox 7.x host update-agent events.</summary>
public static partial class VirtualBoxHostUpdateAgentExtensions
{
    /// <summary>Registers a listener for selected host update-agent events.</summary>
    /// <exception cref="NotSupportedException">VirtualBox 6.1 does not expose update agents.</exception>
    public static VirtualBoxHostUpdateAgentEventSubscription SubscribeToHostUpdateAgentEvents(
        this VirtualBoxConnection connection, VirtualBoxHostUpdateAgentKind kind,
        IReadOnlyCollection<VirtualBoxHostUpdateAgentEventType> eventTypes)
    {
        if (connection is null) throw new ArgumentNullException(nameof(connection));
        if (eventTypes is null) throw new ArgumentNullException(nameof(eventTypes));
        if (eventTypes.Count == 0) throw new ArgumentException("At least one event type must be selected.", nameof(eventTypes));
        var values = new HashSet<VirtualBoxHostUpdateAgentEventType>();
        foreach (var eventType in eventTypes)
        {
            if (!Enum.IsDefined(typeof(VirtualBoxHostUpdateAgentEventType), eventType)) throw new ArgumentOutOfRangeException(nameof(eventTypes));
            values.Add(eventType);
        }
        if (values.Count != eventTypes.Count) throw new ArgumentException("Event types must be unique.", nameof(eventTypes));
        return WithHostAgent(connection, kind,
            agent => CreateSubscription<VirtualBox.Interop.V7_0_6.IUpdateAgent, VirtualBox.Interop.V7_0_6.IEventSource, VirtualBox.Interop.V7_0_6.IEventListener, VirtualBox.Interop.V7_0_6.IEvent>(
                agent, a => { var hr = a.EventSource(out var p); return (hr, p); },
                s => { var hr = s.CreateListener(out var p); return (hr, p); },
                (s,l,events,active) => s.RegisterListener(l,events,active),
                (s,l,timeout) => { var hr = s.GetEvent(l,timeout,out var p); return (hr,p); },
                (s,l,e) => s.EventProcessed(l,e), (s,l) => s.UnregisterListener(l),
                e => { var hr = e.Type(out var t); return (hr,(int)t); },
                (e,t) => ReadEvent(e,t,
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_0_6.IUpdateAgentSettingsChangedEvent>(),
                    x => { var hr=x.AttributeHint(out var p); return (hr,p); },
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_0_6.IUpdateAgentErrorEvent>(),
                    x => { var hr=x.Msg(out var p); return (hr,p); }, x => { var hr=x.RcError(out var v); return (hr,v); },
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_0_6.IUpdateAgentAvailableEvent>(),
                    x => { var hr=x.Version(out var p); return (hr,p); }, x => { var hr=x.Channel(out var v); return (hr,(int)v); }, x => { var hr=x.Severity(out var v); return (hr,(int)v); },
                    x => { var hr=x.DownloadURL(out var p); return (hr,p); }, x => { var hr=x.WebURL(out var p); return (hr,p); }, x => { var hr=x.ReleaseNotes(out var p); return (hr,p); },
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_0_6.IUpdateAgentStateChangedEvent>(),
                    x => { var hr=x.State(out var v); return (hr,(int)v); } ), values));
            agent => CreateSubscription<VirtualBox.Interop.V7_1_8.IUpdateAgent, VirtualBox.Interop.V7_1_8.IEventSource, VirtualBox.Interop.V7_1_8.IEventListener, VirtualBox.Interop.V7_1_8.IEvent>(
                agent, a => { var hr = a.EventSource(out var p); return (hr, p); },
                s => { var hr = s.CreateListener(out var p); return (hr, p); },
                (s,l,events,active) => s.RegisterListener(l,events,active),
                (s,l,timeout) => { var hr = s.GetEvent(l,timeout,out var p); return (hr,p); },
                (s,l,e) => s.EventProcessed(l,e), (s,l) => s.UnregisterListener(l),
                e => { var hr = e.Type(out var t); return (hr,(int)t); },
                (e,t) => ReadEvent(e,t,
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_1_8.IUpdateAgentSettingsChangedEvent>(), x => { var hr=x.AttributeHint(out var p); return (hr,p); },
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_1_8.IUpdateAgentErrorEvent>(), x => { var hr=x.Msg(out var p); return (hr,p); }, x => { var hr=x.RcError(out var v); return (hr,v); },
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_1_8.IUpdateAgentAvailableEvent>(), x => { var hr=x.Version(out var p); return (hr,p); }, x => { var hr=x.Channel(out var v); return (hr,(int)v); }, x => { var hr=x.Severity(out var v); return (hr,(int)v); },
                    x => { var hr=x.DownloadURL(out var p); return (hr,p); }, x => { var hr=x.WebURL(out var p); return (hr,p); }, x => { var hr=x.ReleaseNotes(out var p); return (hr,p); },
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_1_8.IUpdateAgentStateChangedEvent>(), x => { var hr=x.State(out var v); return (hr,(int)v); }), values));
            agent => CreateSubscription<VirtualBox.Interop.V7_2_24.IUpdateAgent, VirtualBox.Interop.V7_2_24.IEventSource, VirtualBox.Interop.V7_2_24.IEventListener, VirtualBox.Interop.V7_2_24.IEvent>(
                agent, a => { var hr = a.EventSource(out var p); return (hr, p); },
                s => { var hr = s.CreateListener(out var p); return (hr, p); },
                (s,l,events,active) => s.RegisterListener(l,events,active),
                (s,l,timeout) => { var hr = s.GetEvent(l,timeout,out var p); return (hr,p); },
                (s,l,e) => s.EventProcessed(l,e), (s,l) => s.UnregisterListener(l),
                e => { var hr = e.Type(out var t); return (hr,(int)t); },
                (e,t) => ReadEvent(e,t,
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_2_24.IUpdateAgentSettingsChangedEvent>(), x => { var hr=x.AttributeHint(out var p); return (hr,p); },
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_2_24.IUpdateAgentErrorEvent>(), x => { var hr=x.Msg(out var p); return (hr,p); }, x => { var hr=x.RcError(out var v); return (hr,v); },
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_2_24.IUpdateAgentAvailableEvent>(), x => { var hr=x.Version(out var p); return (hr,p); }, x => { var hr=x.Channel(out var v); return (hr,(int)v); }, x => { var hr=x.Severity(out var v); return (hr,(int)v); },
                    x => { var hr=x.DownloadURL(out var p); return (hr,p); }, x => { var hr=x.WebURL(out var p); return (hr,p); }, x => { var hr=x.ReleaseNotes(out var p); return (hr,p); },
                    evt => evt.QueryInterface<VirtualBox.Interop.V7_2_24.IUpdateAgentStateChangedEvent>(), x => { var hr=x.State(out var v); return (hr,(int)v); }), values));
    }

    private static VirtualBoxHostUpdateAgentEventSubscription CreateSubscription<TAgent,TSource,TListener,TEvent>(
        TAgent agent, Func<TAgent,(int Result,IntPtr Pointer)> getSource,
        Func<TSource,(int Result,IntPtr Pointer)> createListener, Func<TSource,IntPtr,IntPtr,int,int> register,
        Func<TSource,IntPtr,int,(int Result,IntPtr Pointer)> getEvent, Func<TSource,IntPtr,IntPtr,int> processed,
        Func<TSource,IntPtr,int> unregister, Func<TEvent,(int Result,int Type)> getType,
        Func<ComObjectLease<TEvent>,int,VirtualBoxHostUpdateAgentEvent> readPayload,
        IReadOnlyCollection<VirtualBoxHostUpdateAgentEventType> types)
        where TAgent:class where TSource:class where TListener:class where TEvent:class
    {
        var result=getSource(agent); var source=Adopt<TSource>(result.Result,result.Pointer,"IUpdateAgent.EventSource");
        ComObjectLease<TListener>? listener=null; ComInterfacePointerHandle? pointer=null; var registered=false;
        try
        {
            var created=createListener(source.Value); listener=Adopt<TListener>(created.Result,created.Pointer,"IEventSource.CreateListener");
            pointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(listener.Value,typeof(TListener)));
            var ids=new List<int>(types.Count); foreach(var type in types) ids.Add((int)type);
            using(var array=ComSafeArrayMarshaller.CreateInt32Array(ids)) HResult.ThrowIfFailed(register(source.Value,pointer.DangerousGetHandle(),array.DangerousGetHandle(),1),"IEventSource.RegisterListener");
            registered=true; var ownedListener=listener; var ownedPointer=pointer;
            return new VirtualBoxHostUpdateAgentEventSubscription(source,ownedListener,ownedPointer,timeout =>
            {
                var next=getEvent(source.Value,ownedPointer.DangerousGetHandle(),timeout);
                if(next.Pointer==IntPtr.Zero) { HResult.ThrowIfFailed(next.Result,"IEventSource.GetEvent"); return null; }
                using var eventLease=Adopt<TEvent>(next.Result,next.Pointer,"IEventSource.GetEvent");
                using var eventPointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(eventLease.Value,typeof(TEvent)));
                Exception? failure=null; VirtualBoxHostUpdateAgentEvent? value=null;
                try { var t=getType(eventLease.Value); HResult.ThrowIfFailed(t.Result,"IEvent.Type"); value=readPayload(eventLease,t.Type); }
                catch(Exception ex) { failure=ex; }
                try { HResult.ThrowIfFailed(processed(source.Value,ownedPointer.DangerousGetHandle(),eventPointer.DangerousGetHandle()),"IEventSource.EventProcessed"); }
                catch(Exception ex) { failure ??= ex; }
                if(failure is not null) throw failure;
                return value ?? throw new InvalidOperationException("The update-agent event payload reader returned null.");
            }, () => HResult.ThrowIfFailed(unregister(source.Value,ownedPointer.DangerousGetHandle()),"IEventSource.UnregisterListener"));
        }
        catch
        {
            if(registered && pointer is not null) { try { unregister(source.Value,pointer.DangerousGetHandle()); } catch { } }
            try { pointer?.Dispose(); } catch { } try { listener?.Dispose(); } catch { } try { source.Dispose(); } catch { } throw;
        }
    }

    private static ComObjectLease<T> Adopt<T>(int result,IntPtr pointer,string operation) where T:class
    {
        if(result<0) { if(pointer!=IntPtr.Zero) Marshal.Release(pointer); HResult.ThrowIfFailed(result,operation); }
        if(pointer==IntPtr.Zero) throw new InvalidOperationException(operation+" returned a null interface.");
        return ComObjectLease<T>.FromOwnedIUnknown(pointer);
    }

    private static string ReadString(Func<(int Result,IntPtr Pointer)> getter,string operation)
    {
        var result=getter(); if(result.Result<0) { if(result.Pointer!=IntPtr.Zero) BStrHandle.FromOwned(result.Pointer).Dispose(); HResult.ThrowIfFailed(result.Result,operation); }
        using var value=BStrHandle.FromOwned(result.Pointer); return value.ToManagedString();
    }

    private static VirtualBoxHostUpdateAgentEvent ReadEvent<TEvent,TSettings,TError,TAvailable,TState>(
        ComObjectLease<TEvent> e,int eventId,
        Func<ComObjectLease<TEvent>,ComObjectLease<TSettings>> querySettings,Func<TSettings,(int Result,IntPtr Pointer)> hint,
        Func<ComObjectLease<TEvent>,ComObjectLease<TError>> queryError,Func<TError,(int Result,IntPtr Pointer)> message,Func<TError,(int Result,int Value)> code,
        Func<ComObjectLease<TEvent>,ComObjectLease<TAvailable>> queryAvailable,Func<TAvailable,(int Result,IntPtr Pointer)> version,
        Func<TAvailable,(int Result,int Value)> channel,Func<TAvailable,(int Result,int Value)> severity,
        Func<TAvailable,(int Result,IntPtr Pointer)> download,Func<TAvailable,(int Result,IntPtr Pointer)> web,
        Func<TAvailable,(int Result,IntPtr Pointer)> notes,
        Func<ComObjectLease<TEvent>,ComObjectLease<TState>> queryState,Func<TState,(int Result,int Value)> getState)
        where TEvent:class where TSettings:class where TError:class where TAvailable:class where TState:class
    {
        var type=(VirtualBoxHostUpdateAgentEventType)eventId;
        switch(type)
        {
            case VirtualBoxHostUpdateAgentEventType.OnUpdateAgentSettingsChanged:
                using(var settings=querySettings(e))
                    return new VirtualBoxHostUpdateAgentEvent(type,attributeHint:ReadString(()=>hint(settings.Value),"IUpdateAgentSettingsChangedEvent.AttributeHint"));
            case VirtualBoxHostUpdateAgentEventType.OnUpdateAgentError:
                using(var error=queryError(e))
                {
                    var msg=ReadString(()=>message(error.Value),"IUpdateAgentErrorEvent.Msg");
                    var rc=code(error.Value); HResult.ThrowIfFailed(rc.Result,"IUpdateAgentErrorEvent.RcError");
                    return new VirtualBoxHostUpdateAgentEvent(type,errorMessage:msg,errorCode:rc.Value);
                }
            case VirtualBoxHostUpdateAgentEventType.OnUpdateAgentAvailable:
                using(var available=queryAvailable(e))
                {
                    var ver=ReadString(()=>version(available.Value),"IUpdateAgentAvailableEvent.Version");
                    var ch=channel(available.Value); HResult.ThrowIfFailed(ch.Result,"IUpdateAgentAvailableEvent.Channel");
                    var sev=severity(available.Value); HResult.ThrowIfFailed(sev.Result,"IUpdateAgentAvailableEvent.Severity");
                    var dl=ReadString(()=>download(available.Value),"IUpdateAgentAvailableEvent.DownloadURL");
                    var wu=ReadString(()=>web(available.Value),"IUpdateAgentAvailableEvent.WebURL");
                    var rn=ReadString(()=>notes(available.Value),"IUpdateAgentAvailableEvent.ReleaseNotes");
                    return new VirtualBoxHostUpdateAgentEvent(type,version:ver,channel:ch.Value,severity:sev.Value,downloadUrl:dl,webUrl:wu,releaseNotes:rn);
                }
            case VirtualBoxHostUpdateAgentEventType.OnUpdateAgentStateChanged:
                using(var state=queryState(e))
                {
                    var st=getState(state.Value); HResult.ThrowIfFailed(st.Result,"IUpdateAgentStateChangedEvent.State");
                    return new VirtualBoxHostUpdateAgentEvent(type,state:st.Value);
                }
            default: throw new NotSupportedException("Unsupported update-agent event type: "+eventId);
        }
    }

}
