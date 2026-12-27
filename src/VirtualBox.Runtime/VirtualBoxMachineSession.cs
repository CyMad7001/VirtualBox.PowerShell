using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

/// <summary>Owns a shared machine lock and its live console/guest interfaces.</summary>
public sealed class VirtualBoxMachineSession : IDisposable
{
    private readonly object _sync=new object();
    private IDisposable[]? _leases;
    private readonly Action _unlock;
    private readonly Func<VirtualBoxGuestInformation> _getGuestInformation;

    internal VirtualBoxMachineSession(IDisposable[] leases,Action unlock,Func<VirtualBoxGuestInformation> getGuestInformation)
    { _leases=leases??throw new ArgumentNullException(nameof(leases));_unlock=unlock??throw new ArgumentNullException(nameof(unlock));_getGuestInformation=getGuestInformation??throw new ArgumentNullException(nameof(getGuestInformation)); }

    /// <summary>Reads the live guest OS and Guest Additions information.</summary>
    public VirtualBoxGuestInformation GetGuestInformation()
    { lock(_sync){if(_leases is null)throw new ObjectDisposedException(nameof(VirtualBoxMachineSession));return _getGuestInformation();} }

    public void Dispose()
    {
        IDisposable[]? leases;
        lock(_sync){leases=_leases;_leases=null;}
        if(leases is null)return;
        Exception? failure=null;
        try{_unlock();}catch(Exception ex){failure=ex;}
        for(var i=0;i<leases.Length;i++)
        { try{leases[i].Dispose();}catch(Exception ex){failure??=ex;} }
        if(failure is not null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    internal static VirtualBoxMachineSession Open(VirtualBoxMachine machine)
    {
        if(machine is null)throw new ArgumentNullException(nameof(machine));
        var interop=machine.SessionInteropNamespace;
        var version=interop switch
        {
            "VirtualBox.Interop.V6_1_4"=>"6.1.4",
            "VirtualBox.Interop.V7_0_6"=>"7.0.6",
            "VirtualBox.Interop.V7_1_8"=>"7.1.8",
            "VirtualBox.Interop.V7_2_24"=>"7.2.24",
            _=>throw new NotSupportedException($"No guest-session adapter is registered for '{interop}'.")
        };
        switch(interop)
        {
            case "VirtualBox.Interop.V6_1_4":return OpenForRelease<VirtualBox.Interop.V6_1_4.IVirtualBoxClient,VirtualBox.Interop.V6_1_4.IMachine,VirtualBox.Interop.V6_1_4.ISession,VirtualBox.Interop.V6_1_4.IConsole,VirtualBox.Interop.V6_1_4.IGuest>(machine,version,c=>{var hr=c.Session(out var p);return(hr,p);},(m,p)=>m.LockMachine(p,VirtualBox.Interop.V6_1_4.LockType.Shared),s=>{var hr=s.Console(out var p);return(hr,p);},c=>{var hr=c.Guest(out var p);return(hr,p);},g=>ReadGuestInformation(g,x=>{var hr=x.OSTypeId(out var v);return(hr,v);},x=>{var hr=x.AdditionsVersion(out var v);return(hr,v);},x=>{var hr=x.AdditionsRevision(out var v);return(hr,v);},x=>{var hr=x.AdditionsRunLevel(out var v);return(hr,v.ToString());}),s=>s.UnlockMachine());
            case "VirtualBox.Interop.V7_0_6":return OpenForRelease<VirtualBox.Interop.V7_0_6.IVirtualBoxClient,VirtualBox.Interop.V7_0_6.IMachine,VirtualBox.Interop.V7_0_6.ISession,VirtualBox.Interop.V7_0_6.IConsole,VirtualBox.Interop.V7_0_6.IGuest>(machine,version,c=>{var hr=c.Session(out var p);return(hr,p);},(m,p)=>m.LockMachine(p,VirtualBox.Interop.V7_0_6.LockType.Shared),s=>{var hr=s.Console(out var p);return(hr,p);},c=>{var hr=c.Guest(out var p);return(hr,p);},g=>ReadGuestInformation(g,x=>{var hr=x.OSTypeId(out var v);return(hr,v);},x=>{var hr=x.AdditionsVersion(out var v);return(hr,v);},x=>{var hr=x.AdditionsRevision(out var v);return(hr,v);},x=>{var hr=x.AdditionsRunLevel(out var v);return(hr,v.ToString());}),s=>s.UnlockMachine());
            case "VirtualBox.Interop.V7_1_8":return OpenForRelease<VirtualBox.Interop.V7_1_8.IVirtualBoxClient,VirtualBox.Interop.V7_1_8.IMachine,VirtualBox.Interop.V7_1_8.ISession,VirtualBox.Interop.V7_1_8.IConsole,VirtualBox.Interop.V7_1_8.IGuest>(machine,version,c=>{var hr=c.Session(out var p);return(hr,p);},(m,p)=>m.LockMachine(p,VirtualBox.Interop.V7_1_8.LockType.Shared),s=>{var hr=s.Console(out var p);return(hr,p);},c=>{var hr=c.Guest(out var p);return(hr,p);},g=>ReadGuestInformation(g,x=>{var hr=x.OSTypeId(out var v);return(hr,v);},x=>{var hr=x.AdditionsVersion(out var v);return(hr,v);},x=>{var hr=x.AdditionsRevision(out var v);return(hr,v);},x=>{var hr=x.AdditionsRunLevel(out var v);return(hr,v.ToString());}),s=>s.UnlockMachine());
            case "VirtualBox.Interop.V7_2_24":return OpenForRelease<VirtualBox.Interop.V7_2_24.IVirtualBoxClient,VirtualBox.Interop.V7_2_24.IMachine,VirtualBox.Interop.V7_2_24.ISession,VirtualBox.Interop.V7_2_24.IConsole,VirtualBox.Interop.V7_2_24.IGuest>(machine,version,c=>{var hr=c.Session(out var p);return(hr,p);},(m,p)=>m.LockMachine(p,VirtualBox.Interop.V7_2_24.LockType.Shared),s=>{var hr=s.Console(out var p);return(hr,p);},c=>{var hr=c.Guest(out var p);return(hr,p);},g=>ReadGuestInformation(g,x=>{var hr=x.OSTypeId(out var v);return(hr,v);},x=>{var hr=x.AdditionsVersion(out var v);return(hr,v);},x=>{var hr=x.AdditionsRevision(out var v);return(hr,v);},x=>{var hr=x.AdditionsRunLevel(out var v);return(hr,v.ToString());}),s=>s.UnlockMachine());
            default:throw new NotSupportedException($"No guest-session adapter is registered for '{interop}'.");
        }
    }

    private static VirtualBoxMachineSession OpenForRelease<TClient,TMachine,TSession,TConsole,TGuest>(VirtualBoxMachine machine,string version,
        Func<TClient,(int Result,IntPtr Pointer)> getSession,Func<TMachine,IntPtr,int> lockMachine,
        Func<TSession,(int Result,IntPtr Pointer)> getConsole,Func<TConsole,(int Result,IntPtr Pointer)> getGuest,
        Func<TGuest,VirtualBoxGuestInformation> readGuest,Func<TSession,int> unlock)
        where TClient:class where TMachine:class where TSession:class where TConsole:class where TGuest:class
    {
        using var client=VirtualBoxComActivation.CreateVirtualBoxClient(version);
        using var clientInterface=ComObjectLease<TClient>.FromObject(client.Raw);
        using var machineInterface=ComObjectLease<TMachine>.FromObject(machine.RawObject);
        var sessionResult=getSession(clientInterface.Value);
        ComObjectLease<TSession>? session=null;
        ComObjectLease<TConsole>? console=null;
        ComObjectLease<TGuest>? guest=null;
        var locked=false;
        IntPtr sessionInterfacePointer=IntPtr.Zero;
        try
        {
            session=AdoptGuestInterface<TSession>(sessionResult.Result,sessionResult.Pointer,"IVirtualBoxClient.Session");
            sessionInterfacePointer=Marshal.GetComInterfaceForObject(session.Value,typeof(TSession));
            HResult.ThrowIfFailed(lockMachine(machineInterface.Value,sessionInterfacePointer),"IMachine.LockMachine (Shared)");
            locked=true;
            var consoleResult=getConsole(session.Value);
            console=AdoptGuestInterface<TConsole>(consoleResult.Result,consoleResult.Pointer,"ISession.Console");
            var guestResult=getGuest(console.Value);
            guest=AdoptGuestInterface<TGuest>(guestResult.Result,guestResult.Pointer,"IConsole.Guest");
            var ownedGuest=guest!;var ownedConsole=console!;var ownedSession=session!;
            var wrapper=new VirtualBoxMachineSession(new IDisposable[]{ownedGuest,ownedConsole,ownedSession},
                ()=>HResult.ThrowIfFailed(unlock(ownedSession.Value),"ISession.UnlockMachine"),
                ()=>readGuest(ownedGuest.Value));
            guest=null;console=null;session=null;locked=false;
            return wrapper;
        }
        catch
        {
            if(locked&&session is not null){try{HResult.ThrowIfFailed(unlock(session.Value),"ISession.UnlockMachine");}catch{}}
            guest?.Dispose();console?.Dispose();session?.Dispose();throw;
        }
        finally{if(sessionInterfacePointer!=IntPtr.Zero)Marshal.Release(sessionInterfacePointer);}
    }

    private static VirtualBoxGuestInformation ReadGuestInformation<TGuest>(TGuest guest,
        Func<TGuest,(int Result,IntPtr Value)> getOsType,Func<TGuest,(int Result,IntPtr Value)> getVersion,
        Func<TGuest,(int Result,uint Value)> getRevision,Func<TGuest,(int Result,string Value)> getRunLevel)
    {
        var os=getOsType(guest);using var osType=BStrHandle.FromOwned(os.Value);HResult.ThrowIfFailed(os.Result,"IGuest.OSTypeId");
        var version=getVersion(guest);using var additions=BStrHandle.FromOwned(version.Value);HResult.ThrowIfFailed(version.Result,"IGuest.AdditionsVersion");
        var revision=getRevision(guest);HResult.ThrowIfFailed(revision.Result,"IGuest.AdditionsRevision");
        var level=getRunLevel(guest);HResult.ThrowIfFailed(level.Result,"IGuest.AdditionsRunLevel");
        return new VirtualBoxGuestInformation(osType.ToManagedString(),additions.ToManagedString(),revision.Value,level.Value);
    }

    private static ComObjectLease<T> AdoptGuestInterface<T>(int resultCode,IntPtr ownedPointer,string operation) where T:class
    {
        if(resultCode<0){if(ownedPointer!=IntPtr.Zero){using var abandoned=ComObjectLease<T>.FromOwnedIUnknown(ownedPointer);}HResult.ThrowIfFailed(resultCode,operation);}
        if(ownedPointer==IntPtr.Zero)throw new InvalidOperationException($"{operation} succeeded but returned a null interface pointer.");
        return ComObjectLease<T>.FromOwnedIUnknown(ownedPointer);
    }
}

public sealed partial class VirtualBoxMachine
{
    internal string SessionInteropNamespace => GetDispatchContext(Adapter).InteropNamespace;

    /// <summary>Opens a shared machine session for live guest and console operations.</summary>
    public VirtualBoxMachineSession OpenSession() => VirtualBoxMachineSession.Open(this);
}
