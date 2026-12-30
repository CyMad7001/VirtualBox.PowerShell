using System;
using System.IO;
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
    private readonly Func<string,string,string,string,VirtualBoxGuestSession>? _createGuestSession;
    private readonly HashSet<VirtualBoxGuestSession> _guestSessions=new HashSet<VirtualBoxGuestSession>();

    internal VirtualBoxMachineSession(IDisposable[] leases,Action unlock,Func<VirtualBoxGuestInformation> getGuestInformation,
        Func<string,string,string,string,VirtualBoxGuestSession>? createGuestSession=null)
    { _leases=leases??throw new ArgumentNullException(nameof(leases));_unlock=unlock??throw new ArgumentNullException(nameof(unlock));_getGuestInformation=getGuestInformation??throw new ArgumentNullException(nameof(getGuestInformation));_createGuestSession=createGuestSession; }

    /// <summary>Creates an authenticated guest session. Its password is passed to COM and is not retained.</summary>
    public VirtualBoxGuestSession CreateGuestSession(string user,string password,string? domain,string sessionName)
    {
        if(string.IsNullOrWhiteSpace(user))throw new ArgumentException("A guest user name is required.",nameof(user));
        if(password is null)throw new ArgumentNullException(nameof(password));
        if(string.IsNullOrWhiteSpace(sessionName))throw new ArgumentException("A guest session name is required.",nameof(sessionName));
        lock(_sync)
        {
            if(_leases is null)throw new ObjectDisposedException(nameof(VirtualBoxMachineSession));
            if(_createGuestSession is null)throw new NotSupportedException("Guest-session creation is not available for this machine session.");
            var child=_createGuestSession(user,password,domain??string.Empty,sessionName);
            child.AttachOnDisposed(()=>{lock(_sync){_guestSessions.Remove(child);}});
            _guestSessions.Add(child);
            return child;
        }
    }

    /// <summary>Reads the live guest OS and Guest Additions information.</summary>
    public VirtualBoxGuestInformation GetGuestInformation()
    { lock(_sync){if(_leases is null)throw new ObjectDisposedException(nameof(VirtualBoxMachineSession));return _getGuestInformation();} }

    public void Dispose()
    {
        IDisposable[]? leases;VirtualBoxGuestSession[] children;
        lock(_sync)
        {
            leases=_leases;
            if(leases is null)return;
            _leases=null;
            children=new VirtualBoxGuestSession[_guestSessions.Count];
            _guestSessions.CopyTo(children);
            _guestSessions.Clear();
        }
        Exception? failure=null;
        foreach(var child in children){try{child.Dispose();}catch(Exception ex){failure??=ex;}}
        try{_unlock();}catch(Exception ex){failure??=ex;}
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
            case "VirtualBox.Interop.V6_1_4":return OpenForRelease<VirtualBox.Interop.V6_1_4.IVirtualBoxClient,VirtualBox.Interop.V6_1_4.IMachine,VirtualBox.Interop.V6_1_4.ISession,VirtualBox.Interop.V6_1_4.IConsole,VirtualBox.Interop.V6_1_4.IGuest>(machine,version,c=>{var hr=c.Session(out var p);return(hr,p);},(m,p)=>m.LockMachine(p,VirtualBox.Interop.V6_1_4.LockType.Shared),s=>{var hr=s.Console(out var p);return(hr,p);},c=>{var hr=c.Guest(out var p);return(hr,p);},g=>ReadGuestInformation(g,x=>{var hr=x.OSTypeId(out var v);return(hr,v);},x=>{var hr=x.AdditionsVersion(out var v);return(hr,v);},x=>{var hr=x.AdditionsRevision(out var v);return(hr,v);},x=>{var hr=x.AdditionsRunLevel(out var v);return(hr,v.ToString());}),(g,u,p,d,n)=>CreateGuestSession(g,u,p,d,n),s=>s.UnlockMachine());
            case "VirtualBox.Interop.V7_0_6":return OpenForRelease<VirtualBox.Interop.V7_0_6.IVirtualBoxClient,VirtualBox.Interop.V7_0_6.IMachine,VirtualBox.Interop.V7_0_6.ISession,VirtualBox.Interop.V7_0_6.IConsole,VirtualBox.Interop.V7_0_6.IGuest>(machine,version,c=>{var hr=c.Session(out var p);return(hr,p);},(m,p)=>m.LockMachine(p,VirtualBox.Interop.V7_0_6.LockType.Shared),s=>{var hr=s.Console(out var p);return(hr,p);},c=>{var hr=c.Guest(out var p);return(hr,p);},g=>ReadGuestInformation(g,x=>{var hr=x.OSTypeId(out var v);return(hr,v);},x=>{var hr=x.AdditionsVersion(out var v);return(hr,v);},x=>{var hr=x.AdditionsRevision(out var v);return(hr,v);},x=>{var hr=x.AdditionsRunLevel(out var v);return(hr,v.ToString());}),(g,u,p,d,n)=>CreateGuestSession(g,u,p,d,n),s=>s.UnlockMachine());
            case "VirtualBox.Interop.V7_1_8":return OpenForRelease<VirtualBox.Interop.V7_1_8.IVirtualBoxClient,VirtualBox.Interop.V7_1_8.IMachine,VirtualBox.Interop.V7_1_8.ISession,VirtualBox.Interop.V7_1_8.IConsole,VirtualBox.Interop.V7_1_8.IGuest>(machine,version,c=>{var hr=c.Session(out var p);return(hr,p);},(m,p)=>m.LockMachine(p,VirtualBox.Interop.V7_1_8.LockType.Shared),s=>{var hr=s.Console(out var p);return(hr,p);},c=>{var hr=c.Guest(out var p);return(hr,p);},g=>ReadGuestInformation(g,x=>{var hr=x.OSTypeId(out var v);return(hr,v);},x=>{var hr=x.AdditionsVersion(out var v);return(hr,v);},x=>{var hr=x.AdditionsRevision(out var v);return(hr,v);},x=>{var hr=x.AdditionsRunLevel(out var v);return(hr,v.ToString());}),(g,u,p,d,n)=>CreateGuestSession(g,u,p,d,n),s=>s.UnlockMachine());
            case "VirtualBox.Interop.V7_2_24":return OpenForRelease<VirtualBox.Interop.V7_2_24.IVirtualBoxClient,VirtualBox.Interop.V7_2_24.IMachine,VirtualBox.Interop.V7_2_24.ISession,VirtualBox.Interop.V7_2_24.IConsole,VirtualBox.Interop.V7_2_24.IGuest>(machine,version,c=>{var hr=c.Session(out var p);return(hr,p);},(m,p)=>m.LockMachine(p,VirtualBox.Interop.V7_2_24.LockType.Shared),s=>{var hr=s.Console(out var p);return(hr,p);},c=>{var hr=c.Guest(out var p);return(hr,p);},g=>ReadGuestInformation(g,x=>{var hr=x.OSTypeId(out var v);return(hr,v);},x=>{var hr=x.AdditionsVersion(out var v);return(hr,v);},x=>{var hr=x.AdditionsRevision(out var v);return(hr,v);},x=>{var hr=x.AdditionsRunLevel(out var v);return(hr,v.ToString());}),(g,u,p,d,n)=>CreateGuestSession(g,u,p,d,n),s=>s.UnlockMachine());
            default:throw new NotSupportedException($"No guest-session adapter is registered for '{interop}'.");
        }
    }

    private static VirtualBoxMachineSession OpenForRelease<TClient,TMachine,TSession,TConsole,TGuest>(VirtualBoxMachine machine,string version,
        Func<TClient,(int Result,IntPtr Pointer)> getSession,Func<TMachine,IntPtr,int> lockMachine,
        Func<TSession,(int Result,IntPtr Pointer)> getConsole,Func<TConsole,(int Result,IntPtr Pointer)> getGuest,
        Func<TGuest,VirtualBoxGuestInformation> readGuest,Func<TGuest,string,string,string,string,VirtualBoxGuestSession> createGuestSession,Func<TSession,int> unlock)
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
                ()=>readGuest(ownedGuest.Value),
                (user,password,domain,name)=>createGuestSession(ownedGuest.Value,user,password,domain,name));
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

    private static VirtualBoxGuestSession CreateGuestSession(VirtualBox.Interop.V6_1_4.IGuest guest,string user,string password,string domain,string name) =>
        CreateGuestSessionCore<VirtualBox.Interop.V6_1_4.IGuest,VirtualBox.Interop.V6_1_4.IGuestSession>(guest,user,password,domain,name,
            (g,u,p,d,n)=>{var hr=g.CreateSession(u,p,d,n,out var session);return(hr,session);},s=>s.Close(),
            s=>{var hr=s.User(out var v);return(hr,v);},s=>{var hr=s.Domain(out var v);return(hr,v);},s=>{var hr=s.Name(out var v);return(hr,v);},
            s=>{var hr=s.Timeout(out var v);return(hr,v);},s=>{var hr=s.Status(out var v);return(hr,v.ToString());},
            (s,path,follow)=>{var hr=s.FileExists(path,follow,out var exists);return(hr,exists);},
            (s,path,follow)=>{var hr=s.DirectoryExists(path,follow,out var exists);return(hr,exists);},
            (s,path,follow)=>{var hr=s.FileQuerySize(path,follow,out var size);return(hr,size);},
            startProcessWithOptions: (s,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions)=>{
                if (workingDirectory is not null) throw new NotSupportedException("Guest process working-directory selection requires VirtualBox 7.0 or later.");
                return CreateGuestProcess<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IProcess>(s,(s,exe,args,cwd,env,flags,timeout)=>{var hr=s.ProcessCreate(exe,args,env,flags,timeout,out var process);return(hr,process);},executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,
                    p=>{var hr=p.PID(out var value);return(hr,value);},
                    p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                    p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                    (p,waitFor,waitTimeout)=>{var hr=p.WaitFor(waitFor,waitTimeout,out var reason);return(hr,(int)reason);},
                    (p,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                    p=>p.Terminate(),
                    p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                    p=>{var hr=p.Name(out var value);return(hr,value);},
                    p=>{var hr=p.Arguments(out var value);return(hr,value);},
                    p=>{var hr=p.Environment(out var value);return(hr,value);},
                    (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                    (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);}, subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V6_1_4.IProcess,VirtualBox.Interop.V6_1_4.IEventSource,VirtualBox.Interop.V6_1_4.IEventListener,VirtualBox.Interop.V6_1_4.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV6_1_4,
                    eventTypes));
            },
            startProcessEx: (s,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,affinity)=>{
                if (workingDirectory is not null) throw new NotSupportedException("ProcessCreateEx working-directory selection requires VirtualBox 7.1 or later.");
                return CreateGuestProcess<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IProcess>(s,(s,exe,args,cwd,env,flags,timeout)=>{using var affinityArray=ComSafeArrayMarshaller.CreateInt64Array(affinity);var hr=s.ProcessCreateEx(exe,args,env,flags,timeout,VirtualBox.Interop.V6_1_4.ProcessPriority.Default,affinityArray.DangerousGetHandle(),out var process);return(hr,process);},executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,
                    p=>{var hr=p.PID(out var value);return(hr,value);},
                    p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                    p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                    (p,waitFor,waitTimeout)=>{var hr=p.WaitFor(waitFor,waitTimeout,out var reason);return(hr,(int)reason);},
                    (p,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                    p=>p.Terminate(),
                    p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                    p=>{var hr=p.Name(out var value);return(hr,value);},
                    p=>{var hr=p.Arguments(out var value);return(hr,value);},
                    p=>{var hr=p.Environment(out var value);return(hr,value);},
                    (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                    (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);},operationName:"IGuestSession.ProcessCreateEx", subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V6_1_4.IProcess,VirtualBox.Interop.V6_1_4.IEventSource,VirtualBox.Interop.V6_1_4.IEventListener,VirtualBox.Interop.V6_1_4.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV6_1_4,
                    eventTypes));
            },
            copyFileFromGuest: (s,guestPath,hostPath)=>ExecuteGuestFileCopy(s,
                (session,source,destination,flags)=>{var hr=session.FileCopyFromGuest(source,destination,flags,out var progress);return(hr,progress);},
                guestPath,hostPath,"IGuestSession.FileCopyFromGuest"),
            copyFileToGuest: (s,hostPath,guestPath)=>ExecuteGuestFileCopy(s,
                (session,source,destination,flags)=>{var hr=session.FileCopyToGuest(source,destination,flags,out var progress);return(hr,progress);},
                hostPath,guestPath,"IGuestSession.FileCopyToGuest"),
            copyFile: (s,source,destination,options)=>ExecuteGuestFileSystemCopy(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.FileCopy(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,BuildGuestFileCopyFlags(options),"IGuestSession.FileCopy"),
            copyDirectory: (s,source,destination,options)=>ExecuteGuestFileSystemCopy(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.DirectoryCopy(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: false),"IGuestSession.DirectoryCopy"),
            copyDirectoryFromGuest: (s,guestPath,hostPath,options)=>ExecuteGuestFileSystemCopy(s,
                (session,source,destination,flags)=>{var hr=session.DirectoryCopyFromGuest(source,destination,flags,out var progress);return(hr,progress);},
                guestPath,hostPath,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: false),"IGuestSession.DirectoryCopyFromGuest"),
            copyDirectoryToGuest: (s,hostPath,guestPath,options)=>ExecuteGuestFileSystemCopy(s,
                (session,source,destination,flags)=>{var hr=session.DirectoryCopyToGuest(source,destination,flags,out var progress);return(hr,progress);},
                hostPath,guestPath,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: false),"IGuestSession.DirectoryCopyToGuest"),
             copyFromGuest: (s,sources,filters,flags,destination)=>ExecuteGuestFileSystemBatchCopy(s,
                 (session,sourceArray,filterArray,flagArray,destinationValue)=>{var hr=session.CopyFromGuest(sourceArray,filterArray,flagArray,destinationValue,out var progress);return(hr,progress);},
                 sources,filters,flags,destination,"IGuestSession.CopyFromGuest"),
             copyToGuest: (s,sources,filters,flags,destination)=>ExecuteGuestFileSystemBatchCopy(s,
                 (session,sourceArray,filterArray,flagArray,destinationValue)=>{var hr=session.CopyToGuest(sourceArray,filterArray,flagArray,destinationValue,out var progress);return(hr,progress);},
                 sources,filters,flags,destination,"IGuestSession.CopyToGuest"),
            createDirectory: (s,path,mode,createParents)=>ExecuteGuestDirectoryCreate(s,(session,p,flags)=>session.DirectoryCreate(p,mode,flags),path,mode,createParents),
            removeDirectory: (s,path)=>ExecuteGuestPath(s,(session,p)=>session.DirectoryRemove(p),path,"IGuestSession.DirectoryRemove"),
            removeDirectoryRecursive: (s,path)=>ExecuteGuestProgressOperation(s,
                (session,p,flags)=>{var hr=session.DirectoryRemoveRecursive(p,flags,out var progress);return(hr,progress);},path,"IGuestSession.DirectoryRemoveRecursive"),
            removeFileSystemObject: (s,path)=>ExecuteGuestPath(s,(session,p)=>session.FsObjRemove(p),path,"IGuestSession.FsObjRemove"),
            fileSystemObjectExists: (s,path,follow)=>QueryGuestPath(s,path,(session,p,followFlag)=>{var hr=session.FsObjExists(p,followFlag,out var exists);return(hr,exists);},"IGuestSession.FsObjExists",follow),
            readFile: (s,path,bufferSize,timeout)=>ExecuteGuestFileRead<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V6_1_4.FileAccessMode.ReadOnly,VirtualBox.Interop.V6_1_4.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                file=>{var hr=file.QuerySize(out var size);return(hr,size);},
                (file,count,wait)=>{var hr=file.Read(count,wait,out var data);return(hr,data);},file=>file.Close(),path,bufferSize,timeout),
            writeFile: (s,path,contents,mode,bufferSize,timeout)=>ExecuteGuestFileWrite<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IGuestFile>(s,
                (session,p,creationMode)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V6_1_4.FileAccessMode.WriteOnly,VirtualBox.Interop.V6_1_4.FileOpenAction.CreateOrReplace,creationMode,out var file);return(hr,file);},
                (file,data,wait)=>{var hr=file.Write(data,wait,out var written);return(hr,written);},file=>file.Close(),path,contents,mode,bufferSize,timeout),
            setFileSize: (s,path,size)=>ExecuteGuestFileSetSize<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V6_1_4.FileAccessMode.WriteOnly,VirtualBox.Interop.V6_1_4.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,length)=>file.SetSize(length),file=>file.Close(),path,size),
            readFileAt: (s,path,offset,count,timeout)=>ExecuteGuestFileReadAt<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V6_1_4.FileAccessMode.ReadOnly,VirtualBox.Interop.V6_1_4.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,position,length,wait)=>{var hr=file.ReadAt(position,length,wait,out var data);return(hr,data);},file=>file.Close(),path,offset,count,timeout),
            writeFileAt: (s,path,offset,contents,timeout)=>ExecuteGuestFileWriteAt<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V6_1_4.FileAccessMode.WriteOnly,VirtualBox.Interop.V6_1_4.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,position,data,wait)=>{var hr=file.WriteAt(position,data,wait,out var written);return(hr,written);},file=>file.Close(),path,offset,contents,timeout),
            openFile: (s,path,access,action,sharing,mode)=>CreateGuestFile<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IGuestFile>(s,
                (session,p,a,o,sharingMode,creationMode)=>
                {
                    if (sharingMode == 0) { var hr=session.FileOpen(p,(VirtualBox.Interop.V6_1_4.FileAccessMode)a,(VirtualBox.Interop.V6_1_4.FileOpenAction)o,creationMode,out var legacyFile);return(hr,legacyFile); }
                    using var flags=ComSafeArrayMarshaller.CreateInt32Array(new[] { 0 });
                    var result=session.FileOpenEx(p,(VirtualBox.Interop.V6_1_4.FileAccessMode)a,(VirtualBox.Interop.V6_1_4.FileOpenAction)o,(VirtualBox.Interop.V6_1_4.FileSharingMode)sharingMode,creationMode,flags.DangerousGetHandle(),out var file);
                    return(result,file);
                },
                file=>file.Close(),
                (file,count,wait)=>{var hr=file.Read(count,wait,out var data);return(hr,data);},
                (file,data,wait)=>{var hr=file.Write(data,wait,out var written);return(hr,written);},
                (file,offset,origin)=>{var hr=file.Seek(offset,(VirtualBox.Interop.V6_1_4.FileSeekOrigin)(int)origin,out var position);return(hr,position);},
                file=>{var hr=file.QuerySize(out var size);return(hr,size);},
                (file,size)=>file.SetSize(size),
                file=>new VirtualBoxGuestFileHandleInformation(
                    ReadGuestValue(()=>{var hr=file.Id(out var value);return(hr,value);},"IFile.Id"),
                    ReadGuestValue(()=>{var hr=file.InitialSize(out var value);return(hr,value);},"IFile.InitialSize"),
                    ReadGuestValue(()=>{var hr=file.Offset(out var value);return(hr,value);},"IFile.Offset"),
                    (VirtualBoxGuestFileStatus)ReadGuestValue(()=>{var hr=file.Status(out var value);return(hr,(int)value);},"IFile.Status"),
                    ReadGuestBStr(()=>{var hr=file.Filename(out var value);return(hr,value);},"IFile.Filename"),
                    ReadGuestValue(()=>{var hr=file.CreationMode(out var value);return(hr,value);},"IFile.CreationMode"),
                    (VirtualBoxGuestFileOpenAction)ReadGuestValue(()=>{var hr=file.OpenAction(out var value);return(hr,(int)value);},"IFile.OpenAction"),
                    (VirtualBoxGuestFileAccessMode)ReadGuestValue(()=>{var hr=file.AccessMode(out var value);return(hr,(int)value);},"IFile.AccessMode")),
                file=>ExecuteGuestFileQueryInfo<VirtualBox.Interop.V6_1_4.IFsObjInfo>(
                    ()=>{var hr=file.QueryInfo(out var info);return(hr,info);},
                    info=>new VirtualBoxGuestFileInformation(
                        ReadGuestBStr(()=>{var hr=info.Name(out var value);return(hr,value);},"IFsObjInfo.Name"),
                        (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var value);return(hr,(int)value);},"IFsObjInfo.Type"),
                        ReadGuestBStr(()=>{var hr=info.FileAttributes(out var value);return(hr,value);},"IFsObjInfo.FileAttributes"),
                        ReadGuestValue(()=>{var hr=info.ObjectSize(out var value);return(hr,value);},"IFsObjInfo.ObjectSize"),
                        ReadGuestValue(()=>{var hr=info.AllocatedSize(out var value);return(hr,value);},"IFsObjInfo.AllocatedSize"),
                        ReadGuestValue(()=>{var hr=info.AccessTime(out var value);return(hr,value);},"IFsObjInfo.AccessTime"),
                        ReadGuestValue(()=>{var hr=info.BirthTime(out var value);return(hr,value);},"IFsObjInfo.BirthTime"),
                        ReadGuestValue(()=>{var hr=info.ChangeTime(out var value);return(hr,value);},"IFsObjInfo.ChangeTime"),
                        ReadGuestValue(()=>{var hr=info.ModificationTime(out var value);return(hr,value);},"IFsObjInfo.ModificationTime"),
                        ReadGuestValue(()=>{var hr=info.UID(out var value);return(hr,value);},"IFsObjInfo.UID"),
                        ReadGuestBStr(()=>{var hr=info.UserName(out var value);return(hr,value);},"IFsObjInfo.UserName"),
                        ReadGuestValue(()=>{var hr=info.GID(out var value);return(hr,value);},"IFsObjInfo.GID"),
                        ReadGuestBStr(()=>{var hr=info.GroupName(out var value);return(hr,value);},"IFsObjInfo.GroupName"),
                        ReadGuestValue(()=>{var hr=info.NodeId(out var value);return(hr,value);},"IFsObjInfo.NodeId"),
                        ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var value);return(hr,value);},"IFsObjInfo.NodeIdDevice"),
                        ReadGuestValue(()=>{var hr=info.HardLinks(out var value);return(hr,value);},"IFsObjInfo.HardLinks"),
                        ReadGuestValue(()=>{var hr=info.DeviceNumber(out var value);return(hr,value);},"IFsObjInfo.DeviceNumber"),
                        ReadGuestValue(()=>{var hr=info.GenerationId(out var value);return(hr,value);},"IFsObjInfo.GenerationId"),
                        ReadGuestValue(()=>{var hr=info.UserFlags(out var value);return(hr,value);},"IFsObjInfo.UserFlags")),"IFile.QueryInfo"),
                (file,acl,aclMode)=>file.SetACL(acl,aclMode),
                (file,offset,count,wait)=>{var hr=file.ReadAt(offset,count,wait,out var data);return(hr,data);},
                (file,offset,data,wait)=>{var hr=file.WriteAt(offset,data,wait,out var written);return(hr,written);},
                (file,eventTypes)=>CreateGuestFileEventSubscription<VirtualBox.Interop.V6_1_4.IGuestFile,VirtualBox.Interop.V6_1_4.IEventSource,VirtualBox.Interop.V6_1_4.IEventListener,VirtualBox.Interop.V6_1_4.IEvent>(
                    file,
                    guestFile=>{var hr=guestFile.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                    eventTypes),
                path,access,action,sharing,mode),
            createTemporaryFile: (s,templateName,mode,path,secure)=>CreateGuestTemporaryFilePath<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IGuestFile>(s,
                 (session,templateValue,fileMode,pathValue,secureFlag)=>{var hr=session.FileCreateTemp(templateValue,fileMode,pathValue,secureFlag?1:0,out var file);return(hr,file);},
                 file=>{var hr=file.Filename(out var value);return(hr,value);},file=>file.Close(),templateName,mode,path,secure),
             openDirectory: (s,path,filter)=>CreateGuestDirectory<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IGuestDirectory,VirtualBox.Interop.V6_1_4.IFsObjInfo>(s,
                (session,p,f,flags)=>{var hr=session.DirectoryOpen(p,f,flags,out var directory);return(hr,directory);},
                directory=>{var hr=directory.Read(out var info);return(hr,info);},
                directory=>throw new NotSupportedException("IDirectory.Rewind is not available in VirtualBox 6.1.4."),directory=>directory.Close(),path,filter,
                info=>
                {
                    var metadata = new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"));
                    return new VirtualBoxGuestDirectoryEntry(metadata.Name, metadata.Type, metadata);
                }),

            scheduleEnvironmentVariable: (s,name,value)=>ExecuteGuestEnvironmentSet(s,(session,n,v)=>session.EnvironmentScheduleSet(n,v),name,value),
            unscheduleEnvironmentVariable: (s,name)=>ExecuteGuestEnvironmentUnset(s,(session,n)=>session.EnvironmentScheduleUnset(n),name),
            getBaseEnvironmentVariable: (s,name)=>ExecuteGuestEnvironmentGet(s,(session,n)=>{var hr=session.EnvironmentGetBaseVariable(n,out var value);return(hr,value);},name),
            baseEnvironmentVariableExists: (s,name)=>ExecuteGuestEnvironmentExists(s,(session,n)=>{var hr=session.EnvironmentDoesBaseVariableExist(n,out var exists);return(hr,exists);},name),
            createTemporaryDirectory: (s,templateName,mode,path,secure)=>ExecuteGuestDirectoryCreateTemp(s,
                (session,template,creationMode,parent,isSecure)=>{var hr=session.DirectoryCreateTemp(template,creationMode,parent,isSecure,out var directory);return(hr,directory);},templateName,mode,path,secure),
            createSymbolicLink: (s,link,target,type)=>ExecuteGuestSymbolicLinkCreate(s,
                (session,l,t,kind)=>session.SymlinkCreate(l,t,(VirtualBox.Interop.V6_1_4.SymlinkType)(int)kind),link,target,type),
            symbolicLinkExists: (s,path)=>QueryGuestPath(s,path,(session,p,follow)=>{var hr=session.SymlinkExists(p,out var exists);return(hr,exists);},"IGuestSession.SymlinkExists"),
            readSymbolicLink: (s,path)=>ReadGuestSymbolicLink(s,(session,p,flags)=>{var hr=session.SymlinkRead(p,flags,out var target);return(hr,target);},path),
            renameFileSystemObject: (s,oldPath,newPath,replace)=>ExecuteGuestFileSystemObjectRename(s,
                (session,oldValue,newValue,flags)=>session.FsObjRename(oldValue,newValue,flags),oldPath,newPath,replace),
            moveFileSystemObject: (s,source,destination,options)=>ExecuteGuestFileSystemObjectMove(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.FsObjMove(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,options),
            getId: s=>{var hr=s.Id(out var value);return(hr,value);},
            getProtocolVersion: s=>{var hr=s.ProtocolVersion(out var value);return(hr,value);},
            waitForArray: (s,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=s.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
            getProcessIds: s=>ReadGuestProcessIds<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IProcess>(s,
                session=>{var hr=session.Processes(out var processes);return(hr,processes);},
                process=>{var hr=process.PID(out var processId);return(hr,processId);}),
            getProcess: (s,pid)=>GetGuestProcess<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IProcess>(s,pid,
                (session,processId)=>{var hr=session.ProcessGet(processId,out var pointer);return(hr,pointer);},
                p=>{var hr=p.PID(out var value);return(hr,value);},
                p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                (p,flags,timeout)=>{var hr=p.WaitFor(flags,timeout,out var reason);return(hr,(int)reason);},
                (p,waitFlags,timeout)=>{var values=new List<int>(waitFlags.Count);foreach(var flag in waitFlags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                p=>p.Terminate(),
                p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                p=>{var hr=p.Name(out var value);return(hr,value);},
                p=>{var hr=p.Arguments(out var value);return(hr,value);},
                p=>{var hr=p.Environment(out var value);return(hr,value);},
                (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);}, subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V6_1_4.IProcess,VirtualBox.Interop.V6_1_4.IEventSource,VirtualBox.Interop.V6_1_4.IEventListener,VirtualBox.Interop.V6_1_4.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV6_1_4,
                    eventTypes)),
            getEnvironmentBase: s=>{var hr=s.EnvironmentBase(out var value);return(hr,value);},
            getEnvironmentChanges: s=>{var hr=s.EnvironmentChanges(out var value);return(hr,value);},
            setEnvironmentChanges: (s,value)=>s.EnvironmentChanges(value),
            getCurrentDirectory: s=>{var hr=s.CurrentDirectory(out var value);return(hr,value);},
            setCurrentDirectory: (s,value)=>s.CurrentDirectory(value),
            getUserHome: s=>{var hr=s.UserHome(out var value);return(hr,value);},
            getUserDocuments: s=>{var hr=s.UserDocuments(out var value);return(hr,value);},
            getPathStyle: s=>{var hr=s.PathStyle(out var value);return(hr,(int)value);},
            getDirectoryContents: (s,path,filter)=>ExecuteGuestDirectoryContents<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IGuestDirectory,VirtualBox.Interop.V6_1_4.IFsObjInfo>(s,
                (session,p,f,flags)=>{var hr=session.DirectoryOpen(p,f,flags,out var directory);return(hr,directory);},
                directory=>{var hr=directory.Read(out var info);return(hr,info);},
                directory=>directory.Close(),path,filter,
                info=>
                {
                    var metadata = new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"));
                    return new VirtualBoxGuestDirectoryEntry(metadata.Name, metadata.Type, metadata);
                }),
            getFileInformation: (s,path,follow)=>ExecuteGuestFileInformation<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IFsObjInfo>(s,
                (session,p,f)=>{var hr=session.FsObjQueryInfo(p,f,out var info);return(hr,info);},path,follow,
                info=>new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"))),
            removeFileSystemObjects: (s,paths)=>ExecuteGuestFileSystemObjectRemoveArray(s,
                (session,pathArray)=>{var hr=session.FsObjRemoveArray(pathArray,out var progress);return(hr,progress);},
                paths,"IGuestSession.FsObjRemoveArray"),
            moveFileSystemObjects: (s,sources,destination,options)=>ExecuteGuestFileSystemObjectMoveArray(s,
                (session,sourceArray,destinationValue,flags)=>{var hr=session.FsObjMoveArray(sourceArray,destinationValue,flags,out var progress);return(hr,progress);},
                sources,destination,options,"IGuestSession.FsObjMoveArray"),
            copyFileSystemObjects: (s,sources,destination,options)=>ExecuteGuestFileSystemObjectCopyArray(s,
                (session,sourceArray,destinationValue,flags)=>{var hr=session.FsObjCopyArray(sourceArray,destinationValue,flags,out var progress);return(hr,progress);},
                sources,destination,options,"IGuestSession.FsObjCopyArray"),
            setFileSystemObjectAcl: (s,path,follow,acl,mode)=>ExecuteGuestFileSystemObjectSetAcl(s,
                (session,pathValue,followFlag,aclValue,modeValue)=>session.FsObjSetACL(pathValue,followFlag,aclValue,modeValue),
                path,follow,acl,mode,"IGuestSession.FsObjSetACL"),
            subscribeEvents: (session,eventTypes)=>CreateGuestSessionEventSubscription<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IEventSource,VirtualBox.Interop.V6_1_4.IEventListener,VirtualBox.Interop.V6_1_4.IEvent>(
                session, s=>{var hr=s.EventSource(out var pointer);return(hr,pointer);},
                source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                (source,listener)=>source.UnregisterListener(listener),
                eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                 ReadGuestSessionEventPayloadV6_1_4,
                eventTypes),
            getFileHandles: session=>ReadGuestFileHandles<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IFile>(session,
                s=>{var hr=s.Files(out var value);return(hr,value);},
                file=>{var hr=file.Id(out var value);return(hr,value);},
                file=>{var hr=file.Filename(out var value);return(hr,value);}),
            getDirectoryNames: session=>ReadGuestDirectoryNames<VirtualBox.Interop.V6_1_4.IGuestSession,VirtualBox.Interop.V6_1_4.IDirectory>(session,
                s=>{var hr=s.Directories(out var value);return(hr,value);},
                directory=>{var hr=directory.DirectoryName(out var value);return(hr,value);}));

    private static VirtualBoxGuestSession CreateGuestSession(VirtualBox.Interop.V7_0_6.IGuest guest,string user,string password,string domain,string name) =>
        CreateGuestSessionCore<VirtualBox.Interop.V7_0_6.IGuest,VirtualBox.Interop.V7_0_6.IGuestSession>(guest,user,password,domain,name,
            (g,u,p,d,n)=>{var hr=g.CreateSession(u,p,d,n,out var session);return(hr,session);},s=>s.Close(),
            s=>{var hr=s.User(out var v);return(hr,v);},s=>{var hr=s.Domain(out var v);return(hr,v);},s=>{var hr=s.Name(out var v);return(hr,v);},
            s=>{var hr=s.Timeout(out var v);return(hr,v);},s=>{var hr=s.Status(out var v);return(hr,v.ToString());},
            (s,path,follow)=>{var hr=s.FileExists(path,follow,out var exists);return(hr,exists);},
            (s,path,follow)=>{var hr=s.DirectoryExists(path,follow,out var exists);return(hr,exists);},
            (s,path,follow)=>{var hr=s.FileQuerySize(path,follow,out var size);return(hr,size);},
            (s,path)=>{var hr=s.FsQueryFreeSpace(path,out var freeSpace);return(hr,freeSpace);},
            startProcessWithOptions: (s,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions)=>{
                if (workingDirectory is not null) throw new NotSupportedException("Guest process working-directory selection requires VirtualBox 7.0 or later.");
                return CreateGuestProcess<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IProcess>(s,(s,exe,args,cwd,env,flags,timeout)=>{var hr=s.ProcessCreate(exe,args,env,flags,timeout,out var process);return(hr,process);},executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,
                    p=>{var hr=p.PID(out var value);return(hr,value);},
                    p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                    p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                    (p,waitFor,waitTimeout)=>{var hr=p.WaitFor(waitFor,waitTimeout,out var reason);return(hr,(int)reason);},
                    (p,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                    p=>p.Terminate(),
                    p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                    p=>{var hr=p.Name(out var value);return(hr,value);},
                    p=>{var hr=p.Arguments(out var value);return(hr,value);},
                    p=>{var hr=p.Environment(out var value);return(hr,value);},
                    (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                    (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);}, subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V7_0_6.IProcess,VirtualBox.Interop.V7_0_6.IEventSource,VirtualBox.Interop.V7_0_6.IEventListener,VirtualBox.Interop.V7_0_6.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV7_0_6,
                    eventTypes));
            },
            startProcessEx: (s,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,affinity)=>{
                if (workingDirectory is not null) throw new NotSupportedException("ProcessCreateEx working-directory selection requires VirtualBox 7.1 or later.");
                return CreateGuestProcess<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IProcess>(s,(s,exe,args,cwd,env,flags,timeout)=>{using var affinityArray=ComSafeArrayMarshaller.CreateInt64Array(affinity);var hr=s.ProcessCreateEx(exe,args,env,flags,timeout,VirtualBox.Interop.V7_0_6.ProcessPriority.Default,affinityArray.DangerousGetHandle(),out var process);return(hr,process);},executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,
                    p=>{var hr=p.PID(out var value);return(hr,value);},
                    p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                    p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                    (p,waitFor,waitTimeout)=>{var hr=p.WaitFor(waitFor,waitTimeout,out var reason);return(hr,(int)reason);},
                    (p,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                    p=>p.Terminate(),
                    p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                    p=>{var hr=p.Name(out var value);return(hr,value);},
                    p=>{var hr=p.Arguments(out var value);return(hr,value);},
                    p=>{var hr=p.Environment(out var value);return(hr,value);},
                    (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                    (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);},operationName:"IGuestSession.ProcessCreateEx", subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V7_0_6.IProcess,VirtualBox.Interop.V7_0_6.IEventSource,VirtualBox.Interop.V7_0_6.IEventListener,VirtualBox.Interop.V7_0_6.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV7_0_6,
                    eventTypes));
            },
            copyFileFromGuest: (s,guestPath,hostPath)=>ExecuteGuestFileCopy(s,
                (session,source,destination,flags)=>{var hr=session.FileCopyFromGuest(source,destination,flags,out var progress);return(hr,progress);},
                guestPath,hostPath,"IGuestSession.FileCopyFromGuest"),
            copyFileToGuest: (s,hostPath,guestPath)=>ExecuteGuestFileCopy(s,
                (session,source,destination,flags)=>{var hr=session.FileCopyToGuest(source,destination,flags,out var progress);return(hr,progress);},
                hostPath,guestPath,"IGuestSession.FileCopyToGuest"),
            copyFile: (s,source,destination,options)=>ExecuteGuestFileSystemCopy(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.FileCopy(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,BuildGuestFileCopyFlags(options),"IGuestSession.FileCopy"),
            copyDirectory: (s,source,destination,options)=>ExecuteGuestFileSystemCopy(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.DirectoryCopy(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: true),"IGuestSession.DirectoryCopy"),
            copyDirectoryFromGuest: (s,guestPath,hostPath,options)=>ExecuteGuestFileSystemCopy(s,
                (session,source,destination,flags)=>{var hr=session.DirectoryCopyFromGuest(source,destination,flags,out var progress);return(hr,progress);},
                guestPath,hostPath,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: true),"IGuestSession.DirectoryCopyFromGuest"),
            copyDirectoryToGuest: (s,hostPath,guestPath,options)=>ExecuteGuestFileSystemCopy(s,
                (session,source,destination,flags)=>{var hr=session.DirectoryCopyToGuest(source,destination,flags,out var progress);return(hr,progress);},
                hostPath,guestPath,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: true),"IGuestSession.DirectoryCopyToGuest"),
             copyFromGuest: (s,sources,filters,flags,destination)=>ExecuteGuestFileSystemBatchCopy(s,
                 (session,sourceArray,filterArray,flagArray,destinationValue)=>{var hr=session.CopyFromGuest(sourceArray,filterArray,flagArray,destinationValue,out var progress);return(hr,progress);},
                 sources,filters,flags,destination,"IGuestSession.CopyFromGuest"),
             copyToGuest: (s,sources,filters,flags,destination)=>ExecuteGuestFileSystemBatchCopy(s,
                 (session,sourceArray,filterArray,flagArray,destinationValue)=>{var hr=session.CopyToGuest(sourceArray,filterArray,flagArray,destinationValue,out var progress);return(hr,progress);},
                 sources,filters,flags,destination,"IGuestSession.CopyToGuest"),
            createDirectory: (s,path,mode,createParents)=>ExecuteGuestDirectoryCreate(s,(session,p,flags)=>session.DirectoryCreate(p,mode,flags),path,mode,createParents),
            removeDirectory: (s,path)=>ExecuteGuestPath(s,(session,p)=>session.DirectoryRemove(p),path,"IGuestSession.DirectoryRemove"),
            removeDirectoryRecursive: (s,path)=>ExecuteGuestProgressOperation(s,
                (session,p,flags)=>{var hr=session.DirectoryRemoveRecursive(p,flags,out var progress);return(hr,progress);},path,"IGuestSession.DirectoryRemoveRecursive"),
            removeFileSystemObject: (s,path)=>ExecuteGuestPath(s,(session,p)=>session.FsObjRemove(p),path,"IGuestSession.FsObjRemove"),
            fileSystemObjectExists: (s,path,follow)=>QueryGuestPath(s,path,(session,p,followFlag)=>{var hr=session.FsObjExists(p,followFlag,out var exists);return(hr,exists);},"IGuestSession.FsObjExists",follow),
            readFile: (s,path,bufferSize,timeout)=>ExecuteGuestFileRead<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_0_6.FileAccessMode.ReadOnly,VirtualBox.Interop.V7_0_6.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                file=>{var hr=file.QuerySize(out var size);return(hr,size);},
                (file,count,wait)=>{var hr=file.Read(count,wait,out var data);return(hr,data);},file=>file.Close(),path,bufferSize,timeout),
            writeFile: (s,path,contents,mode,bufferSize,timeout)=>ExecuteGuestFileWrite<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestFile>(s,
                (session,p,creationMode)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_0_6.FileAccessMode.WriteOnly,VirtualBox.Interop.V7_0_6.FileOpenAction.CreateOrReplace,creationMode,out var file);return(hr,file);},
                (file,data,wait)=>{var hr=file.Write(data,wait,out var written);return(hr,written);},file=>file.Close(),path,contents,mode,bufferSize,timeout),
            setFileSize: (s,path,size)=>ExecuteGuestFileSetSize<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_0_6.FileAccessMode.WriteOnly,VirtualBox.Interop.V7_0_6.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,length)=>file.SetSize(length),file=>file.Close(),path,size),
            readFileAt: (s,path,offset,count,timeout)=>ExecuteGuestFileReadAt<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_0_6.FileAccessMode.ReadOnly,VirtualBox.Interop.V7_0_6.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,position,length,wait)=>{var hr=file.ReadAt(position,length,wait,out var data);return(hr,data);},file=>file.Close(),path,offset,count,timeout),
            writeFileAt: (s,path,offset,contents,timeout)=>ExecuteGuestFileWriteAt<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_0_6.FileAccessMode.WriteOnly,VirtualBox.Interop.V7_0_6.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,position,data,wait)=>{var hr=file.WriteAt(position,data,wait,out var written);return(hr,written);},file=>file.Close(),path,offset,contents,timeout),
            openFile: (s,path,access,action,sharing,mode)=>CreateGuestFile<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestFile>(s,
                (session,p,a,o,sharingMode,creationMode)=>
                {
                    if (sharingMode == 0) { var hr=session.FileOpen(p,(VirtualBox.Interop.V7_0_6.FileAccessMode)a,(VirtualBox.Interop.V7_0_6.FileOpenAction)o,creationMode,out var legacyFile);return(hr,legacyFile); }
                    using var flags=ComSafeArrayMarshaller.CreateInt32Array(new[] { 0 });
                    var result=session.FileOpenEx(p,(VirtualBox.Interop.V7_0_6.FileAccessMode)a,(VirtualBox.Interop.V7_0_6.FileOpenAction)o,(VirtualBox.Interop.V7_0_6.FileSharingMode)sharingMode,creationMode,flags.DangerousGetHandle(),out var file);
                    return(result,file);
                },
                file=>file.Close(),
                (file,count,wait)=>{var hr=file.Read(count,wait,out var data);return(hr,data);},
                (file,data,wait)=>{var hr=file.Write(data,wait,out var written);return(hr,written);},
                (file,offset,origin)=>{var hr=file.Seek(offset,(VirtualBox.Interop.V7_0_6.FileSeekOrigin)(int)origin,out var position);return(hr,position);},
                file=>{var hr=file.QuerySize(out var size);return(hr,size);},
                (file,size)=>file.SetSize(size),
                file=>new VirtualBoxGuestFileHandleInformation(
                    ReadGuestValue(()=>{var hr=file.Id(out var value);return(hr,value);},"IFile.Id"),
                    ReadGuestValue(()=>{var hr=file.InitialSize(out var value);return(hr,value);},"IFile.InitialSize"),
                    ReadGuestValue(()=>{var hr=file.Offset(out var value);return(hr,value);},"IFile.Offset"),
                    (VirtualBoxGuestFileStatus)ReadGuestValue(()=>{var hr=file.Status(out var value);return(hr,(int)value);},"IFile.Status"),
                    ReadGuestBStr(()=>{var hr=file.Filename(out var value);return(hr,value);},"IFile.Filename"),
                    ReadGuestValue(()=>{var hr=file.CreationMode(out var value);return(hr,value);},"IFile.CreationMode"),
                    (VirtualBoxGuestFileOpenAction)ReadGuestValue(()=>{var hr=file.OpenAction(out var value);return(hr,(int)value);},"IFile.OpenAction"),
                    (VirtualBoxGuestFileAccessMode)ReadGuestValue(()=>{var hr=file.AccessMode(out var value);return(hr,(int)value);},"IFile.AccessMode")),
                file=>ExecuteGuestFileQueryInfo<VirtualBox.Interop.V7_0_6.IFsObjInfo>(
                    ()=>{var hr=file.QueryInfo(out var info);return(hr,info);},
                    info=>new VirtualBoxGuestFileInformation(
                        ReadGuestBStr(()=>{var hr=info.Name(out var value);return(hr,value);},"IFsObjInfo.Name"),
                        (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var value);return(hr,(int)value);},"IFsObjInfo.Type"),
                        ReadGuestBStr(()=>{var hr=info.FileAttributes(out var value);return(hr,value);},"IFsObjInfo.FileAttributes"),
                        ReadGuestValue(()=>{var hr=info.ObjectSize(out var value);return(hr,value);},"IFsObjInfo.ObjectSize"),
                        ReadGuestValue(()=>{var hr=info.AllocatedSize(out var value);return(hr,value);},"IFsObjInfo.AllocatedSize"),
                        ReadGuestValue(()=>{var hr=info.AccessTime(out var value);return(hr,value);},"IFsObjInfo.AccessTime"),
                        ReadGuestValue(()=>{var hr=info.BirthTime(out var value);return(hr,value);},"IFsObjInfo.BirthTime"),
                        ReadGuestValue(()=>{var hr=info.ChangeTime(out var value);return(hr,value);},"IFsObjInfo.ChangeTime"),
                        ReadGuestValue(()=>{var hr=info.ModificationTime(out var value);return(hr,value);},"IFsObjInfo.ModificationTime"),
                        ReadGuestValue(()=>{var hr=info.UID(out var value);return(hr,value);},"IFsObjInfo.UID"),
                        ReadGuestBStr(()=>{var hr=info.UserName(out var value);return(hr,value);},"IFsObjInfo.UserName"),
                        ReadGuestValue(()=>{var hr=info.GID(out var value);return(hr,value);},"IFsObjInfo.GID"),
                        ReadGuestBStr(()=>{var hr=info.GroupName(out var value);return(hr,value);},"IFsObjInfo.GroupName"),
                        ReadGuestValue(()=>{var hr=info.NodeId(out var value);return(hr,value);},"IFsObjInfo.NodeId"),
                        ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var value);return(hr,value);},"IFsObjInfo.NodeIdDevice"),
                        ReadGuestValue(()=>{var hr=info.HardLinks(out var value);return(hr,value);},"IFsObjInfo.HardLinks"),
                        ReadGuestValue(()=>{var hr=info.DeviceNumber(out var value);return(hr,value);},"IFsObjInfo.DeviceNumber"),
                        ReadGuestValue(()=>{var hr=info.GenerationId(out var value);return(hr,value);},"IFsObjInfo.GenerationId"),
                        ReadGuestValue(()=>{var hr=info.UserFlags(out var value);return(hr,value);},"IFsObjInfo.UserFlags")),"IFile.QueryInfo"),
                (file,acl,aclMode)=>file.SetACL(acl,aclMode),
                (file,offset,count,wait)=>{var hr=file.ReadAt(offset,count,wait,out var data);return(hr,data);},
                (file,offset,data,wait)=>{var hr=file.WriteAt(offset,data,wait,out var written);return(hr,written);},
                (file,eventTypes)=>CreateGuestFileEventSubscription<VirtualBox.Interop.V7_0_6.IGuestFile,VirtualBox.Interop.V7_0_6.IEventSource,VirtualBox.Interop.V7_0_6.IEventListener,VirtualBox.Interop.V7_0_6.IEvent>(
                    file,
                    guestFile=>{var hr=guestFile.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                    eventTypes),
                path,access,action,sharing,mode),
            createTemporaryFile: (s,templateName,mode,path,secure)=>CreateGuestTemporaryFilePath<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestFile>(s,
                 (session,templateValue,fileMode,pathValue,secureFlag)=>{var hr=session.FileCreateTemp(templateValue,fileMode,pathValue,secureFlag?1:0,out var file);return(hr,file);},
                 file=>{var hr=file.Filename(out var value);return(hr,value);},file=>file.Close(),templateName,mode,path,secure),
             openDirectory: (s,path,filter)=>CreateGuestDirectory<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestDirectory,VirtualBox.Interop.V7_0_6.IFsObjInfo>(s,
                (session,p,f,flags)=>{var hr=session.DirectoryOpen(p,f,flags,out var directory);return(hr,directory);},
                directory=>{var hr=directory.Read(out var info);return(hr,info);},
                directory=>throw new NotSupportedException("IDirectory.Rewind is not available in VirtualBox 7.0.6."),directory=>directory.Close(),path,filter,
                info=>
                {
                    var metadata = new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"));
                    return new VirtualBoxGuestDirectoryEntry(metadata.Name, metadata.Type, metadata);
                }),

            scheduleEnvironmentVariable: (s,name,value)=>ExecuteGuestEnvironmentSet(s,(session,n,v)=>session.EnvironmentScheduleSet(n,v),name,value),
            unscheduleEnvironmentVariable: (s,name)=>ExecuteGuestEnvironmentUnset(s,(session,n)=>session.EnvironmentScheduleUnset(n),name),
            getBaseEnvironmentVariable: (s,name)=>ExecuteGuestEnvironmentGet(s,(session,n)=>{var hr=session.EnvironmentGetBaseVariable(n,out var value);return(hr,value);},name),
            baseEnvironmentVariableExists: (s,name)=>ExecuteGuestEnvironmentExists(s,(session,n)=>{var hr=session.EnvironmentDoesBaseVariableExist(n,out var exists);return(hr,exists);},name),
            createTemporaryDirectory: (s,templateName,mode,path,secure)=>ExecuteGuestDirectoryCreateTemp(s,
                (session,template,creationMode,parent,isSecure)=>{var hr=session.DirectoryCreateTemp(template,creationMode,parent,isSecure,out var directory);return(hr,directory);},templateName,mode,path,secure),
            createSymbolicLink: (s,link,target,type)=>ExecuteGuestSymbolicLinkCreate(s,
                (session,l,t,kind)=>session.SymlinkCreate(l,t,(VirtualBox.Interop.V7_0_6.SymlinkType)(int)kind),link,target,type),
            symbolicLinkExists: (s,path)=>QueryGuestPath(s,path,(session,p,follow)=>{var hr=session.SymlinkExists(p,out var exists);return(hr,exists);},"IGuestSession.SymlinkExists"),
            readSymbolicLink: (s,path)=>ReadGuestSymbolicLink(s,(session,p,flags)=>{var hr=session.SymlinkRead(p,flags,out var target);return(hr,target);},path),
            renameFileSystemObject: (s,oldPath,newPath,replace)=>ExecuteGuestFileSystemObjectRename(s,
                (session,oldValue,newValue,flags)=>session.FsObjRename(oldValue,newValue,flags),oldPath,newPath,replace),
            moveFileSystemObject: (s,source,destination,options)=>ExecuteGuestFileSystemObjectMove(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.FsObjMove(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,options),
            getId: s=>{var hr=s.Id(out var value);return(hr,value);},
            getProtocolVersion: s=>{var hr=s.ProtocolVersion(out var value);return(hr,value);},
            waitForArray: (s,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=s.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
            getProcessIds: s=>ReadGuestProcessIds<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IProcess>(s,
                session=>{var hr=session.Processes(out var processes);return(hr,processes);},
                process=>{var hr=process.PID(out var processId);return(hr,processId);}),
            getProcess: (s,pid)=>GetGuestProcess<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IProcess>(s,pid,
                (session,processId)=>{var hr=session.ProcessGet(processId,out var pointer);return(hr,pointer);},
                p=>{var hr=p.PID(out var value);return(hr,value);},
                p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                (p,flags,timeout)=>{var hr=p.WaitFor(flags,timeout,out var reason);return(hr,(int)reason);},
                (p,waitFlags,timeout)=>{var values=new List<int>(waitFlags.Count);foreach(var flag in waitFlags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                p=>p.Terminate(),
                p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                p=>{var hr=p.Name(out var value);return(hr,value);},
                p=>{var hr=p.Arguments(out var value);return(hr,value);},
                p=>{var hr=p.Environment(out var value);return(hr,value);},
                (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);}, subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V7_0_6.IProcess,VirtualBox.Interop.V7_0_6.IEventSource,VirtualBox.Interop.V7_0_6.IEventListener,VirtualBox.Interop.V7_0_6.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV7_0_6,
                    eventTypes)),
            getEnvironmentBase: s=>{var hr=s.EnvironmentBase(out var value);return(hr,value);},
            getEnvironmentChanges: s=>{var hr=s.EnvironmentChanges(out var value);return(hr,value);},
            setEnvironmentChanges: (s,value)=>s.EnvironmentChanges(value),
            getCurrentDirectory: s=>{var hr=s.CurrentDirectory(out var value);return(hr,value);},
            setCurrentDirectory: (s,value)=>s.CurrentDirectory(value),
            getUserHome: s=>{var hr=s.UserHome(out var value);return(hr,value);},
            getUserDocuments: s=>{var hr=s.UserDocuments(out var value);return(hr,value);},
            getPathStyle: s=>{var hr=s.PathStyle(out var value);return(hr,(int)value);},
            getDirectoryContents: (s,path,filter)=>ExecuteGuestDirectoryContents<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestDirectory,VirtualBox.Interop.V7_0_6.IFsObjInfo>(s,
                (session,p,f,flags)=>{var hr=session.DirectoryOpen(p,f,flags,out var directory);return(hr,directory);},
                directory=>{var hr=directory.Read(out var info);return(hr,info);},
                directory=>directory.Close(),path,filter,
                info=>
                {
                    var metadata = new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"));
                    return new VirtualBoxGuestDirectoryEntry(metadata.Name, metadata.Type, metadata);
                }),
            getFileInformation: (s,path,follow)=>ExecuteGuestFileInformation<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IFsObjInfo>(s,
                (session,p,f)=>{var hr=session.FsObjQueryInfo(p,f,out var info);return(hr,info);},path,follow,
                info=>new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"))),
            getFileSystemInformation: (s,path)=>ExecuteGuestFileSystemInformation<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IGuestFsInfo>(s,
                (session,p)=>{var hr=session.FsQueryInfo(p,out var info);return(hr,info);},path,
                info=>new VirtualBoxGuestFileSystemInformation(
                    ReadGuestValue(()=>{var hr=info.FreeSize(out var value);return(hr,value);},"IFsInfo.FreeSize"),
                    ReadGuestValue(()=>{var hr=info.TotalSize(out var value);return(hr,value);},"IFsInfo.TotalSize"),
                    ReadGuestValue(()=>{var hr=info.BlockSize(out var value);return(hr,value);},"IFsInfo.BlockSize"),
                    ReadGuestValue(()=>{var hr=info.SectorSize(out var value);return(hr,value);},"IFsInfo.SectorSize"),
                    ReadGuestValue(()=>{var hr=info.SerialNumber(out var value);return(hr,value);},"IFsInfo.SerialNumber"),
                    ReadGuestValue(()=>{var hr=info.IsRemote(out var value);return(hr,value);},"IFsInfo.IsRemote")!=0,
                    ReadGuestValue(()=>{var hr=info.IsCaseSensitive(out var value);return(hr,value);},"IFsInfo.IsCaseSensitive")!=0,
                    ReadGuestValue(()=>{var hr=info.IsReadOnly(out var value);return(hr,value);},"IFsInfo.IsReadOnly")!=0,
                    ReadGuestValue(()=>{var hr=info.IsCompressed(out var value);return(hr,value);},"IFsInfo.IsCompressed")!=0,
                    ReadGuestValue(()=>{var hr=info.SupportsFileCompression(out var value);return(hr,value);},"IFsInfo.SupportsFileCompression")!=0,
                    ReadGuestValue(()=>{var hr=info.MaxComponent(out var value);return(hr,value);},"IFsInfo.MaxComponent"),
                    ReadGuestBStr(()=>{var hr=info.Type(out var value);return(hr,value);},"IFsInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.Label(out var value);return(hr,value);},"IFsInfo.Label"),
                    ReadGuestBStr(()=>{var hr=info.MountPoint(out var value);return(hr,value);},"IFsInfo.MountPoint"))),
            removeFileSystemObjects: (s,paths)=>ExecuteGuestFileSystemObjectRemoveArray(s,
                (session,pathArray)=>{var hr=session.FsObjRemoveArray(pathArray,out var progress);return(hr,progress);},
                paths,"IGuestSession.FsObjRemoveArray"),
            moveFileSystemObjects: (s,sources,destination,options)=>ExecuteGuestFileSystemObjectMoveArray(s,
                (session,sourceArray,destinationValue,flags)=>{var hr=session.FsObjMoveArray(sourceArray,destinationValue,flags,out var progress);return(hr,progress);},
                sources,destination,options,"IGuestSession.FsObjMoveArray"),
            copyFileSystemObjects: (s,sources,destination,options)=>ExecuteGuestFileSystemObjectCopyArray(s,
                (session,sourceArray,destinationValue,flags)=>{var hr=session.FsObjCopyArray(sourceArray,destinationValue,flags,out var progress);return(hr,progress);},
                sources,destination,options,"IGuestSession.FsObjCopyArray"),
            setFileSystemObjectAcl: (s,path,follow,acl,mode)=>ExecuteGuestFileSystemObjectSetAcl(s,
                (session,pathValue,followFlag,aclValue,modeValue)=>session.FsObjSetACL(pathValue,followFlag,aclValue,modeValue),
                path,follow,acl,mode,"IGuestSession.FsObjSetACL"),
            subscribeEvents: (session,eventTypes)=>CreateGuestSessionEventSubscription<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IEventSource,VirtualBox.Interop.V7_0_6.IEventListener,VirtualBox.Interop.V7_0_6.IEvent>(
                session, s=>{var hr=s.EventSource(out var pointer);return(hr,pointer);},
                source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                (source,listener)=>source.UnregisterListener(listener),
                eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                 ReadGuestSessionEventPayloadV7_0_6,
                eventTypes),
            getFileHandles: session=>ReadGuestFileHandles<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IFile>(session,
                s=>{var hr=s.Files(out var value);return(hr,value);},
                file=>{var hr=file.Id(out var value);return(hr,value);},
                file=>{var hr=file.Filename(out var value);return(hr,value);}),
            getDirectoryNames: session=>ReadGuestDirectoryNames<VirtualBox.Interop.V7_0_6.IGuestSession,VirtualBox.Interop.V7_0_6.IDirectory>(session,
                s=>{var hr=s.Directories(out var value);return(hr,value);},
                directory=>{var hr=directory.DirectoryName(out var value);return(hr,value);}));

    private static VirtualBoxGuestSession CreateGuestSession(VirtualBox.Interop.V7_1_8.IGuest guest,string user,string password,string domain,string name) =>
        CreateGuestSessionCore<VirtualBox.Interop.V7_1_8.IGuest,VirtualBox.Interop.V7_1_8.IGuestSession>(guest,user,password,domain,name,
            (g,u,p,d,n)=>{var hr=g.CreateSession(u,p,d,n,out var session);return(hr,session);},s=>s.Close(),
            s=>{var hr=s.User(out var v);return(hr,v);},s=>{var hr=s.Domain(out var v);return(hr,v);},s=>{var hr=s.Name(out var v);return(hr,v);},
            s=>{var hr=s.Timeout(out var v);return(hr,v);},s=>{var hr=s.Status(out var v);return(hr,v.ToString());},
            (s,path,follow)=>{var hr=s.FileExists(path,follow,out var exists);return(hr,exists);},
            (s,path,follow)=>{var hr=s.DirectoryExists(path,follow,out var exists);return(hr,exists);},
            (s,path,follow)=>{var hr=s.FileQuerySize(path,follow,out var size);return(hr,size);},
            (s,path)=>{var hr=s.FsQueryFreeSpace(path,out var freeSpace);return(hr,freeSpace);},
            startProcessWithOptions: (s,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions)=>{
                
                return CreateGuestProcess<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IProcess>(s,(s,exe,args,cwd,env,flags,timeout)=>{var hr=s.ProcessCreate(exe,args,cwd,env,flags,timeout,out var process);return(hr,process);},executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,
                    p=>{var hr=p.PID(out var value);return(hr,value);},
                    p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                    p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                    (p,waitFor,waitTimeout)=>{var hr=p.WaitFor(waitFor,waitTimeout,out var reason);return(hr,(int)reason);},
                    (p,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                    p=>p.Terminate(),
                    p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                    p=>{var hr=p.Name(out var value);return(hr,value);},
                    p=>{var hr=p.Arguments(out var value);return(hr,value);},
                    p=>{var hr=p.Environment(out var value);return(hr,value);},
                    (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                    (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);}, subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V7_1_8.IProcess,VirtualBox.Interop.V7_1_8.IEventSource,VirtualBox.Interop.V7_1_8.IEventListener,VirtualBox.Interop.V7_1_8.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV7_1_8,
                    eventTypes));
            },
            startProcessEx: (s,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,affinity)=>{
                
                return CreateGuestProcess<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IProcess>(s,(s,exe,args,cwd,env,flags,timeout)=>{using var affinityArray=ComSafeArrayMarshaller.CreateInt64Array(affinity);var hr=s.ProcessCreateEx(exe,args,cwd,env,flags,timeout,VirtualBox.Interop.V7_1_8.ProcessPriority.Default,affinityArray.DangerousGetHandle(),out var process);return(hr,process);},executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,
                    p=>{var hr=p.PID(out var value);return(hr,value);},
                    p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                    p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                    (p,waitFor,waitTimeout)=>{var hr=p.WaitFor(waitFor,waitTimeout,out var reason);return(hr,(int)reason);},
                    (p,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                    p=>p.Terminate(),
                    p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                    p=>{var hr=p.Name(out var value);return(hr,value);},
                    p=>{var hr=p.Arguments(out var value);return(hr,value);},
                    p=>{var hr=p.Environment(out var value);return(hr,value);},
                    (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                    (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);},operationName:"IGuestSession.ProcessCreateEx", subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V7_1_8.IProcess,VirtualBox.Interop.V7_1_8.IEventSource,VirtualBox.Interop.V7_1_8.IEventListener,VirtualBox.Interop.V7_1_8.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV7_1_8,
                    eventTypes));
            },
            copyFileFromGuest: (s,guestPath,hostPath)=>ExecuteGuestFileCopy(s,
                (session,source,destination,flags)=>{var hr=session.FileCopyFromGuest(source,destination,flags,out var progress);return(hr,progress);},
                guestPath,hostPath,"IGuestSession.FileCopyFromGuest"),
            copyFileToGuest: (s,hostPath,guestPath)=>ExecuteGuestFileCopy(s,
                (session,source,destination,flags)=>{var hr=session.FileCopyToGuest(source,destination,flags,out var progress);return(hr,progress);},
                hostPath,guestPath,"IGuestSession.FileCopyToGuest"),
            copyFile: (s,source,destination,options)=>ExecuteGuestFileSystemCopy(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.FileCopy(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,BuildGuestFileCopyFlags(options),"IGuestSession.FileCopy"),
            copyDirectory: (s,source,destination,options)=>ExecuteGuestFileSystemCopy(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.DirectoryCopy(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: true),"IGuestSession.DirectoryCopy"),
            copyDirectoryFromGuest: (s,guestPath,hostPath,options)=>ExecuteGuestFileSystemCopy(s,
                (session,source,destination,flags)=>{var hr=session.DirectoryCopyFromGuest(source,destination,flags,out var progress);return(hr,progress);},
                guestPath,hostPath,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: true),"IGuestSession.DirectoryCopyFromGuest"),
            copyDirectoryToGuest: (s,hostPath,guestPath,options)=>ExecuteGuestFileSystemCopy(s,
                (session,source,destination,flags)=>{var hr=session.DirectoryCopyToGuest(source,destination,flags,out var progress);return(hr,progress);},
                hostPath,guestPath,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: true),"IGuestSession.DirectoryCopyToGuest"),
             copyFromGuest: (s,sources,filters,flags,destination)=>ExecuteGuestFileSystemBatchCopy(s,
                 (session,sourceArray,filterArray,flagArray,destinationValue)=>{var hr=session.CopyFromGuest(sourceArray,filterArray,flagArray,destinationValue,out var progress);return(hr,progress);},
                 sources,filters,flags,destination,"IGuestSession.CopyFromGuest"),
             copyToGuest: (s,sources,filters,flags,destination)=>ExecuteGuestFileSystemBatchCopy(s,
                 (session,sourceArray,filterArray,flagArray,destinationValue)=>{var hr=session.CopyToGuest(sourceArray,filterArray,flagArray,destinationValue,out var progress);return(hr,progress);},
                 sources,filters,flags,destination,"IGuestSession.CopyToGuest"),
            createDirectory: (s,path,mode,createParents)=>ExecuteGuestDirectoryCreate(s,(session,p,flags)=>session.DirectoryCreate(p,mode,flags),path,mode,createParents),
            removeDirectory: (s,path)=>ExecuteGuestPath(s,(session,p)=>session.DirectoryRemove(p),path,"IGuestSession.DirectoryRemove"),
            removeDirectoryRecursive: (s,path)=>ExecuteGuestProgressOperation(s,
                (session,p,flags)=>{var hr=session.DirectoryRemoveRecursive(p,flags,out var progress);return(hr,progress);},path,"IGuestSession.DirectoryRemoveRecursive"),
            removeFileSystemObject: (s,path)=>ExecuteGuestPath(s,(session,p)=>session.FsObjRemove(p),path,"IGuestSession.FsObjRemove"),
            fileSystemObjectExists: (s,path,follow)=>QueryGuestPath(s,path,(session,p,followFlag)=>{var hr=session.FsObjExists(p,followFlag,out var exists);return(hr,exists);},"IGuestSession.FsObjExists",follow),
            readFile: (s,path,bufferSize,timeout)=>ExecuteGuestFileRead<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_1_8.FileAccessMode.ReadOnly,VirtualBox.Interop.V7_1_8.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                file=>{var hr=file.QuerySize(out var size);return(hr,size);},
                (file,count,wait)=>{var hr=file.Read(count,wait,out var data);return(hr,data);},file=>file.Close(),path,bufferSize,timeout),
            writeFile: (s,path,contents,mode,bufferSize,timeout)=>ExecuteGuestFileWrite<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestFile>(s,
                (session,p,creationMode)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_1_8.FileAccessMode.WriteOnly,VirtualBox.Interop.V7_1_8.FileOpenAction.CreateOrReplace,creationMode,out var file);return(hr,file);},
                (file,data,wait)=>{var hr=file.Write(data,wait,out var written);return(hr,written);},file=>file.Close(),path,contents,mode,bufferSize,timeout),
            setFileSize: (s,path,size)=>ExecuteGuestFileSetSize<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_1_8.FileAccessMode.WriteOnly,VirtualBox.Interop.V7_1_8.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,length)=>file.SetSize(length),file=>file.Close(),path,size),
            readFileAt: (s,path,offset,count,timeout)=>ExecuteGuestFileReadAt<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_1_8.FileAccessMode.ReadOnly,VirtualBox.Interop.V7_1_8.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,position,length,wait)=>{var hr=file.ReadAt(position,length,wait,out var data);return(hr,data);},file=>file.Close(),path,offset,count,timeout),
            writeFileAt: (s,path,offset,contents,timeout)=>ExecuteGuestFileWriteAt<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_1_8.FileAccessMode.WriteOnly,VirtualBox.Interop.V7_1_8.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,position,data,wait)=>{var hr=file.WriteAt(position,data,wait,out var written);return(hr,written);},file=>file.Close(),path,offset,contents,timeout),
            openFile: (s,path,access,action,sharing,mode)=>CreateGuestFile<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestFile>(s,
                (session,p,a,o,sharingMode,creationMode)=>
                {
                    if (sharingMode == 0) { var hr=session.FileOpen(p,(VirtualBox.Interop.V7_1_8.FileAccessMode)a,(VirtualBox.Interop.V7_1_8.FileOpenAction)o,creationMode,out var legacyFile);return(hr,legacyFile); }
                    using var flags=ComSafeArrayMarshaller.CreateInt32Array(new[] { 0 });
                    var result=session.FileOpenEx(p,(VirtualBox.Interop.V7_1_8.FileAccessMode)a,(VirtualBox.Interop.V7_1_8.FileOpenAction)o,(VirtualBox.Interop.V7_1_8.FileSharingMode)sharingMode,creationMode,flags.DangerousGetHandle(),out var file);
                    return(result,file);
                },
                file=>file.Close(),
                (file,count,wait)=>{var hr=file.Read(count,wait,out var data);return(hr,data);},
                (file,data,wait)=>{var hr=file.Write(data,wait,out var written);return(hr,written);},
                (file,offset,origin)=>{var hr=file.Seek(offset,(VirtualBox.Interop.V7_1_8.FileSeekOrigin)(int)origin,out var position);return(hr,position);},
                file=>{var hr=file.QuerySize(out var size);return(hr,size);},
                (file,size)=>file.SetSize(size),
                file=>new VirtualBoxGuestFileHandleInformation(
                    ReadGuestValue(()=>{var hr=file.Id(out var value);return(hr,value);},"IFile.Id"),
                    ReadGuestValue(()=>{var hr=file.InitialSize(out var value);return(hr,value);},"IFile.InitialSize"),
                    ReadGuestValue(()=>{var hr=file.Offset(out var value);return(hr,value);},"IFile.Offset"),
                    (VirtualBoxGuestFileStatus)ReadGuestValue(()=>{var hr=file.Status(out var value);return(hr,(int)value);},"IFile.Status"),
                    ReadGuestBStr(()=>{var hr=file.Filename(out var value);return(hr,value);},"IFile.Filename"),
                    ReadGuestValue(()=>{var hr=file.CreationMode(out var value);return(hr,value);},"IFile.CreationMode"),
                    (VirtualBoxGuestFileOpenAction)ReadGuestValue(()=>{var hr=file.OpenAction(out var value);return(hr,(int)value);},"IFile.OpenAction"),
                    (VirtualBoxGuestFileAccessMode)ReadGuestValue(()=>{var hr=file.AccessMode(out var value);return(hr,(int)value);},"IFile.AccessMode")),
                file=>ExecuteGuestFileQueryInfo<VirtualBox.Interop.V7_1_8.IFsObjInfo>(
                    ()=>{var hr=file.QueryInfo(out var info);return(hr,info);},
                    info=>new VirtualBoxGuestFileInformation(
                        ReadGuestBStr(()=>{var hr=info.Name(out var value);return(hr,value);},"IFsObjInfo.Name"),
                        (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var value);return(hr,(int)value);},"IFsObjInfo.Type"),
                        ReadGuestBStr(()=>{var hr=info.FileAttributes(out var value);return(hr,value);},"IFsObjInfo.FileAttributes"),
                        ReadGuestValue(()=>{var hr=info.ObjectSize(out var value);return(hr,value);},"IFsObjInfo.ObjectSize"),
                        ReadGuestValue(()=>{var hr=info.AllocatedSize(out var value);return(hr,value);},"IFsObjInfo.AllocatedSize"),
                        ReadGuestValue(()=>{var hr=info.AccessTime(out var value);return(hr,value);},"IFsObjInfo.AccessTime"),
                        ReadGuestValue(()=>{var hr=info.BirthTime(out var value);return(hr,value);},"IFsObjInfo.BirthTime"),
                        ReadGuestValue(()=>{var hr=info.ChangeTime(out var value);return(hr,value);},"IFsObjInfo.ChangeTime"),
                        ReadGuestValue(()=>{var hr=info.ModificationTime(out var value);return(hr,value);},"IFsObjInfo.ModificationTime"),
                        ReadGuestValue(()=>{var hr=info.UID(out var value);return(hr,value);},"IFsObjInfo.UID"),
                        ReadGuestBStr(()=>{var hr=info.UserName(out var value);return(hr,value);},"IFsObjInfo.UserName"),
                        ReadGuestValue(()=>{var hr=info.GID(out var value);return(hr,value);},"IFsObjInfo.GID"),
                        ReadGuestBStr(()=>{var hr=info.GroupName(out var value);return(hr,value);},"IFsObjInfo.GroupName"),
                        ReadGuestValue(()=>{var hr=info.NodeId(out var value);return(hr,value);},"IFsObjInfo.NodeId"),
                        ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var value);return(hr,value);},"IFsObjInfo.NodeIdDevice"),
                        ReadGuestValue(()=>{var hr=info.HardLinks(out var value);return(hr,value);},"IFsObjInfo.HardLinks"),
                        ReadGuestValue(()=>{var hr=info.DeviceNumber(out var value);return(hr,value);},"IFsObjInfo.DeviceNumber"),
                        ReadGuestValue(()=>{var hr=info.GenerationId(out var value);return(hr,value);},"IFsObjInfo.GenerationId"),
                        ReadGuestValue(()=>{var hr=info.UserFlags(out var value);return(hr,value);},"IFsObjInfo.UserFlags")),"IFile.QueryInfo"),
                (file,acl,aclMode)=>file.SetACL(acl,aclMode),
                (file,offset,count,wait)=>{var hr=file.ReadAt(offset,count,wait,out var data);return(hr,data);},
                (file,offset,data,wait)=>{var hr=file.WriteAt(offset,data,wait,out var written);return(hr,written);},
                (file,eventTypes)=>CreateGuestFileEventSubscription<VirtualBox.Interop.V7_1_8.IGuestFile,VirtualBox.Interop.V7_1_8.IEventSource,VirtualBox.Interop.V7_1_8.IEventListener,VirtualBox.Interop.V7_1_8.IEvent>(
                    file,
                    guestFile=>{var hr=guestFile.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                    eventTypes),
                path,access,action,sharing,mode),
            createTemporaryFile: (s,templateName,mode,path,secure)=>CreateGuestTemporaryFilePath<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestFile>(s,
                 (session,templateValue,fileMode,pathValue,secureFlag)=>{var hr=session.FileCreateTemp(templateValue,fileMode,pathValue,secureFlag?1:0,out var file);return(hr,file);},
                 file=>{var hr=file.Filename(out var value);return(hr,value);},file=>file.Close(),templateName,mode,path,secure),
             openDirectory: (s,path,filter)=>CreateGuestDirectory<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestDirectory,VirtualBox.Interop.V7_1_8.IFsObjInfo>(s,
                (session,p,f,flags)=>{var hr=session.DirectoryOpen(p,f,flags,out var directory);return(hr,directory);},
                directory=>{var hr=directory.Read(out var info);return(hr,info);},
                directory=>directory.Rewind(),directory=>directory.Close(),path,filter,
                info=>
                {
                    var metadata = new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"));
                    return new VirtualBoxGuestDirectoryEntry(metadata.Name, metadata.Type, metadata);
                },
                subscribeEvents: (directory,eventTypes)=>CreateGuestDirectoryEventSubscription<
                    VirtualBox.Interop.V7_1_8.IGuestDirectory,VirtualBox.Interop.V7_1_8.IEventSource,VirtualBox.Interop.V7_1_8.IEventListener,VirtualBox.Interop.V7_1_8.IEvent>(
                    directory, d=>{var hr=d.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestDirectoryEventPayloadV7_1_8,
                    eventTypes)),

            scheduleEnvironmentVariable: (s,name,value)=>ExecuteGuestEnvironmentSet(s,(session,n,v)=>session.EnvironmentScheduleSet(n,v),name,value),
            unscheduleEnvironmentVariable: (s,name)=>ExecuteGuestEnvironmentUnset(s,(session,n)=>session.EnvironmentScheduleUnset(n),name),
            getBaseEnvironmentVariable: (s,name)=>ExecuteGuestEnvironmentGet(s,(session,n)=>{var hr=session.EnvironmentGetBaseVariable(n,out var value);return(hr,value);},name),
            baseEnvironmentVariableExists: (s,name)=>ExecuteGuestEnvironmentExists(s,(session,n)=>{var hr=session.EnvironmentDoesBaseVariableExist(n,out var exists);return(hr,exists);},name),
            createTemporaryDirectory: (s,templateName,mode,path,secure)=>ExecuteGuestDirectoryCreateTemp(s,
                (session,template,creationMode,parent,isSecure)=>{var hr=session.DirectoryCreateTemp(template,creationMode,parent,isSecure,out var directory);return(hr,directory);},templateName,mode,path,secure),
            createSymbolicLink: (s,link,target,type)=>ExecuteGuestSymbolicLinkCreate(s,
                (session,l,t,kind)=>session.SymlinkCreate(l,t,(VirtualBox.Interop.V7_1_8.SymlinkType)(int)kind),link,target,type),
            symbolicLinkExists: (s,path)=>QueryGuestPath(s,path,(session,p,follow)=>{var hr=session.SymlinkExists(p,out var exists);return(hr,exists);},"IGuestSession.SymlinkExists"),
            readSymbolicLink: (s,path)=>ReadGuestSymbolicLink(s,(session,p,flags)=>{var hr=session.SymlinkRead(p,flags,out var target);return(hr,target);},path),
            renameFileSystemObject: (s,oldPath,newPath,replace)=>ExecuteGuestFileSystemObjectRename(s,
                (session,oldValue,newValue,flags)=>session.FsObjRename(oldValue,newValue,flags),oldPath,newPath,replace),
            moveFileSystemObject: (s,source,destination,options)=>ExecuteGuestFileSystemObjectMove(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.FsObjMove(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,options),
            getId: s=>{var hr=s.Id(out var value);return(hr,value);},
            getProtocolVersion: s=>{var hr=s.ProtocolVersion(out var value);return(hr,value);},
            waitForArray: (s,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=s.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
            getProcessIds: s=>ReadGuestProcessIds<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IProcess>(s,
                session=>{var hr=session.Processes(out var processes);return(hr,processes);},
                process=>{var hr=process.PID(out var processId);return(hr,processId);}),
            getProcess: (s,pid)=>GetGuestProcess<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IProcess>(s,pid,
                (session,processId)=>{var hr=session.ProcessGet(processId,out var pointer);return(hr,pointer);},
                p=>{var hr=p.PID(out var value);return(hr,value);},
                p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                (p,flags,timeout)=>{var hr=p.WaitFor(flags,timeout,out var reason);return(hr,(int)reason);},
                (p,waitFlags,timeout)=>{var values=new List<int>(waitFlags.Count);foreach(var flag in waitFlags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                p=>p.Terminate(),
                p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                p=>{var hr=p.Name(out var value);return(hr,value);},
                p=>{var hr=p.Arguments(out var value);return(hr,value);},
                p=>{var hr=p.Environment(out var value);return(hr,value);},
                (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);}, subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V7_1_8.IProcess,VirtualBox.Interop.V7_1_8.IEventSource,VirtualBox.Interop.V7_1_8.IEventListener,VirtualBox.Interop.V7_1_8.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV7_1_8,
                    eventTypes)),
            getEnvironmentBase: s=>{var hr=s.EnvironmentBase(out var value);return(hr,value);},
            getEnvironmentChanges: s=>{var hr=s.EnvironmentChanges(out var value);return(hr,value);},
            setEnvironmentChanges: (s,value)=>s.EnvironmentChanges(value),
            getCurrentDirectory: s=>{var hr=s.CurrentDirectory(out var value);return(hr,value);},
            setCurrentDirectory: (s,value)=>s.CurrentDirectory(value),
            getUserHome: s=>{var hr=s.UserHome(out var value);return(hr,value);},
            getUserDocuments: s=>{var hr=s.UserDocuments(out var value);return(hr,value);},
            getPathStyle: s=>{var hr=s.PathStyle(out var value);return(hr,(int)value);},
            getMountPoints: s=>{var hr=s.MountPoints(out var value);return(hr,value);},
            getDirectoryContents: (s,path,filter)=>ExecuteGuestDirectoryContents<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestDirectory,VirtualBox.Interop.V7_1_8.IFsObjInfo>(s,
                (session,p,f,flags)=>{var hr=session.DirectoryOpen(p,f,flags,out var directory);return(hr,directory);},
                directory=>{var hr=directory.Read(out var info);return(hr,info);},
                directory=>directory.Close(),path,filter,
                info=>
                {
                    var metadata = new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"));
                    return new VirtualBoxGuestDirectoryEntry(metadata.Name, metadata.Type, metadata);
                }),
            getFileInformation: (s,path,follow)=>ExecuteGuestFileInformation<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IFsObjInfo>(s,
                (session,p,f)=>{var hr=session.FsObjQueryInfo(p,f,out var info);return(hr,info);},path,follow,
                info=>new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"))),
            getFileSystemInformation: (s,path)=>ExecuteGuestFileSystemInformation<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IGuestFsInfo>(s,
                (session,p)=>{var hr=session.FsQueryInfo(p,out var info);return(hr,info);},path,
                info=>new VirtualBoxGuestFileSystemInformation(
                    ReadGuestValue(()=>{var hr=info.FreeSize(out var value);return(hr,value);},"IFsInfo.FreeSize"),
                    ReadGuestValue(()=>{var hr=info.TotalSize(out var value);return(hr,value);},"IFsInfo.TotalSize"),
                    ReadGuestValue(()=>{var hr=info.BlockSize(out var value);return(hr,value);},"IFsInfo.BlockSize"),
                    ReadGuestValue(()=>{var hr=info.SectorSize(out var value);return(hr,value);},"IFsInfo.SectorSize"),
                    ReadGuestValue(()=>{var hr=info.SerialNumber(out var value);return(hr,value);},"IFsInfo.SerialNumber"),
                    ReadGuestValue(()=>{var hr=info.IsRemote(out var value);return(hr,value);},"IFsInfo.IsRemote")!=0,
                    ReadGuestValue(()=>{var hr=info.IsCaseSensitive(out var value);return(hr,value);},"IFsInfo.IsCaseSensitive")!=0,
                    ReadGuestValue(()=>{var hr=info.IsReadOnly(out var value);return(hr,value);},"IFsInfo.IsReadOnly")!=0,
                    ReadGuestValue(()=>{var hr=info.IsCompressed(out var value);return(hr,value);},"IFsInfo.IsCompressed")!=0,
                    ReadGuestValue(()=>{var hr=info.SupportsFileCompression(out var value);return(hr,value);},"IFsInfo.SupportsFileCompression")!=0,
                    ReadGuestValue(()=>{var hr=info.MaxComponent(out var value);return(hr,value);},"IFsInfo.MaxComponent"),
                    ReadGuestBStr(()=>{var hr=info.Type(out var value);return(hr,value);},"IFsInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.Label(out var value);return(hr,value);},"IFsInfo.Label"),
                    ReadGuestBStr(()=>{var hr=info.MountPoint(out var value);return(hr,value);},"IFsInfo.MountPoint"))),
            removeFileSystemObjects: (s,paths)=>ExecuteGuestFileSystemObjectRemoveArray(s,
                (session,pathArray)=>{var hr=session.FsObjRemoveArray(pathArray,out var progress);return(hr,progress);},
                paths,"IGuestSession.FsObjRemoveArray"),
            moveFileSystemObjects: (s,sources,destination,options)=>ExecuteGuestFileSystemObjectMoveArray(s,
                (session,sourceArray,destinationValue,flags)=>{var hr=session.FsObjMoveArray(sourceArray,destinationValue,flags,out var progress);return(hr,progress);},
                sources,destination,options,"IGuestSession.FsObjMoveArray"),
            copyFileSystemObjects: (s,sources,destination,options)=>ExecuteGuestFileSystemObjectCopyArray(s,
                (session,sourceArray,destinationValue,flags)=>{var hr=session.FsObjCopyArray(sourceArray,destinationValue,flags,out var progress);return(hr,progress);},
                sources,destination,options,"IGuestSession.FsObjCopyArray"),
            setFileSystemObjectAcl: (s,path,follow,acl,mode)=>ExecuteGuestFileSystemObjectSetAcl(s,
                (session,pathValue,followFlag,aclValue,modeValue)=>session.FsObjSetACL(pathValue,followFlag,aclValue,modeValue),
                path,follow,acl,mode,"IGuestSession.FsObjSetACL"),
            subscribeEvents: (session,eventTypes)=>CreateGuestSessionEventSubscription<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IEventSource,VirtualBox.Interop.V7_1_8.IEventListener,VirtualBox.Interop.V7_1_8.IEvent>(
                session, s=>{var hr=s.EventSource(out var pointer);return(hr,pointer);},
                source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                (source,listener)=>source.UnregisterListener(listener),
                eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                 ReadGuestSessionEventPayloadV7_1_8,
                eventTypes),
            getFileHandles: session=>ReadGuestFileHandles<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IFile>(session,
                s=>{var hr=s.Files(out var value);return(hr,value);},
                file=>{var hr=file.Id(out var value);return(hr,value);},
                file=>{var hr=file.Filename(out var value);return(hr,value);}),
            getDirectoryNames: session=>ReadGuestDirectoryNames<VirtualBox.Interop.V7_1_8.IGuestSession,VirtualBox.Interop.V7_1_8.IDirectory>(session,
                s=>{var hr=s.Directories(out var value);return(hr,value);},
                directory=>{var hr=directory.DirectoryName(out var value);return(hr,value);}));

    private static VirtualBoxGuestSession CreateGuestSession(VirtualBox.Interop.V7_2_24.IGuest guest,string user,string password,string domain,string name) =>
        CreateGuestSessionCore<VirtualBox.Interop.V7_2_24.IGuest,VirtualBox.Interop.V7_2_24.IGuestSession>(guest,user,password,domain,name,
            (g,u,p,d,n)=>{var hr=g.CreateSession(u,p,d,n,out var session);return(hr,session);},s=>s.Close(),
            s=>{var hr=s.User(out var v);return(hr,v);},s=>{var hr=s.Domain(out var v);return(hr,v);},s=>{var hr=s.Name(out var v);return(hr,v);},
            s=>{var hr=s.Timeout(out var v);return(hr,v);},s=>{var hr=s.Status(out var v);return(hr,v.ToString());},
            (s,path,follow)=>{var hr=s.FileExists(path,follow,out var exists);return(hr,exists);},
            (s,path,follow)=>{var hr=s.DirectoryExists(path,follow,out var exists);return(hr,exists);},
            (s,path,follow)=>{var hr=s.FileQuerySize(path,follow,out var size);return(hr,size);},
            (s,path)=>{var hr=s.FsQueryFreeSpace(path,out var freeSpace);return(hr,freeSpace);},
            startProcessWithOptions: (s,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions)=>{
                
                return CreateGuestProcess<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IProcess>(s,(s,exe,args,cwd,env,flags,timeout)=>{var hr=s.ProcessCreate(exe,args,cwd,env,flags,timeout,out var process);return(hr,process);},executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,
                    p=>{var hr=p.PID(out var value);return(hr,value);},
                    p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                    p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                    (p,waitFor,waitTimeout)=>{var hr=p.WaitFor(waitFor,waitTimeout,out var reason);return(hr,(int)reason);},
                    (p,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                    p=>p.Terminate(),
                    p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                    p=>{var hr=p.Name(out var value);return(hr,value);},
                    p=>{var hr=p.Arguments(out var value);return(hr,value);},
                    p=>{var hr=p.Environment(out var value);return(hr,value);},
                    (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                    (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);}, subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V7_2_24.IProcess,VirtualBox.Interop.V7_2_24.IEventSource,VirtualBox.Interop.V7_2_24.IEventListener,VirtualBox.Interop.V7_2_24.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV7_2_24,
                    eventTypes));
            },
            startProcessEx: (s,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,affinity)=>{
                
                return CreateGuestProcess<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IProcess>(s,(s,exe,args,cwd,env,flags,timeout)=>{using var affinityArray=ComSafeArrayMarshaller.CreateInt64Array(affinity);var hr=s.ProcessCreateEx(exe,args,cwd,env,flags,timeout,VirtualBox.Interop.V7_2_24.ProcessPriority.Default,affinityArray.DangerousGetHandle(),out var process);return(hr,process);},executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,
                    p=>{var hr=p.PID(out var value);return(hr,value);},
                    p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                    p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                    (p,waitFor,waitTimeout)=>{var hr=p.WaitFor(waitFor,waitTimeout,out var reason);return(hr,(int)reason);},
                    (p,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                    p=>p.Terminate(),
                    p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                    p=>{var hr=p.Name(out var value);return(hr,value);},
                    p=>{var hr=p.Arguments(out var value);return(hr,value);},
                    p=>{var hr=p.Environment(out var value);return(hr,value);},
                    (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                    (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);},operationName:"IGuestSession.ProcessCreateEx", subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V7_2_24.IProcess,VirtualBox.Interop.V7_2_24.IEventSource,VirtualBox.Interop.V7_2_24.IEventListener,VirtualBox.Interop.V7_2_24.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV7_2_24,
                    eventTypes));
            },
            copyFileFromGuest: (s,guestPath,hostPath)=>ExecuteGuestFileCopy(s,
                (session,source,destination,flags)=>{var hr=session.FileCopyFromGuest(source,destination,flags,out var progress);return(hr,progress);},
                guestPath,hostPath,"IGuestSession.FileCopyFromGuest"),
            copyFileToGuest: (s,hostPath,guestPath)=>ExecuteGuestFileCopy(s,
                (session,source,destination,flags)=>{var hr=session.FileCopyToGuest(source,destination,flags,out var progress);return(hr,progress);},
                hostPath,guestPath,"IGuestSession.FileCopyToGuest"),
            copyFile: (s,source,destination,options)=>ExecuteGuestFileSystemCopy(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.FileCopy(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,BuildGuestFileCopyFlags(options),"IGuestSession.FileCopy"),
            copyDirectory: (s,source,destination,options)=>ExecuteGuestFileSystemCopy(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.DirectoryCopy(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: true),"IGuestSession.DirectoryCopy"),
            copyDirectoryFromGuest: (s,guestPath,hostPath,options)=>ExecuteGuestFileSystemCopy(s,
                (session,source,destination,flags)=>{var hr=session.DirectoryCopyFromGuest(source,destination,flags,out var progress);return(hr,progress);},
                guestPath,hostPath,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: true),"IGuestSession.DirectoryCopyFromGuest"),
            copyDirectoryToGuest: (s,hostPath,guestPath,options)=>ExecuteGuestFileSystemCopy(s,
                (session,source,destination,flags)=>{var hr=session.DirectoryCopyToGuest(source,destination,flags,out var progress);return(hr,progress);},
                hostPath,guestPath,BuildGuestDirectoryCopyFlags(options, supportsAdvancedOptions: true),"IGuestSession.DirectoryCopyToGuest"),
             copyFromGuest: (s,sources,filters,flags,destination)=>ExecuteGuestFileSystemBatchCopy(s,
                 (session,sourceArray,filterArray,flagArray,destinationValue)=>{var hr=session.CopyFromGuest(sourceArray,filterArray,flagArray,destinationValue,out var progress);return(hr,progress);},
                 sources,filters,flags,destination,"IGuestSession.CopyFromGuest"),
             copyToGuest: (s,sources,filters,flags,destination)=>ExecuteGuestFileSystemBatchCopy(s,
                 (session,sourceArray,filterArray,flagArray,destinationValue)=>{var hr=session.CopyToGuest(sourceArray,filterArray,flagArray,destinationValue,out var progress);return(hr,progress);},
                 sources,filters,flags,destination,"IGuestSession.CopyToGuest"),
            createDirectory: (s,path,mode,createParents)=>ExecuteGuestDirectoryCreate(s,(session,p,flags)=>session.DirectoryCreate(p,mode,flags),path,mode,createParents),
            removeDirectory: (s,path)=>ExecuteGuestPath(s,(session,p)=>session.DirectoryRemove(p),path,"IGuestSession.DirectoryRemove"),
            removeDirectoryRecursive: (s,path)=>ExecuteGuestProgressOperation(s,
                (session,p,flags)=>{var hr=session.DirectoryRemoveRecursive(p,flags,out var progress);return(hr,progress);},path,"IGuestSession.DirectoryRemoveRecursive"),
            removeFileSystemObject: (s,path)=>ExecuteGuestPath(s,(session,p)=>session.FsObjRemove(p),path,"IGuestSession.FsObjRemove"),
            fileSystemObjectExists: (s,path,follow)=>QueryGuestPath(s,path,(session,p,followFlag)=>{var hr=session.FsObjExists(p,followFlag,out var exists);return(hr,exists);},"IGuestSession.FsObjExists",follow),
            readFile: (s,path,bufferSize,timeout)=>ExecuteGuestFileRead<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_2_24.FileAccessMode.ReadOnly,VirtualBox.Interop.V7_2_24.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                file=>{var hr=file.QuerySize(out var size);return(hr,size);},
                (file,count,wait)=>{var hr=file.Read(count,wait,out var data);return(hr,data);},file=>file.Close(),path,bufferSize,timeout),
            writeFile: (s,path,contents,mode,bufferSize,timeout)=>ExecuteGuestFileWrite<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestFile>(s,
                (session,p,creationMode)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_2_24.FileAccessMode.WriteOnly,VirtualBox.Interop.V7_2_24.FileOpenAction.CreateOrReplace,creationMode,out var file);return(hr,file);},
                (file,data,wait)=>{var hr=file.Write(data,wait,out var written);return(hr,written);},file=>file.Close(),path,contents,mode,bufferSize,timeout),
            setFileSize: (s,path,size)=>ExecuteGuestFileSetSize<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_2_24.FileAccessMode.WriteOnly,VirtualBox.Interop.V7_2_24.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,length)=>file.SetSize(length),file=>file.Close(),path,size),
            readFileAt: (s,path,offset,count,timeout)=>ExecuteGuestFileReadAt<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_2_24.FileAccessMode.ReadOnly,VirtualBox.Interop.V7_2_24.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,position,length,wait)=>{var hr=file.ReadAt(position,length,wait,out var data);return(hr,data);},file=>file.Close(),path,offset,count,timeout),
            writeFileAt: (s,path,offset,contents,timeout)=>ExecuteGuestFileWriteAt<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestFile>(s,
                (session,p)=>{var hr=session.FileOpen(p,VirtualBox.Interop.V7_2_24.FileAccessMode.WriteOnly,VirtualBox.Interop.V7_2_24.FileOpenAction.OpenExisting,0,out var file);return(hr,file);},
                (file,position,data,wait)=>{var hr=file.WriteAt(position,data,wait,out var written);return(hr,written);},file=>file.Close(),path,offset,contents,timeout),
            openFile: (s,path,access,action,sharing,mode)=>CreateGuestFile<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestFile>(s,
                (session,p,a,o,sharingMode,creationMode)=>
                {
                    if (sharingMode == 0) { var hr=session.FileOpen(p,(VirtualBox.Interop.V7_2_24.FileAccessMode)a,(VirtualBox.Interop.V7_2_24.FileOpenAction)o,creationMode,out var legacyFile);return(hr,legacyFile); }
                    using var flags=ComSafeArrayMarshaller.CreateInt32Array(new[] { 0 });
                    var result=session.FileOpenEx(p,(VirtualBox.Interop.V7_2_24.FileAccessMode)a,(VirtualBox.Interop.V7_2_24.FileOpenAction)o,(VirtualBox.Interop.V7_2_24.FileSharingMode)sharingMode,creationMode,flags.DangerousGetHandle(),out var file);
                    return(result,file);
                },
                file=>file.Close(),
                (file,count,wait)=>{var hr=file.Read(count,wait,out var data);return(hr,data);},
                (file,data,wait)=>{var hr=file.Write(data,wait,out var written);return(hr,written);},
                (file,offset,origin)=>{var hr=file.Seek(offset,(VirtualBox.Interop.V7_2_24.FileSeekOrigin)(int)origin,out var position);return(hr,position);},
                file=>{var hr=file.QuerySize(out var size);return(hr,size);},
                (file,size)=>file.SetSize(size),
                file=>new VirtualBoxGuestFileHandleInformation(
                    ReadGuestValue(()=>{var hr=file.Id(out var value);return(hr,value);},"IFile.Id"),
                    ReadGuestValue(()=>{var hr=file.InitialSize(out var value);return(hr,value);},"IFile.InitialSize"),
                    ReadGuestValue(()=>{var hr=file.Offset(out var value);return(hr,value);},"IFile.Offset"),
                    (VirtualBoxGuestFileStatus)ReadGuestValue(()=>{var hr=file.Status(out var value);return(hr,(int)value);},"IFile.Status"),
                    ReadGuestBStr(()=>{var hr=file.Filename(out var value);return(hr,value);},"IFile.Filename"),
                    ReadGuestValue(()=>{var hr=file.CreationMode(out var value);return(hr,value);},"IFile.CreationMode"),
                    (VirtualBoxGuestFileOpenAction)ReadGuestValue(()=>{var hr=file.OpenAction(out var value);return(hr,(int)value);},"IFile.OpenAction"),
                    (VirtualBoxGuestFileAccessMode)ReadGuestValue(()=>{var hr=file.AccessMode(out var value);return(hr,(int)value);},"IFile.AccessMode")),
                file=>ExecuteGuestFileQueryInfo<VirtualBox.Interop.V7_2_24.IFsObjInfo>(
                    ()=>{var hr=file.QueryInfo(out var info);return(hr,info);},
                    info=>new VirtualBoxGuestFileInformation(
                        ReadGuestBStr(()=>{var hr=info.Name(out var value);return(hr,value);},"IFsObjInfo.Name"),
                        (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var value);return(hr,(int)value);},"IFsObjInfo.Type"),
                        ReadGuestBStr(()=>{var hr=info.FileAttributes(out var value);return(hr,value);},"IFsObjInfo.FileAttributes"),
                        ReadGuestValue(()=>{var hr=info.ObjectSize(out var value);return(hr,value);},"IFsObjInfo.ObjectSize"),
                        ReadGuestValue(()=>{var hr=info.AllocatedSize(out var value);return(hr,value);},"IFsObjInfo.AllocatedSize"),
                        ReadGuestValue(()=>{var hr=info.AccessTime(out var value);return(hr,value);},"IFsObjInfo.AccessTime"),
                        ReadGuestValue(()=>{var hr=info.BirthTime(out var value);return(hr,value);},"IFsObjInfo.BirthTime"),
                        ReadGuestValue(()=>{var hr=info.ChangeTime(out var value);return(hr,value);},"IFsObjInfo.ChangeTime"),
                        ReadGuestValue(()=>{var hr=info.ModificationTime(out var value);return(hr,value);},"IFsObjInfo.ModificationTime"),
                        ReadGuestValue(()=>{var hr=info.UID(out var value);return(hr,value);},"IFsObjInfo.UID"),
                        ReadGuestBStr(()=>{var hr=info.UserName(out var value);return(hr,value);},"IFsObjInfo.UserName"),
                        ReadGuestValue(()=>{var hr=info.GID(out var value);return(hr,value);},"IFsObjInfo.GID"),
                        ReadGuestBStr(()=>{var hr=info.GroupName(out var value);return(hr,value);},"IFsObjInfo.GroupName"),
                        ReadGuestValue(()=>{var hr=info.NodeId(out var value);return(hr,value);},"IFsObjInfo.NodeId"),
                        ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var value);return(hr,value);},"IFsObjInfo.NodeIdDevice"),
                        ReadGuestValue(()=>{var hr=info.HardLinks(out var value);return(hr,value);},"IFsObjInfo.HardLinks"),
                        ReadGuestValue(()=>{var hr=info.DeviceNumber(out var value);return(hr,value);},"IFsObjInfo.DeviceNumber"),
                        ReadGuestValue(()=>{var hr=info.GenerationId(out var value);return(hr,value);},"IFsObjInfo.GenerationId"),
                        ReadGuestValue(()=>{var hr=info.UserFlags(out var value);return(hr,value);},"IFsObjInfo.UserFlags")),"IFile.QueryInfo"),
                (file,acl,aclMode)=>file.SetACL(acl,aclMode),
                (file,offset,count,wait)=>{var hr=file.ReadAt(offset,count,wait,out var data);return(hr,data);},
                (file,offset,data,wait)=>{var hr=file.WriteAt(offset,data,wait,out var written);return(hr,written);},
                (file,eventTypes)=>CreateGuestFileEventSubscription<VirtualBox.Interop.V7_2_24.IGuestFile,VirtualBox.Interop.V7_2_24.IEventSource,VirtualBox.Interop.V7_2_24.IEventListener,VirtualBox.Interop.V7_2_24.IEvent>(
                    file,
                    guestFile=>{var hr=guestFile.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                    eventTypes),
                path,access,action,sharing,mode),
            createTemporaryFile: (s,templateName,mode,path,secure)=>CreateGuestTemporaryFilePath<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestFile>(s,
                 (session,templateValue,fileMode,pathValue,secureFlag)=>{var hr=session.FileCreateTemp(templateValue,fileMode,pathValue,secureFlag?1:0,out var file);return(hr,file);},
                 file=>{var hr=file.Filename(out var value);return(hr,value);},file=>file.Close(),templateName,mode,path,secure),
             openDirectory: (s,path,filter)=>CreateGuestDirectory<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestDirectory,VirtualBox.Interop.V7_2_24.IFsObjInfo>(s,
                (session,p,f,flags)=>{var hr=session.DirectoryOpen(p,f,flags,out var directory);return(hr,directory);},
                directory=>{var hr=directory.Read(out var info);return(hr,info);},
                directory=>directory.Rewind(),directory=>directory.Close(),path,filter,
                info=>
                {
                    var metadata = new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"));
                    return new VirtualBoxGuestDirectoryEntry(metadata.Name, metadata.Type, metadata);
                },
                subscribeEvents: (directory,eventTypes)=>CreateGuestDirectoryEventSubscription<
                    VirtualBox.Interop.V7_2_24.IGuestDirectory,VirtualBox.Interop.V7_2_24.IEventSource,VirtualBox.Interop.V7_2_24.IEventListener,VirtualBox.Interop.V7_2_24.IEvent>(
                    directory, d=>{var hr=d.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestDirectoryEventPayloadV7_2_24,
                    eventTypes)),

            scheduleEnvironmentVariable: (s,name,value)=>ExecuteGuestEnvironmentSet(s,(session,n,v)=>session.EnvironmentScheduleSet(n,v),name,value),
            unscheduleEnvironmentVariable: (s,name)=>ExecuteGuestEnvironmentUnset(s,(session,n)=>session.EnvironmentScheduleUnset(n),name),
            getBaseEnvironmentVariable: (s,name)=>ExecuteGuestEnvironmentGet(s,(session,n)=>{var hr=session.EnvironmentGetBaseVariable(n,out var value);return(hr,value);},name),
            baseEnvironmentVariableExists: (s,name)=>ExecuteGuestEnvironmentExists(s,(session,n)=>{var hr=session.EnvironmentDoesBaseVariableExist(n,out var exists);return(hr,exists);},name),
            createTemporaryDirectory: (s,templateName,mode,path,secure)=>ExecuteGuestDirectoryCreateTemp(s,
                (session,template,creationMode,parent,isSecure)=>{var hr=session.DirectoryCreateTemp(template,creationMode,parent,isSecure,out var directory);return(hr,directory);},templateName,mode,path,secure),
            createSymbolicLink: (s,link,target,type)=>ExecuteGuestSymbolicLinkCreate(s,
                (session,l,t,kind)=>session.SymlinkCreate(l,t,(VirtualBox.Interop.V7_2_24.SymlinkType)(int)kind),link,target,type),
            symbolicLinkExists: (s,path)=>QueryGuestPath(s,path,(session,p,follow)=>{var hr=session.SymlinkExists(p,out var exists);return(hr,exists);},"IGuestSession.SymlinkExists"),
            readSymbolicLink: (s,path)=>ReadGuestSymbolicLink(s,(session,p,flags)=>{var hr=session.SymlinkRead(p,flags,out var target);return(hr,target);},path),
            renameFileSystemObject: (s,oldPath,newPath,replace)=>ExecuteGuestFileSystemObjectRename(s,
                (session,oldValue,newValue,flags)=>session.FsObjRename(oldValue,newValue,flags),oldPath,newPath,replace),
            moveFileSystemObject: (s,source,destination,options)=>ExecuteGuestFileSystemObjectMove(s,
                (session,sourceValue,destinationValue,flags)=>{var hr=session.FsObjMove(sourceValue,destinationValue,flags,out var progress);return(hr,progress);},
                source,destination,options),
            getId: s=>{var hr=s.Id(out var value);return(hr,value);},
            getProtocolVersion: s=>{var hr=s.ProtocolVersion(out var value);return(hr,value);},
            waitForArray: (s,flags,timeout)=>{var values=new List<int>(flags.Count);foreach(var flag in flags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=s.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
            getProcessIds: s=>ReadGuestProcessIds<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IProcess>(s,
                session=>{var hr=session.Processes(out var processes);return(hr,processes);},
                process=>{var hr=process.PID(out var processId);return(hr,processId);}),
            getProcess: (s,pid)=>GetGuestProcess<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IProcess>(s,pid,
                (session,processId)=>{var hr=session.ProcessGet(processId,out var pointer);return(hr,pointer);},
                p=>{var hr=p.PID(out var value);return(hr,value);},
                p=>{var hr=p.Status(out var value);return(hr,(int)value);},
                p=>{var hr=p.ExitCode(out var value);return(hr,value);},
                (p,flags,timeout)=>{var hr=p.WaitFor(flags,timeout,out var reason);return(hr,(int)reason);},
                (p,waitFlags,timeout)=>{var values=new List<int>(waitFlags.Count);foreach(var flag in waitFlags)values.Add((int)flag);using var array=ComSafeArrayMarshaller.CreateInt32Array(values);var hr=p.WaitForArray(array.DangerousGetHandle(),timeout,out var reason);return(hr,(int)reason);},
                p=>p.Terminate(),
                p=>{var hr=p.ExecutablePath(out var value);return(hr,value);},
                p=>{var hr=p.Name(out var value);return(hr,value);},
                p=>{var hr=p.Arguments(out var value);return(hr,value);},
                p=>{var hr=p.Environment(out var value);return(hr,value);},
                (p,handle,toRead,timeout)=>{var hr=p.Read(handle,toRead,timeout,out var data);return(hr,data);},
                (p,handle,flags,data,timeout)=>{var hr=p.Write(handle,flags,data,timeout,out var written);return(hr,written);}, subscribeEvents: (process,eventTypes)=>CreateGuestProcessEventSubscription<VirtualBox.Interop.V7_2_24.IProcess,VirtualBox.Interop.V7_2_24.IEventSource,VirtualBox.Interop.V7_2_24.IEventListener,VirtualBox.Interop.V7_2_24.IEvent>(
                    process, p=>{var hr=p.EventSource(out var pointer);return(hr,pointer);},
                    source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                    (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                    (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                    (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                    (source,listener)=>source.UnregisterListener(listener),
                    eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                     ReadGuestProcessEventPayloadV7_2_24,
                    eventTypes)),
            getEnvironmentBase: s=>{var hr=s.EnvironmentBase(out var value);return(hr,value);},
            getEnvironmentChanges: s=>{var hr=s.EnvironmentChanges(out var value);return(hr,value);},
            setEnvironmentChanges: (s,value)=>s.EnvironmentChanges(value),
            getCurrentDirectory: s=>{var hr=s.CurrentDirectory(out var value);return(hr,value);},
            setCurrentDirectory: (s,value)=>s.CurrentDirectory(value),
            getUserHome: s=>{var hr=s.UserHome(out var value);return(hr,value);},
            getUserDocuments: s=>{var hr=s.UserDocuments(out var value);return(hr,value);},
            getPathStyle: s=>{var hr=s.PathStyle(out var value);return(hr,(int)value);},
            getMountPoints: s=>{var hr=s.MountPoints(out var value);return(hr,value);},
            getDirectoryContents: (s,path,filter)=>ExecuteGuestDirectoryContents<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestDirectory,VirtualBox.Interop.V7_2_24.IFsObjInfo>(s,
                (session,p,f,flags)=>{var hr=session.DirectoryOpen(p,f,flags,out var directory);return(hr,directory);},
                directory=>{var hr=directory.Read(out var info);return(hr,info);},
                directory=>directory.Close(),path,filter,
                info=>
                {
                    var metadata = new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"));
                    return new VirtualBoxGuestDirectoryEntry(metadata.Name, metadata.Type, metadata);
                }),
            getFileInformation: (s,path,follow)=>ExecuteGuestFileInformation<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IFsObjInfo>(s,
                (session,p,f)=>{var hr=session.FsObjQueryInfo(p,f,out var info);return(hr,info);},path,follow,
                info=>new VirtualBoxGuestFileInformation(
                    ReadGuestBStr(()=>{var hr=info.Name(out var v);return(hr,v);},"IFsObjInfo.Name"),
                    (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var v);return(hr,(int)v);},"IFsObjInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.FileAttributes(out var v);return(hr,v);},"IFsObjInfo.FileAttributes"),
                    ReadGuestValue(()=>{var hr=info.ObjectSize(out var v);return(hr,v);},"IFsObjInfo.ObjectSize"),
                    ReadGuestValue(()=>{var hr=info.AllocatedSize(out var v);return(hr,v);},"IFsObjInfo.AllocatedSize"),
                    ReadGuestValue(()=>{var hr=info.AccessTime(out var v);return(hr,v);},"IFsObjInfo.AccessTime"),
                    ReadGuestValue(()=>{var hr=info.BirthTime(out var v);return(hr,v);},"IFsObjInfo.BirthTime"),
                    ReadGuestValue(()=>{var hr=info.ChangeTime(out var v);return(hr,v);},"IFsObjInfo.ChangeTime"),
                    ReadGuestValue(()=>{var hr=info.ModificationTime(out var v);return(hr,v);},"IFsObjInfo.ModificationTime"),
                    ReadGuestValue(()=>{var hr=info.UID(out var v);return(hr,v);},"IFsObjInfo.UID"),
                    ReadGuestBStr(()=>{var hr=info.UserName(out var v);return(hr,v);},"IFsObjInfo.UserName"),
                    ReadGuestValue(()=>{var hr=info.GID(out var v);return(hr,v);},"IFsObjInfo.GID"),
                    ReadGuestBStr(()=>{var hr=info.GroupName(out var v);return(hr,v);},"IFsObjInfo.GroupName"),
                    ReadGuestValue(()=>{var hr=info.NodeId(out var v);return(hr,v);},"IFsObjInfo.NodeId"),
                    ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var v);return(hr,v);},"IFsObjInfo.NodeIdDevice"),
                    ReadGuestValue(()=>{var hr=info.HardLinks(out var v);return(hr,v);},"IFsObjInfo.HardLinks"),
                    ReadGuestValue(()=>{var hr=info.DeviceNumber(out var v);return(hr,v);},"IFsObjInfo.DeviceNumber"),
                    ReadGuestValue(()=>{var hr=info.GenerationId(out var v);return(hr,v);},"IFsObjInfo.GenerationId"),
                    ReadGuestValue(()=>{var hr=info.UserFlags(out var v);return(hr,v);},"IFsObjInfo.UserFlags"))),
            getFileSystemInformation: (s,path)=>ExecuteGuestFileSystemInformation<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IGuestFsInfo>(s,
                (session,p)=>{var hr=session.FsQueryInfo(p,out var info);return(hr,info);},path,
                info=>new VirtualBoxGuestFileSystemInformation(
                    ReadGuestValue(()=>{var hr=info.FreeSize(out var value);return(hr,value);},"IFsInfo.FreeSize"),
                    ReadGuestValue(()=>{var hr=info.TotalSize(out var value);return(hr,value);},"IFsInfo.TotalSize"),
                    ReadGuestValue(()=>{var hr=info.BlockSize(out var value);return(hr,value);},"IFsInfo.BlockSize"),
                    ReadGuestValue(()=>{var hr=info.SectorSize(out var value);return(hr,value);},"IFsInfo.SectorSize"),
                    ReadGuestValue(()=>{var hr=info.SerialNumber(out var value);return(hr,value);},"IFsInfo.SerialNumber"),
                    ReadGuestValue(()=>{var hr=info.IsRemote(out var value);return(hr,value);},"IFsInfo.IsRemote")!=0,
                    ReadGuestValue(()=>{var hr=info.IsCaseSensitive(out var value);return(hr,value);},"IFsInfo.IsCaseSensitive")!=0,
                    ReadGuestValue(()=>{var hr=info.IsReadOnly(out var value);return(hr,value);},"IFsInfo.IsReadOnly")!=0,
                    ReadGuestValue(()=>{var hr=info.IsCompressed(out var value);return(hr,value);},"IFsInfo.IsCompressed")!=0,
                    ReadGuestValue(()=>{var hr=info.SupportsFileCompression(out var value);return(hr,value);},"IFsInfo.SupportsFileCompression")!=0,
                    ReadGuestValue(()=>{var hr=info.MaxComponent(out var value);return(hr,value);},"IFsInfo.MaxComponent"),
                    ReadGuestBStr(()=>{var hr=info.Type(out var value);return(hr,value);},"IFsInfo.Type"),
                    ReadGuestBStr(()=>{var hr=info.Label(out var value);return(hr,value);},"IFsInfo.Label"),
                    ReadGuestBStr(()=>{var hr=info.MountPoint(out var value);return(hr,value);},"IFsInfo.MountPoint"))),
            removeFileSystemObjects: (s,paths)=>ExecuteGuestFileSystemObjectRemoveArray(s,
                (session,pathArray)=>{var hr=session.FsObjRemoveArray(pathArray,out var progress);return(hr,progress);},
                paths,"IGuestSession.FsObjRemoveArray"),
            moveFileSystemObjects: (s,sources,destination,options)=>ExecuteGuestFileSystemObjectMoveArray(s,
                (session,sourceArray,destinationValue,flags)=>{var hr=session.FsObjMoveArray(sourceArray,destinationValue,flags,out var progress);return(hr,progress);},
                sources,destination,options,"IGuestSession.FsObjMoveArray"),
            copyFileSystemObjects: (s,sources,destination,options)=>ExecuteGuestFileSystemObjectCopyArray(s,
                (session,sourceArray,destinationValue,flags)=>{var hr=session.FsObjCopyArray(sourceArray,destinationValue,flags,out var progress);return(hr,progress);},
                sources,destination,options,"IGuestSession.FsObjCopyArray"),
            setFileSystemObjectAcl: (s,path,follow,acl,mode)=>ExecuteGuestFileSystemObjectSetAcl(s,
                (session,pathValue,followFlag,aclValue,modeValue)=>session.FsObjSetACL(pathValue,followFlag,aclValue,modeValue),
                path,follow,acl,mode,"IGuestSession.FsObjSetACL"),
            subscribeEvents: (session,eventTypes)=>CreateGuestSessionEventSubscription<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IEventSource,VirtualBox.Interop.V7_2_24.IEventListener,VirtualBox.Interop.V7_2_24.IEvent>(
                session, s=>{var hr=s.EventSource(out var pointer);return(hr,pointer);},
                source=>{var hr=source.CreateListener(out var pointer);return(hr,pointer);},
                (source,listener,interesting,active)=>source.RegisterListener(listener,interesting,active),
                (source,listener,timeout)=>{var hr=source.GetEvent(listener,timeout,out var pointer);return(hr,pointer);},
                (source,listener,eventPointer)=>source.EventProcessed(listener,eventPointer),
                (source,listener)=>source.UnregisterListener(listener),
                eventObject=>{var hr=eventObject.Type(out var type);return(hr,(int)type);},
                 ReadGuestSessionEventPayloadV7_2_24,
                eventTypes),
            getFileHandles: session=>ReadGuestFileHandles<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IFile>(session,
                s=>{var hr=s.Files(out var value);return(hr,value);},
                file=>{var hr=file.Id(out var value);return(hr,value);},
                file=>{var hr=file.Filename(out var value);return(hr,value);}),
            getDirectoryNames: session=>ReadGuestDirectoryNames<VirtualBox.Interop.V7_2_24.IGuestSession,VirtualBox.Interop.V7_2_24.IDirectory>(session,
                s=>{var hr=s.Directories(out var value);return(hr,value);},
                directory=>{var hr=directory.DirectoryName(out var value);return(hr,value);}));

    private static VirtualBoxGuestSession CreateGuestSessionCore<TGuest,TGuestSession>(TGuest guest,string user,string password,string domain,string name,
        Func<TGuest,IntPtr,IntPtr,IntPtr,IntPtr,(int Result,IntPtr Pointer)> create,Func<TGuestSession,int> close,
        Func<TGuestSession,(int Result,IntPtr Value)> getUser,Func<TGuestSession,(int Result,IntPtr Value)> getDomain,
        Func<TGuestSession,(int Result,IntPtr Value)> getName,Func<TGuestSession,(int Result,uint Value)> getTimeout,
        Func<TGuestSession,(int Result,string Value)> getStatus,
        Func<TGuestSession,IntPtr,int,(int Result,int Exists)> fileExists,
        Func<TGuestSession,IntPtr,int,(int Result,int Exists)> directoryExists,
        Func<TGuestSession,IntPtr,int,(int Result,long Size)> fileQuerySize,
        Func<TGuestSession,IntPtr,(int Result,long FreeSpace)>? queryFreeSpace = null,
        Func<TGuestSession,string,string[],string?,uint,VirtualBoxGuestProcess>? startProcess = null,
        Action<TGuestSession,string,string>? copyFileFromGuest = null,
        Action<TGuestSession,string,string>? copyFileToGuest = null,
        Action<TGuestSession,string,uint,bool>? createDirectory = null,
        Action<TGuestSession,string>? removeDirectory = null,
        Action<TGuestSession,string>? removeDirectoryRecursive = null,
        Action<TGuestSession,string>? removeFileSystemObject = null,
        Func<TGuestSession,string,bool,VirtualBoxGuestFileInformation>? getFileInformation = null,
        Func<TGuestSession,string,string,IReadOnlyList<VirtualBoxGuestDirectoryEntry>>? getDirectoryContents = null,
        Action<TGuestSession,string,string,VirtualBoxGuestSymbolicLinkType>? createSymbolicLink = null,
        Func<TGuestSession,string,bool>? symbolicLinkExists = null,
        Func<TGuestSession,string,string>? readSymbolicLink = null,
        Action<TGuestSession,string,string,bool>? renameFileSystemObject = null,
        Func<TGuestSession,string,uint,uint,byte[]>? readFile = null,
        Func<TGuestSession,string,byte[],uint,uint,uint,long>? writeFile = null,
        Func<TGuestSession,string,bool,bool>? fileSystemObjectExists = null,
        Func<TGuestSession,string,uint,string,bool,string>? createTemporaryDirectory = null,
        Action<TGuestSession,string,string>? scheduleEnvironmentVariable = null,
        Action<TGuestSession,string>? unscheduleEnvironmentVariable = null,
        Func<TGuestSession,string,string>? getBaseEnvironmentVariable = null,
        Func<TGuestSession,string,bool>? baseEnvironmentVariableExists = null,
        Action<TGuestSession,string,long>? setFileSize = null,
        Func<TGuestSession,string,long,uint,uint,byte[]>? readFileAt = null,
        Func<TGuestSession,string,long,byte[],uint,long>? writeFileAt = null,
        Func<TGuestSession,string,VirtualBoxGuestFileAccessMode,VirtualBoxGuestFileOpenAction,int,uint,VirtualBoxGuestFile>? openFile = null,
        Func<TGuestSession,string,string,VirtualBoxGuestDirectory>? openDirectory = null,
        Action<TGuestSession,string,string,VirtualBoxGuestFileSystemObjectMoveOptions>? moveFileSystemObject = null,
        Func<TGuestSession,(int Result,IntPtr Value)>? getCurrentDirectory = null,
        Func<TGuestSession,IntPtr,int>? setCurrentDirectory = null,
        Func<TGuestSession,(int Result,IntPtr Value)>? getUserHome = null,
        Func<TGuestSession,(int Result,IntPtr Value)>? getUserDocuments = null,
        Func<TGuestSession,(int Result,IntPtr Value)>? getMountPoints = null,
        Func<TGuestSession,(int Result,int Value)>? getPathStyle = null,
        Func<TGuestSession,string,string[],string?,uint,VirtualBoxGuestProcessOutputOptions,string[],VirtualBoxGuestProcessCreationOptions,VirtualBoxGuestProcess>? startProcessWithOptions = null,
        Func<TGuestSession,string,string[],string?,uint,VirtualBoxGuestProcessOutputOptions,string[],VirtualBoxGuestProcessCreationOptions,long[],VirtualBoxGuestProcess>? startProcessEx = null,
        Func<TGuestSession,(int Result,IntPtr Value)>? getEnvironmentBase = null,
        Func<TGuestSession,(int Result,IntPtr Value)>? getEnvironmentChanges = null,
        Func<TGuestSession,IntPtr,int>? setEnvironmentChanges = null,
        Func<TGuestSession,uint,VirtualBoxGuestProcess>? getProcess = null,
        Func<TGuestSession,IReadOnlyList<uint>>? getProcessIds = null,
        Func<TGuestSession,IReadOnlyList<VirtualBoxGuestSessionWaitForFlag>,uint,(int Result,int Reason)>? waitForArray = null,
        Func<TGuestSession,(int Result,uint Value)>? getId = null,
        Func<TGuestSession,(int Result,uint Value)>? getProtocolVersion = null,
        Action<TGuestSession,string,string,VirtualBoxGuestFileCopyOptions>? copyFile = null,
        Action<TGuestSession,string,string,VirtualBoxGuestDirectoryCopyOptions>? copyDirectory = null,
        Action<TGuestSession,string,string,VirtualBoxGuestDirectoryCopyOptions>? copyDirectoryFromGuest = null,
        Action<TGuestSession,string,string,VirtualBoxGuestDirectoryCopyOptions>? copyDirectoryToGuest = null,
        Action<TGuestSession,string[],string[],string[],string>? copyFromGuest = null,
        Action<TGuestSession,string[],string[],string[],string>? copyToGuest = null,
        Func<TGuestSession,string,uint,string,bool,string>? createTemporaryFile = null,
        Func<TGuestSession,string,VirtualBoxGuestFileSystemInformation>? getFileSystemInformation = null,
        Action<TGuestSession,string[]>? removeFileSystemObjects = null,
        Action<TGuestSession,string[],string,VirtualBoxGuestFileSystemObjectMoveOptions>? moveFileSystemObjects = null,
        Action<TGuestSession,string[],string,VirtualBoxGuestFileCopyOptions>? copyFileSystemObjects = null,
        Action<TGuestSession,string,bool,string,uint>? setFileSystemObjectAcl = null,
        Func<TGuestSession,IReadOnlyCollection<VirtualBoxGuestSessionEventType>,VirtualBoxGuestSessionEventSubscription>? subscribeEvents = null,
        Func<TGuestSession,IReadOnlyList<VirtualBoxGuestFileHandleSnapshot>>? getFileHandles = null,
        Func<TGuestSession,IReadOnlyList<string>>? getDirectoryNames = null) where TGuestSession:class
    {
        using var userValue=BStrHandle.Allocate(user);
        using var passwordValue=BStrHandle.Allocate(password);
        using var domainValue=BStrHandle.Allocate(domain);
        using var nameValue=BStrHandle.Allocate(name);
        var result=create(guest,userValue.DangerousGetHandle(),passwordValue.DangerousGetHandle(),domainValue.DangerousGetHandle(),nameValue.DangerousGetHandle());
        var session=AdoptGuestInterface<TGuestSession>(result.Result,result.Pointer,"IGuest.CreateSession");
        return new VirtualBoxGuestSession(session,
            ()=>HResult.ThrowIfFailed(close(session.Value),"IGuestSession.Close"),
            ()=>ReadGuestSessionInformation(session.Value,getUser,getDomain,getName,getTimeout,getStatus),
            path=>QueryGuestPath(session.Value,path,fileExists,"IGuestSession.FileExists"),
            path=>QueryGuestPath(session.Value,path,directoryExists,"IGuestSession.DirectoryExists"),
            path=>QueryGuestFileSize(session.Value,path,fileQuerySize),
            queryFreeSpace is null ? null : path=>QueryGuestFreeSpace(session.Value,path,queryFreeSpace),
            startProcess is null ? null : (executable,args,workingDirectory,timeout)=>startProcess(session.Value,executable,args,workingDirectory,timeout),
            copyFileFromGuest is null ? null : (guestPath,hostPath)=>copyFileFromGuest(session.Value,guestPath,hostPath),
            copyFileToGuest is null ? null : (hostPath,guestPath)=>copyFileToGuest(session.Value,hostPath,guestPath),
            createDirectory is null ? null : (path,mode,createParents)=>createDirectory(session.Value,path,mode,createParents),
            removeDirectory is null ? null : path=>removeDirectory(session.Value,path),
            removeDirectoryRecursive is null ? null : path=>removeDirectoryRecursive(session.Value,path),
            removeFileSystemObject is null ? null : path=>removeFileSystemObject(session.Value,path),
            getFileInformation is null ? null : (path,follow)=>getFileInformation(session.Value,path,follow),
            getDirectoryContents is null ? null : (path,filter)=>getDirectoryContents(session.Value,path,filter),
            createSymbolicLink is null ? null : (path,target,type)=>createSymbolicLink(session.Value,path,target,type),
            symbolicLinkExists is null ? null : path=>symbolicLinkExists(session.Value,path),
            readSymbolicLink is null ? null : path=>readSymbolicLink(session.Value,path),
            renameFileSystemObject is null ? null : (oldPath,newPath,replace)=>renameFileSystemObject(session.Value,oldPath,newPath,replace),
            readFile is null ? null : (path,bufferSize,timeout)=>readFile(session.Value,path,bufferSize,timeout),
            writeFile is null ? null : (path,contents,mode,bufferSize,timeout)=>writeFile(session.Value,path,contents,mode,bufferSize,timeout),
            fileSystemObjectExists is null ? null : (path,follow)=>fileSystemObjectExists(session.Value,path,follow),
            createTemporaryDirectory is null ? null : (templateName,mode,path,secure)=>createTemporaryDirectory(session.Value,templateName,mode,path,secure),
            scheduleEnvironmentVariable is null ? null : (name,value)=>scheduleEnvironmentVariable(session.Value,name,value),
            unscheduleEnvironmentVariable is null ? null : name=>unscheduleEnvironmentVariable(session.Value,name),
            getBaseEnvironmentVariable is null ? null : name=>getBaseEnvironmentVariable(session.Value,name),
            baseEnvironmentVariableExists is null ? null : name=>baseEnvironmentVariableExists(session.Value,name),
            setFileSize is null ? null : (path,size)=>setFileSize(session.Value,path,size),
            readFileAt is null ? null : (path,offset,count,timeout)=>readFileAt(session.Value,path,offset,count,timeout),
            writeFileAt is null ? null : (path,offset,contents,timeout)=>writeFileAt(session.Value,path,offset,contents,timeout),
            openFile is null ? null : (path,access,action,sharing,mode)=>openFile(session.Value,path,access,action,sharing,mode),
            openDirectory is null ? null : (path,filter)=>openDirectory(session.Value,path,filter),
            moveFileSystemObject: moveFileSystemObject is null ? null : (source,destination,options)=>moveFileSystemObject(session.Value,source,destination,options),
            getCurrentDirectory: getCurrentDirectory is null ? null : ()=>ReadGuestBStr(()=>getCurrentDirectory(session.Value),"IGuestSession.CurrentDirectory"),
            setCurrentDirectory: setCurrentDirectory is null ? null : path=>SetGuestCurrentDirectory(session.Value,setCurrentDirectory,path),
            getUserHome: getUserHome is null ? null : ()=>ReadGuestBStr(()=>getUserHome(session.Value),"IGuestSession.UserHome"),
            getUserDocuments: getUserDocuments is null ? null : ()=>ReadGuestBStr(()=>getUserDocuments(session.Value),"IGuestSession.UserDocuments"),
            getMountPoints: getMountPoints is null ? null : ()=>ReadGuestMountPoints(session.Value,getMountPoints),
            getPathStyle: getPathStyle is null ? null : ()=>ReadGuestPathStyle(session.Value,getPathStyle),
            startProcessWithOptions: startProcessWithOptions is null ? null : (executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions)=>startProcessWithOptions(session.Value,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions),
            startProcessEx: startProcessEx is null ? null : (executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,affinity)=>startProcessEx(session.Value,executable,args,workingDirectory,timeout,outputOptions,environment,creationOptions,affinity),
            getEnvironmentBase: getEnvironmentBase is null ? null : ()=>ReadGuestBstrArray(session.Value,getEnvironmentBase,"IGuestSession.EnvironmentBase"),
            getEnvironmentChanges: getEnvironmentChanges is null ? null : ()=>ReadGuestBstrArray(session.Value,getEnvironmentChanges,"IGuestSession.EnvironmentChanges"),
            setEnvironmentChanges: setEnvironmentChanges is null ? null : changes=>SetGuestEnvironmentChanges(session.Value,setEnvironmentChanges,changes),
            getProcess: getProcess is null ? null : processId=>getProcess(session.Value,processId),
            getProcessIds: getProcessIds is null ? null : ()=>getProcessIds(session.Value),
            waitForAny: waitForArray is null ? null : (flags,timeout)=>{var value=waitForArray(session.Value,flags,timeout);HResult.ThrowIfFailed(value.Result,"IGuestSession.WaitForArray");return (VirtualBoxGuestSessionWaitResult)value.Reason;},
            getId: getId is null ? null : ()=>ReadGuestUInt32(session.Value,getId,"IGuestSession.Id"),
            getProtocolVersion: getProtocolVersion is null ? null : ()=>ReadGuestUInt32(session.Value,getProtocolVersion,"IGuestSession.ProtocolVersion"),
            copyFile: copyFile is null ? null : (source,destination,options)=>copyFile(session.Value,source,destination,options),
            copyDirectory: copyDirectory is null ? null : (source,destination,options)=>copyDirectory(session.Value,source,destination,options),
             copyDirectoryFromGuest: copyDirectoryFromGuest is null ? null : (guestPath,hostPath,options)=>copyDirectoryFromGuest(session.Value,guestPath,hostPath,options),
             copyDirectoryToGuest: copyDirectoryToGuest is null ? null : (hostPath,guestPath,options)=>copyDirectoryToGuest(session.Value,hostPath,guestPath,options),
             copyFromGuest: copyFromGuest is null ? null : (sources,filters,flags,destination)=>copyFromGuest(session.Value,sources,filters,flags,destination),
             copyToGuest: copyToGuest is null ? null : (sources,filters,flags,destination)=>copyToGuest(session.Value,sources,filters,flags,destination),
             createTemporaryFile: createTemporaryFile is null ? null : (templateName,mode,path,secure)=>createTemporaryFile(session.Value,templateName,mode,path,secure),
             getFileSystemInformation: getFileSystemInformation is null ? null : path=>getFileSystemInformation(session.Value,path),
             removeFileSystemObjects: removeFileSystemObjects is null ? null : paths=>removeFileSystemObjects(session.Value,paths),
             moveFileSystemObjects: moveFileSystemObjects is null ? null : (sources,destination,options)=>moveFileSystemObjects(session.Value,sources,destination,options),
             copyFileSystemObjects: copyFileSystemObjects is null ? null : (sources,destination,options)=>copyFileSystemObjects(session.Value,sources,destination,options),
             setFileSystemObjectAcl: setFileSystemObjectAcl is null ? null : (path,follow,acl,mode)=>setFileSystemObjectAcl(session.Value,path,follow,acl,mode),
             subscribeEvents: subscribeEvents is null ? null : eventTypes=>subscribeEvents(session.Value,eventTypes),
             getFileHandles: getFileHandles is null ? null : ()=>getFileHandles(session.Value),
             getDirectoryNames: getDirectoryNames is null ? null : ()=>getDirectoryNames(session.Value));
    }

    private static VirtualBoxGuestFileInformation ExecuteGuestFileInformation<TGuestSession,TInfo>(TGuestSession session,
        Func<TGuestSession,IntPtr,int,(int Result,IntPtr Pointer)> query,string path,bool followSymlinks,
        Func<TInfo,VirtualBoxGuestFileInformation> create) where TInfo:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        var result=query(session,pathValue.DangerousGetHandle(),followSymlinks?1:0);
        using var info=AdoptGuestInterface<TInfo>(result.Result,result.Pointer,"IGuestSession.FsObjQueryInfo");
        return create(info.Value);
    }

    private static VirtualBoxGuestFileSystemInformation ExecuteGuestFileSystemInformation<TGuestSession,TInfo>(TGuestSession session,
        Func<TGuestSession,IntPtr,(int Result,IntPtr Pointer)> query,string path,
        Func<TInfo,VirtualBoxGuestFileSystemInformation> create) where TInfo:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        var result=query(session,pathValue.DangerousGetHandle());
        using var info=AdoptGuestInterface<TInfo>(result.Result,result.Pointer,"IGuestSession.FsQueryInfo");
        return create(info.Value);
    }

    private static byte[] ExecuteGuestFileRead<TGuestSession,TFile>(TGuestSession session,
        Func<TGuestSession,IntPtr,(int Result,IntPtr Pointer)> open,
        Func<TFile,(int Result,long Size)> querySize,
        Func<TFile,uint,uint,(int Result,IntPtr Data)> read,Func<TFile,int> close,
        string path,uint bufferSize,uint timeoutMilliseconds) where TFile:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        var opened=open(session,pathValue.DangerousGetHandle());
        using var file=AdoptGuestInterface<TFile>(opened.Result,opened.Pointer,"IGuestSession.FileOpen");
        byte[] contents;
        try
        {
            var sizeResult=querySize(file.Value);
            HResult.ThrowIfFailed(sizeResult.Result,"IGuestFile.QuerySize");
            if(sizeResult.Size<0 || sizeResult.Size>int.MaxValue)
                throw new NotSupportedException($"Guest file size {sizeResult.Size} cannot be represented by a managed byte array.");
            contents=new byte[(int)sizeResult.Size];
            var offset=0;
            while(offset<contents.Length)
            {
                var requested=(uint)Math.Min((long)bufferSize,contents.Length-offset);
                var readResult=read(file.Value,requested,timeoutMilliseconds);
                using var data=ComSafeArrayHandle.FromOwned(readResult.Data);
                HResult.ThrowIfFailed(readResult.Result,"IGuestFile.Read");
                var chunk=ComSafeArrayMarshaller.ReadByteArray(data);
                if(chunk.Length==0) throw new EndOfStreamException("The guest file ended before its reported size was read.");
                if(chunk.Length>requested) throw new InvalidOperationException("The guest file reader returned more bytes than requested.");
                Array.Copy(chunk,0,contents,offset,chunk.Length);
                offset+=chunk.Length;
            }
        }
        catch { try { close(file.Value); } catch { } throw; }
        HResult.ThrowIfFailed(close(file.Value),"IGuestFile.Close");
        return contents;
    }

    private static long ExecuteGuestFileWrite<TGuestSession,TFile>(TGuestSession session,
        Func<TGuestSession,IntPtr,uint,(int Result,IntPtr Pointer)> open,
        Func<TFile,IntPtr,uint,(int Result,uint Written)> write,Func<TFile,int> close,
        string path,byte[] contents,uint creationMode,uint bufferSize,uint timeoutMilliseconds) where TFile:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        var opened=open(session,pathValue.DangerousGetHandle(),creationMode);
        using var file=AdoptGuestInterface<TFile>(opened.Result,opened.Pointer,"IGuestSession.FileOpen");
        long totalWritten=0;
        try
        {
            var maxChunk=(int)Math.Min((long)bufferSize,int.MaxValue);
            var offset=0;
            while(offset<contents.Length)
            {
                var count=Math.Min(maxChunk,contents.Length-offset);
                var segment=new byte[count];
                Array.Copy(contents,offset,segment,0,count);
                var segmentOffset=0;
                while(segmentOffset<segment.Length)
                {
                    var remaining=new byte[segment.Length-segmentOffset];
                    Array.Copy(segment,segmentOffset,remaining,0,remaining.Length);
                    using var data=ComSafeArrayMarshaller.CreateByteArray(remaining);
                    var writeResult=write(file.Value,data.DangerousGetHandle(),timeoutMilliseconds);
                    HResult.ThrowIfFailed(writeResult.Result,"IGuestFile.Write");
                    if(writeResult.Written==0) throw new IOException("The guest file writer made no forward progress.");
                    if(writeResult.Written>remaining.Length) throw new InvalidOperationException("The guest file writer reported more bytes than supplied.");
                    segmentOffset+=checked((int)writeResult.Written);
                    totalWritten+=writeResult.Written;
                }
                offset+=count;
            }
        }
        catch { try { close(file.Value); } catch { } throw; }
        HResult.ThrowIfFailed(close(file.Value),"IGuestFile.Close");
        return totalWritten;
    }

    private static void ExecuteGuestFileSetSize<TGuestSession,TFile>(TGuestSession session,
        Func<TGuestSession,IntPtr,(int Result,IntPtr Pointer)> open,
        Func<TFile,long,int> setSize,Func<TFile,int> close,string path,long size) where TFile:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        var opened=open(session,pathValue.DangerousGetHandle());
        using var file=AdoptGuestInterface<TFile>(opened.Result,opened.Pointer,"IGuestSession.FileOpen");
        try { HResult.ThrowIfFailed(setSize(file.Value,size),"IGuestFile.SetSize"); }
        catch { try { close(file.Value); } catch { } throw; }
        HResult.ThrowIfFailed(close(file.Value),"IGuestFile.Close");
    }

    private static VirtualBoxGuestSessionEvent ReadGuestSessionEventPayload<TEvent,TBaseEvent,TRegisteredEvent,TStateChangedEvent,TSession>(
        ComObjectLease<TEvent> eventLease,int eventType,
        Func<ComObjectLease<TEvent>,ComObjectLease<TBaseEvent>> queryBaseEvent,
        Func<TBaseEvent,(int Result,IntPtr Value)> getSession,
        Func<TSession,(int Result,uint Value)> getSessionId,
        Func<ComObjectLease<TEvent>,ComObjectLease<TRegisteredEvent>> queryRegisteredEvent,
        Func<TRegisteredEvent,(int Result,int Value)> getRegistered,
        Func<ComObjectLease<TEvent>,ComObjectLease<TStateChangedEvent>> queryStateChangedEvent,
        Func<TStateChangedEvent,(int Result,uint Value)> getStateSessionId,
        Func<TStateChangedEvent,(int Result,int Value)> getStatus,
        Func<TStateChangedEvent,(int Result,IntPtr Value)> getError,
        Func<(int Result,IntPtr Value),VirtualBoxErrorInfo?> readErrorInfo)
        where TEvent:class where TBaseEvent:class where TRegisteredEvent:class
        where TStateChangedEvent:class where TSession:class
    {
        var type=(VirtualBoxGuestSessionEventType)eventType;
        switch(type)
        {
            case VirtualBoxGuestSessionEventType.OnGuestSessionRegistered:
                using(var registeredEvent=queryRegisteredEvent(eventLease))
                using(var baseEvent=queryBaseEvent(eventLease))
                {
                    var sessionResult=getSession(baseEvent.Value);
                    using var session=AdoptGuestInterface<TSession>(sessionResult.Result,sessionResult.Value,"IGuestSessionEvent.Session");
                    var sessionId=ReadGuestValue(()=>getSessionId(session.Value),"IGuestSession.Id");
                    var registered=ReadGuestValue(()=>getRegistered(registeredEvent.Value),"IGuestSessionRegisteredEvent.Registered");
                    return new VirtualBoxGuestSessionEvent(type,sessionId:sessionId,registered:registered!=0);
                }
            case VirtualBoxGuestSessionEventType.OnGuestSessionStateChanged:
                using(var stateEvent=queryStateChangedEvent(eventLease))
                {
                    var sessionId=ReadGuestValue(()=>getStateSessionId(stateEvent.Value),"IGuestSessionStateChangedEvent.Id");
                    var status=ReadGuestValue(()=>getStatus(stateEvent.Value),"IGuestSessionStateChangedEvent.Status");
                    var errorResult=getError(stateEvent.Value);
                    var error=readErrorInfo(errorResult);
                    return new VirtualBoxGuestSessionEvent(type,sessionId:sessionId,status:status,error:error);
                }
            default:
                return new VirtualBoxGuestSessionEvent(type);
        }
    }

    private static VirtualBoxGuestSessionEvent ReadGuestSessionEventPayloadV6_1_4(ComObjectLease<VirtualBox.Interop.V6_1_4.IEvent> eventLease,int eventType) =>
        ReadGuestSessionEventPayload<VirtualBox.Interop.V6_1_4.IEvent,VirtualBox.Interop.V6_1_4.IGuestSessionEvent,VirtualBox.Interop.V6_1_4.IGuestSessionRegisteredEvent,VirtualBox.Interop.V6_1_4.IGuestSessionStateChangedEvent,VirtualBox.Interop.V6_1_4.IGuestSession>(
            eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V6_1_4.IGuestSessionEvent>(),e=>{var hr=e.Session(out var v);return(hr,v);},s=>{var hr=s.Id(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V6_1_4.IGuestSessionRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V6_1_4.IGuestSessionStateChangedEvent>(),e=>{var hr=e.Id(out var v);return(hr,v);},e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV6_1_4);

    private static VirtualBoxGuestSessionEvent ReadGuestSessionEventPayloadV7_0_6(ComObjectLease<VirtualBox.Interop.V7_0_6.IEvent> eventLease,int eventType) =>
        ReadGuestSessionEventPayload<VirtualBox.Interop.V7_0_6.IEvent,VirtualBox.Interop.V7_0_6.IGuestSessionEvent,VirtualBox.Interop.V7_0_6.IGuestSessionRegisteredEvent,VirtualBox.Interop.V7_0_6.IGuestSessionStateChangedEvent,VirtualBox.Interop.V7_0_6.IGuestSession>(
            eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_0_6.IGuestSessionEvent>(),e=>{var hr=e.Session(out var v);return(hr,v);},s=>{var hr=s.Id(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_0_6.IGuestSessionRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_0_6.IGuestSessionStateChangedEvent>(),e=>{var hr=e.Id(out var v);return(hr,v);},e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV7_0_6);

    private static VirtualBoxGuestSessionEvent ReadGuestSessionEventPayloadV7_1_8(ComObjectLease<VirtualBox.Interop.V7_1_8.IEvent> eventLease,int eventType) =>
        ReadGuestSessionEventPayload<VirtualBox.Interop.V7_1_8.IEvent,VirtualBox.Interop.V7_1_8.IGuestSessionEvent,VirtualBox.Interop.V7_1_8.IGuestSessionRegisteredEvent,VirtualBox.Interop.V7_1_8.IGuestSessionStateChangedEvent,VirtualBox.Interop.V7_1_8.IGuestSession>(
            eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestSessionEvent>(),e=>{var hr=e.Session(out var v);return(hr,v);},s=>{var hr=s.Id(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestSessionRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestSessionStateChangedEvent>(),e=>{var hr=e.Id(out var v);return(hr,v);},e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV7_1_8);

    private static VirtualBoxGuestSessionEvent ReadGuestSessionEventPayloadV7_2_24(ComObjectLease<VirtualBox.Interop.V7_2_24.IEvent> eventLease,int eventType) =>
        ReadGuestSessionEventPayload<VirtualBox.Interop.V7_2_24.IEvent,VirtualBox.Interop.V7_2_24.IGuestSessionEvent,VirtualBox.Interop.V7_2_24.IGuestSessionRegisteredEvent,VirtualBox.Interop.V7_2_24.IGuestSessionStateChangedEvent,VirtualBox.Interop.V7_2_24.IGuestSession>(
            eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestSessionEvent>(),e=>{var hr=e.Session(out var v);return(hr,v);},s=>{var hr=s.Id(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestSessionRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestSessionStateChangedEvent>(),e=>{var hr=e.Id(out var v);return(hr,v);},e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV7_2_24);

    private static VirtualBoxGuestSessionEventSubscription CreateGuestSessionEventSubscription<TSession,TEventSource,TListener,TEvent>(
        TSession session,Func<TSession,(int Result,IntPtr Pointer)> getEventSource,
        Func<TEventSource,(int Result,IntPtr Pointer)> createListener,
        Func<TEventSource,IntPtr,IntPtr,int,int> registerListener,
        Func<TEventSource,IntPtr,int,(int Result,IntPtr Pointer)> getEvent,
        Func<TEventSource,IntPtr,IntPtr,int> eventProcessed,
        Func<TEventSource,IntPtr,int> unregisterListener,
        Func<TEvent,(int Result,int Type)> getEventType,
        Func<ComObjectLease<TEvent>,int,VirtualBoxGuestSessionEvent> getEventPayload,
        IReadOnlyCollection<VirtualBoxGuestSessionEventType> eventTypes)
        where TSession:class where TEventSource:class where TListener:class where TEvent:class
    {
        var sourceResult=getEventSource(session);
        var source=AdoptGuestInterface<TEventSource>(sourceResult.Result,sourceResult.Pointer,"IGuestSession.EventSource");
        ComObjectLease<TListener>? listener=null;
        ComInterfacePointerHandle? listenerPointer=null;
        var registered=false;
        try
        {
            var listenerResult=createListener(source.Value);
            listener=AdoptGuestInterface<TListener>(listenerResult.Result,listenerResult.Pointer,"IEventSource.CreateListener");
            listenerPointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(listener.Value,typeof(TListener)));
            var interestingValues=new List<int>(eventTypes.Count);
            foreach(var eventType in eventTypes) interestingValues.Add((int)eventType);
            using(var interesting=ComSafeArrayMarshaller.CreateInt32Array(interestingValues))
                HResult.ThrowIfFailed(registerListener(source.Value,listenerPointer.DangerousGetHandle(),interesting.DangerousGetHandle(),1),"IEventSource.RegisterListener");
            registered=true;

            var ownedListener=listener;
            var ownedPointer=listenerPointer;
            return new VirtualBoxGuestSessionEventSubscription(source,ownedListener,ownedPointer,timeout=>
            {
                var result=getEvent(source.Value,ownedPointer.DangerousGetHandle(),timeout);
                if(result.Pointer==IntPtr.Zero)
                {
                    HResult.ThrowIfFailed(result.Result,"IEventSource.GetEvent");
                    return null;
                }
                var eventLease=AdoptGuestInterface<TEvent>(result.Result,result.Pointer,"IEventSource.GetEvent");
                using(eventLease)
                using(var eventPointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(eventLease.Value,typeof(TEvent))))
                {
                    Exception? failure=null; int eventType=0; VirtualBoxGuestSessionEvent? guestEvent=null;
                    try
                    {
                        var typeResult=getEventType(eventLease.Value);
                        HResult.ThrowIfFailed(typeResult.Result,"IEvent.Type");
                        eventType=typeResult.Type;
                        guestEvent=getEventPayload(eventLease,eventType);
                    }
                    catch(Exception ex) { failure=ex; }
                    try
                    {
                        HResult.ThrowIfFailed(eventProcessed(source.Value,ownedPointer.DangerousGetHandle(),eventPointer.DangerousGetHandle()),"IEventSource.EventProcessed");
                    }
                    catch(Exception ex) { failure ??= ex; }
                    if(failure is not null) throw failure;
                    return guestEvent ?? throw new InvalidOperationException("The guest-session event payload reader returned null.");
                }
            },()=>HResult.ThrowIfFailed(unregisterListener(source.Value,ownedPointer.DangerousGetHandle()),"IEventSource.UnregisterListener"));
        }
        catch
        {
            if(registered && listenerPointer is not null)
            {
                try { unregisterListener(source.Value,listenerPointer.DangerousGetHandle()); } catch { }
            }
            try { listenerPointer?.Dispose(); } catch { }
            try { listener?.Dispose(); } catch { }
            try { source.Dispose(); } catch { }
            throw;
        }
    }

    private static VirtualBoxGuestDirectoryEvent ReadGuestDirectoryEventPayload<TEvent,TRegisteredEvent,TStateChangedEvent,TReadEvent,TInfo>(
        ComObjectLease<TEvent> eventLease,int eventType,
        Func<ComObjectLease<TEvent>,ComObjectLease<TRegisteredEvent>> queryRegisteredEvent,
        Func<TRegisteredEvent,(int Result,int Value)> getRegistered,
        Func<ComObjectLease<TEvent>,ComObjectLease<TStateChangedEvent>> queryStateChangedEvent,
        Func<TStateChangedEvent,(int Result,int Value)> getStatus,
        Func<TStateChangedEvent,(int Result,IntPtr Value)> getError,
        Func<(int Result,IntPtr Value),VirtualBoxErrorInfo?> readErrorInfo,
        Func<ComObjectLease<TEvent>,ComObjectLease<TReadEvent>> queryReadEvent,
        Func<TReadEvent,(int Result,IntPtr Value)> getPath,
        Func<TReadEvent,(int Result,IntPtr Value)> getObjectInformation,
        Func<TReadEvent,(int Result,IntPtr Value)> getOwner,
        Func<TReadEvent,(int Result,IntPtr Value)> getGroups,
        Func<TInfo,VirtualBoxGuestFileInformation> createObjectInformation)
        where TEvent:class where TRegisteredEvent:class where TStateChangedEvent:class
        where TReadEvent:class where TInfo:class
    {
        var type=(VirtualBoxGuestDirectoryEventType)eventType;
        switch(type)
        {
            case VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRegistered:
                using(var registeredEvent=queryRegisteredEvent(eventLease))
                {
                    var registered=ReadGuestValue(()=>getRegistered(registeredEvent.Value),"IGuestDirectoryRegisteredEvent.Registered");
                    return new VirtualBoxGuestDirectoryEvent(type,registered:registered!=0);
                }
            case VirtualBoxGuestDirectoryEventType.OnGuestDirectoryStateChanged:
                using(var stateEvent=queryStateChangedEvent(eventLease))
                {
                    var status=ReadGuestValue(()=>getStatus(stateEvent.Value),"IGuestDirectoryStateChangedEvent.Status");
                    var errorResult=getError(stateEvent.Value);
                    var error=readErrorInfo(errorResult);
                    return new VirtualBoxGuestDirectoryEvent(type,status:status,error:error);
                }
            case VirtualBoxGuestDirectoryEventType.OnGuestDirectoryRead:
                using(var readEvent=queryReadEvent(eventLease))
                {
                    var path=ReadGuestBStr(()=>getPath(readEvent.Value),"IGuestDirectoryReadEvent.Path");
                    var information=ExecuteGuestFileQueryInfo<TInfo>(()=>getObjectInformation(readEvent.Value),createObjectInformation,"IGuestDirectoryReadEvent.ObjInfo");
                    var owner=ReadGuestBStr(()=>getOwner(readEvent.Value),"IGuestDirectoryReadEvent.Owner");
                    var groups=ReadGuestBStr(()=>getGroups(readEvent.Value),"IGuestDirectoryReadEvent.Groups");
                    return new VirtualBoxGuestDirectoryEvent(type,path:path,objectInformation:information,owner:owner,groups:groups);
                }
            default:
                return new VirtualBoxGuestDirectoryEvent(type);
        }
    }

    private static VirtualBoxGuestFileInformation ReadGuestFileInformationV7_1_8(VirtualBox.Interop.V7_1_8.IFsObjInfo info) =>
        new VirtualBoxGuestFileInformation(
            ReadGuestBStr(()=>{var hr=info.Name(out var value);return(hr,value);},"IFsObjInfo.Name"),
            (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var value);return(hr,(int)value);},"IFsObjInfo.Type"),
            ReadGuestBStr(()=>{var hr=info.FileAttributes(out var value);return(hr,value);},"IFsObjInfo.FileAttributes"),
            ReadGuestValue(()=>{var hr=info.ObjectSize(out var value);return(hr,value);},"IFsObjInfo.ObjectSize"),
            ReadGuestValue(()=>{var hr=info.AllocatedSize(out var value);return(hr,value);},"IFsObjInfo.AllocatedSize"),
            ReadGuestValue(()=>{var hr=info.AccessTime(out var value);return(hr,value);},"IFsObjInfo.AccessTime"),
            ReadGuestValue(()=>{var hr=info.BirthTime(out var value);return(hr,value);},"IFsObjInfo.BirthTime"),
            ReadGuestValue(()=>{var hr=info.ChangeTime(out var value);return(hr,value);},"IFsObjInfo.ChangeTime"),
            ReadGuestValue(()=>{var hr=info.ModificationTime(out var value);return(hr,value);},"IFsObjInfo.ModificationTime"),
            ReadGuestValue(()=>{var hr=info.UID(out var value);return(hr,value);},"IFsObjInfo.UID"),
            ReadGuestBStr(()=>{var hr=info.UserName(out var value);return(hr,value);},"IFsObjInfo.UserName"),
            ReadGuestValue(()=>{var hr=info.GID(out var value);return(hr,value);},"IFsObjInfo.GID"),
            ReadGuestBStr(()=>{var hr=info.GroupName(out var value);return(hr,value);},"IFsObjInfo.GroupName"),
            ReadGuestValue(()=>{var hr=info.NodeId(out var value);return(hr,value);},"IFsObjInfo.NodeId"),
            ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var value);return(hr,value);},"IFsObjInfo.NodeIdDevice"),
            ReadGuestValue(()=>{var hr=info.HardLinks(out var value);return(hr,value);},"IFsObjInfo.HardLinks"),
            ReadGuestValue(()=>{var hr=info.DeviceNumber(out var value);return(hr,value);},"IFsObjInfo.DeviceNumber"),
            ReadGuestValue(()=>{var hr=info.GenerationId(out var value);return(hr,value);},"IFsObjInfo.GenerationId"),
            ReadGuestValue(()=>{var hr=info.UserFlags(out var value);return(hr,value);},"IFsObjInfo.UserFlags"));

    private static VirtualBoxGuestFileInformation ReadGuestFileInformationV7_2_24(VirtualBox.Interop.V7_2_24.IFsObjInfo info) =>
        new VirtualBoxGuestFileInformation(
            ReadGuestBStr(()=>{var hr=info.Name(out var value);return(hr,value);},"IFsObjInfo.Name"),
            (VirtualBoxGuestFileSystemObjectType)ReadGuestValue(()=>{var hr=info.Type(out var value);return(hr,(int)value);},"IFsObjInfo.Type"),
            ReadGuestBStr(()=>{var hr=info.FileAttributes(out var value);return(hr,value);},"IFsObjInfo.FileAttributes"),
            ReadGuestValue(()=>{var hr=info.ObjectSize(out var value);return(hr,value);},"IFsObjInfo.ObjectSize"),
            ReadGuestValue(()=>{var hr=info.AllocatedSize(out var value);return(hr,value);},"IFsObjInfo.AllocatedSize"),
            ReadGuestValue(()=>{var hr=info.AccessTime(out var value);return(hr,value);},"IFsObjInfo.AccessTime"),
            ReadGuestValue(()=>{var hr=info.BirthTime(out var value);return(hr,value);},"IFsObjInfo.BirthTime"),
            ReadGuestValue(()=>{var hr=info.ChangeTime(out var value);return(hr,value);},"IFsObjInfo.ChangeTime"),
            ReadGuestValue(()=>{var hr=info.ModificationTime(out var value);return(hr,value);},"IFsObjInfo.ModificationTime"),
            ReadGuestValue(()=>{var hr=info.UID(out var value);return(hr,value);},"IFsObjInfo.UID"),
            ReadGuestBStr(()=>{var hr=info.UserName(out var value);return(hr,value);},"IFsObjInfo.UserName"),
            ReadGuestValue(()=>{var hr=info.GID(out var value);return(hr,value);},"IFsObjInfo.GID"),
            ReadGuestBStr(()=>{var hr=info.GroupName(out var value);return(hr,value);},"IFsObjInfo.GroupName"),
            ReadGuestValue(()=>{var hr=info.NodeId(out var value);return(hr,value);},"IFsObjInfo.NodeId"),
            ReadGuestValue(()=>{var hr=info.NodeIdDevice(out var value);return(hr,value);},"IFsObjInfo.NodeIdDevice"),
            ReadGuestValue(()=>{var hr=info.HardLinks(out var value);return(hr,value);},"IFsObjInfo.HardLinks"),
            ReadGuestValue(()=>{var hr=info.DeviceNumber(out var value);return(hr,value);},"IFsObjInfo.DeviceNumber"),
            ReadGuestValue(()=>{var hr=info.GenerationId(out var value);return(hr,value);},"IFsObjInfo.GenerationId"),
            ReadGuestValue(()=>{var hr=info.UserFlags(out var value);return(hr,value);},"IFsObjInfo.UserFlags"));

    private static VirtualBoxGuestDirectoryEvent ReadGuestDirectoryEventPayloadV7_1_8(ComObjectLease<VirtualBox.Interop.V7_1_8.IEvent> eventLease,int eventType) =>
        ReadGuestDirectoryEventPayload<VirtualBox.Interop.V7_1_8.IEvent,VirtualBox.Interop.V7_1_8.IGuestDirectoryRegisteredEvent,VirtualBox.Interop.V7_1_8.IGuestDirectoryStateChangedEvent,VirtualBox.Interop.V7_1_8.IGuestDirectoryReadEvent,VirtualBox.Interop.V7_1_8.IFsObjInfo>(
            eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestDirectoryRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestDirectoryStateChangedEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV7_1_8,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestDirectoryReadEvent>(),e=>{var hr=e.Path(out var v);return(hr,v);},e=>{var hr=e.ObjInfo(out var v);return(hr,v);},e=>{var hr=e.Owner(out var v);return(hr,v);},e=>{var hr=e.Groups(out var v);return(hr,v);},
            ReadGuestFileInformationV7_1_8);

    private static VirtualBoxGuestDirectoryEvent ReadGuestDirectoryEventPayloadV7_2_24(ComObjectLease<VirtualBox.Interop.V7_2_24.IEvent> eventLease,int eventType) =>
        ReadGuestDirectoryEventPayload<VirtualBox.Interop.V7_2_24.IEvent,VirtualBox.Interop.V7_2_24.IGuestDirectoryRegisteredEvent,VirtualBox.Interop.V7_2_24.IGuestDirectoryStateChangedEvent,VirtualBox.Interop.V7_2_24.IGuestDirectoryReadEvent,VirtualBox.Interop.V7_2_24.IFsObjInfo>(
            eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestDirectoryRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestDirectoryStateChangedEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV7_2_24,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestDirectoryReadEvent>(),e=>{var hr=e.Path(out var v);return(hr,v);},e=>{var hr=e.ObjInfo(out var v);return(hr,v);},e=>{var hr=e.Owner(out var v);return(hr,v);},e=>{var hr=e.Groups(out var v);return(hr,v);},
            ReadGuestFileInformationV7_2_24);

    private static VirtualBoxGuestDirectoryEventSubscription CreateGuestDirectoryEventSubscription<TDirectory,TEventSource,TListener,TEvent>(
        TDirectory directory,Func<TDirectory,(int Result,IntPtr Pointer)> getEventSource,
        Func<TEventSource,(int Result,IntPtr Pointer)> createListener,
        Func<TEventSource,IntPtr,IntPtr,int,int> registerListener,
        Func<TEventSource,IntPtr,int,(int Result,IntPtr Pointer)> getEvent,
        Func<TEventSource,IntPtr,IntPtr,int> eventProcessed,
        Func<TEventSource,IntPtr,int> unregisterListener,
        Func<TEvent,(int Result,int Type)> getEventType,
        Func<ComObjectLease<TEvent>,int,VirtualBoxGuestDirectoryEvent> getEventPayload,
        IReadOnlyCollection<VirtualBoxGuestDirectoryEventType> eventTypes)
        where TDirectory:class where TEventSource:class where TListener:class where TEvent:class
    {
        var sourceResult=getEventSource(directory);
        var source=AdoptGuestInterface<TEventSource>(sourceResult.Result,sourceResult.Pointer,"IDirectory.EventSource");
        ComObjectLease<TListener>? listener=null;
        ComInterfacePointerHandle? listenerPointer=null;
        var registered=false;
        try
        {
            var listenerResult=createListener(source.Value);
            listener=AdoptGuestInterface<TListener>(listenerResult.Result,listenerResult.Pointer,"IEventSource.CreateListener");
            listenerPointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(listener.Value,typeof(TListener)));
            var interestingValues=new List<int>(eventTypes.Count);
            foreach(var eventType in eventTypes) interestingValues.Add((int)eventType);
            using(var interesting=ComSafeArrayMarshaller.CreateInt32Array(interestingValues))
                HResult.ThrowIfFailed(registerListener(source.Value,listenerPointer.DangerousGetHandle(),interesting.DangerousGetHandle(),1),"IEventSource.RegisterListener");
            registered=true;
            var ownedListener=listener; var ownedPointer=listenerPointer;
            return new VirtualBoxGuestDirectoryEventSubscription(source,ownedListener,ownedPointer,timeout=>
            {
                var result=getEvent(source.Value,ownedPointer.DangerousGetHandle(),timeout);
                if(result.Pointer==IntPtr.Zero)
                {
                    HResult.ThrowIfFailed(result.Result,"IEventSource.GetEvent");
                    return null;
                }
                var eventLease=AdoptGuestInterface<TEvent>(result.Result,result.Pointer,"IEventSource.GetEvent");
                using(eventLease)
                using(var eventPointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(eventLease.Value,typeof(TEvent))))
                {
                    Exception? failure=null; int eventType=0; VirtualBoxGuestDirectoryEvent? guestEvent=null;
                    try
                    {
                        var typeResult=getEventType(eventLease.Value); HResult.ThrowIfFailed(typeResult.Result,"IEvent.Type"); eventType=typeResult.Type;
                        guestEvent=getEventPayload(eventLease,eventType);
                    }
                    catch(Exception ex) { failure=ex; }
                    try { HResult.ThrowIfFailed(eventProcessed(source.Value,ownedPointer.DangerousGetHandle(),eventPointer.DangerousGetHandle()),"IEventSource.EventProcessed"); }
                    catch(Exception ex) { failure ??= ex; }
                    if(failure is not null) throw failure;
                    return guestEvent ?? throw new InvalidOperationException("The guest-directory event payload reader returned null.");
                }
            },()=>HResult.ThrowIfFailed(unregisterListener(source.Value,ownedPointer.DangerousGetHandle()),"IEventSource.UnregisterListener"));
        }
        catch
        {
            if(registered && listenerPointer is not null) { try { unregisterListener(source.Value,listenerPointer.DangerousGetHandle()); } catch { } }
            try { listenerPointer?.Dispose(); } catch { }
            try { listener?.Dispose(); } catch { }
            try { source.Dispose(); } catch { }
            throw;
        }
    }

    private static VirtualBoxGuestFileEventSubscription CreateGuestFileEventSubscription<TFile,TEventSource,TListener,TEvent>(
        TFile file,Func<TFile,(int Result,IntPtr Pointer)> getEventSource,
        Func<TEventSource,(int Result,IntPtr Pointer)> createListener,
        Func<TEventSource,IntPtr,IntPtr,int,int> registerListener,
        Func<TEventSource,IntPtr,int,(int Result,IntPtr Pointer)> getEvent,
        Func<TEventSource,IntPtr,IntPtr,int> eventProcessed,
        Func<TEventSource,IntPtr,int> unregisterListener,
        Func<TEvent,(int Result,int Type)> getEventType,
        IReadOnlyCollection<VirtualBoxGuestFileEventType> eventTypes)
        where TFile:class where TEventSource:class where TListener:class where TEvent:class
    {
        var sourceResult=getEventSource(file);
        var source=AdoptGuestInterface<TEventSource>(sourceResult.Result,sourceResult.Pointer,"IFile.EventSource");
        ComObjectLease<TListener>? listener=null;
        ComInterfacePointerHandle? listenerPointer=null;
        var registered=false;
        try
        {
            var listenerResult=createListener(source.Value);
            listener=AdoptGuestInterface<TListener>(listenerResult.Result,listenerResult.Pointer,"IEventSource.CreateListener");
            listenerPointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(listener.Value,typeof(TListener)));
            var interestingValues=new List<int>(eventTypes.Count);
            foreach(var eventType in eventTypes) interestingValues.Add((int)eventType);
            using(var interesting=ComSafeArrayMarshaller.CreateInt32Array(interestingValues))
                HResult.ThrowIfFailed(registerListener(source.Value,listenerPointer.DangerousGetHandle(),interesting.DangerousGetHandle(),1),"IEventSource.RegisterListener");
            registered=true;

            var ownedListener=listener;
            var ownedPointer=listenerPointer;
            return new VirtualBoxGuestFileEventSubscription(source,ownedListener,ownedPointer,timeout=>
            {
                var result=getEvent(source.Value,ownedPointer.DangerousGetHandle(),timeout);
                if(result.Pointer==IntPtr.Zero)
                {
                    HResult.ThrowIfFailed(result.Result,"IEventSource.GetEvent");
                    return null;
                }
                var eventLease=AdoptGuestInterface<TEvent>(result.Result,result.Pointer,"IEventSource.GetEvent");
                using(eventLease)
                using(var eventPointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(eventLease.Value,typeof(TEvent))))
                {
                    Exception? failure=null; int eventType=0;
                    try
                    {
                        var typeResult=getEventType(eventLease.Value);
                        HResult.ThrowIfFailed(typeResult.Result,"IEvent.Type");
                        eventType=typeResult.Type;
                    }
                    catch(Exception ex) { failure=ex; }
                    try
                    {
                        HResult.ThrowIfFailed(eventProcessed(source.Value,ownedPointer.DangerousGetHandle(),eventPointer.DangerousGetHandle()),"IEventSource.EventProcessed");
                    }
                    catch(Exception ex) { failure ??= ex; }
                    if(failure is not null) throw failure;
                    return new VirtualBoxGuestFileEvent((VirtualBoxGuestFileEventType)eventType);
                }
            },()=>HResult.ThrowIfFailed(unregisterListener(source.Value,ownedPointer.DangerousGetHandle()),"IEventSource.UnregisterListener"));
        }
        catch
        {
            if(registered && listenerPointer is not null)
            {
                try { unregisterListener(source.Value,listenerPointer.DangerousGetHandle()); } catch { }
            }
            try { listenerPointer?.Dispose(); } catch { }
            try { listener?.Dispose(); } catch { }
            try { source.Dispose(); } catch { }
            throw;
        }
    }

    private static VirtualBoxGuestFileInformation ExecuteGuestFileQueryInfo<TInfo>(
        Func<(int Result,IntPtr Pointer)> query,Func<TInfo,VirtualBoxGuestFileInformation> create,string operation) where TInfo:class
    {
        var result=query();
        using var info=AdoptGuestInterface<TInfo>(result.Result,result.Pointer,operation);
        return create(info.Value);
    }

    private static byte[] ExecuteGuestFileReadAt<TGuestSession,TFile>(TGuestSession session,
        Func<TGuestSession,IntPtr,(int Result,IntPtr Pointer)> open,
        Func<TFile,long,uint,uint,(int Result,IntPtr Data)> readAt,Func<TFile,int> close,
        string path,long offset,uint count,uint timeoutMilliseconds) where TFile:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        var opened=open(session,pathValue.DangerousGetHandle());
        using var file=AdoptGuestInterface<TFile>(opened.Result,opened.Pointer,"IGuestSession.FileOpen");
        byte[] contents;
        try
        {
            var result=readAt(file.Value,offset,count,timeoutMilliseconds);
            using var data=ComSafeArrayHandle.FromOwned(result.Data);
            HResult.ThrowIfFailed(result.Result,"IFile.ReadAt");
            contents=ComSafeArrayMarshaller.ReadByteArray(data);
            if(contents.Length>count) throw new InvalidOperationException("The guest file reader returned more bytes than requested.");
        }
        catch { try { close(file.Value); } catch { } throw; }
        HResult.ThrowIfFailed(close(file.Value),"IFile.Close");
        return contents;
    }

    private static long ExecuteGuestFileWriteAt<TGuestSession,TFile>(TGuestSession session,
        Func<TGuestSession,IntPtr,(int Result,IntPtr Pointer)> open,
        Func<TFile,long,IntPtr,uint,(int Result,uint Written)> writeAt,Func<TFile,int> close,
        string path,long offset,byte[] contents,uint timeoutMilliseconds) where TFile:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        var opened=open(session,pathValue.DangerousGetHandle());
        using var file=AdoptGuestInterface<TFile>(opened.Result,opened.Pointer,"IGuestSession.FileOpen");
        long totalWritten=0;
        try
        {
            while(totalWritten<contents.LongLength)
            {
                var count=(int)Math.Min(65536L,contents.LongLength-totalWritten);
                var segment=new byte[count];
                Array.Copy(contents,checked((int)totalWritten),segment,0,count);
                using var data=ComSafeArrayMarshaller.CreateByteArray(segment);
                var result=writeAt(file.Value,checked(offset+totalWritten),data.DangerousGetHandle(),timeoutMilliseconds);
                HResult.ThrowIfFailed(result.Result,"IFile.WriteAt");
                if(result.Written==0) throw new IOException("The guest file writer made no forward progress.");
                if(result.Written>(uint)count) throw new InvalidOperationException("The guest file writer reported more bytes than supplied.");
                totalWritten=checked(totalWritten+result.Written);
            }
        }
        catch { try { close(file.Value); } catch { } throw; }
        HResult.ThrowIfFailed(close(file.Value),"IFile.Close");
        return totalWritten;
    }

    private static string CreateGuestTemporaryFilePath<TGuestSession,TFile>(TGuestSession session,
        Func<TGuestSession,IntPtr,uint,IntPtr,bool,(int Result,IntPtr Pointer)> create,
        Func<TFile,(int Result,IntPtr Value)> getFilename,Func<TFile,int> close,
        string templateName,uint mode,string path,bool secure) where TFile:class
    {
        using var templateValue=BStrHandle.Allocate(templateName);
        using var pathValue=BStrHandle.Allocate(path);
        var created=create(session,templateValue.DangerousGetHandle(),mode,pathValue.DangerousGetHandle(),secure);
        using var file=AdoptGuestInterface<TFile>(created.Result,created.Pointer,"IGuestSession.FileCreateTemp");
        var closeAttempted=false;
        try
        {
            var filename=ReadGuestBStr(()=>getFilename(file.Value),"IFile.Filename");
            if(string.IsNullOrWhiteSpace(filename)) throw new InvalidOperationException("The temporary guest file returned an empty filename.");
            var closeResult=close(file.Value);
            HResult.ThrowIfFailed(closeResult,"IGuestFile.Close");
            closeAttempted=true;
            return filename;
        }
        catch
        {
            if(!closeAttempted) { try { close(file.Value); } catch { } }
            throw;
        }
    }

    private static VirtualBoxGuestFile CreateGuestFile<TGuestSession,TFile>(TGuestSession session,
        Func<TGuestSession,IntPtr,int,int,int,uint,(int Result,IntPtr Pointer)> open,Func<TFile,int> close,
        Func<TFile,uint,uint,(int Result,IntPtr Data)> read,Func<TFile,IntPtr,uint,(int Result,uint Written)> write,
        Func<TFile,long,VirtualBoxGuestFileSeekOrigin,(int Result,long Position)> seek,
        Func<TFile,(int Result,long Size)> querySize,Func<TFile,long,int> setSize,
        Func<TFile,VirtualBoxGuestFileHandleInformation> getInformation,
        Func<TFile,VirtualBoxGuestFileInformation> queryInfo,Func<TFile,IntPtr,uint,int> setAcl,
        Func<TFile,long,uint,uint,(int Result,IntPtr Data)> readAt,
        Func<TFile,long,IntPtr,uint,(int Result,uint Written)> writeAt,
        Func<TFile,IReadOnlyCollection<VirtualBoxGuestFileEventType>,VirtualBoxGuestFileEventSubscription> subscribeEvents,
        string path,VirtualBoxGuestFileAccessMode access,VirtualBoxGuestFileOpenAction action,int sharingMode,uint creationMode) where TFile:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        var opened=open(session,pathValue.DangerousGetHandle(),(int)access,(int)action,sharingMode,creationMode);
        var operation = sharingMode == 0 ? "IGuestSession.FileOpen" : "IGuestSession.FileOpenEx";
        var file=AdoptGuestInterface<TFile>(opened.Result,opened.Pointer,operation);
        return new VirtualBoxGuestFile(file,
            ()=>HResult.ThrowIfFailed(close(file.Value),"IGuestFile.Close"),
            (count,timeout)=>
            {
                var result=read(file.Value,count,timeout);
                using var data=ComSafeArrayHandle.FromOwned(result.Data);
                HResult.ThrowIfFailed(result.Result,"IFile.Read");
                var bytes=ComSafeArrayMarshaller.ReadByteArray(data);
                if(bytes.Length>count) throw new InvalidOperationException("The guest file reader returned more bytes than requested.");
                return bytes;
            },
            (contents,timeout)=>
            {
                using var data=ComSafeArrayMarshaller.CreateByteArray(contents);
                var result=write(file.Value,data.DangerousGetHandle(),timeout);
                HResult.ThrowIfFailed(result.Result,"IFile.Write");
                if(result.Written>(uint)contents.Length) throw new InvalidOperationException("The guest file writer reported more bytes than supplied.");
                return result.Written;
            },
            (offset,origin)=>
            {
                var result=seek(file.Value,offset,origin);
                HResult.ThrowIfFailed(result.Result,"IFile.Seek");
                return result.Position;
            },
            ()=>
            {
                var result=querySize(file.Value);
                HResult.ThrowIfFailed(result.Result,"IFile.QuerySize");
                if(result.Size<0) throw new InvalidOperationException("The guest file reported a negative size.");
                return result.Size;
            },
            size=>HResult.ThrowIfFailed(setSize(file.Value,size),"IFile.SetSize"),
            ()=>getInformation(file.Value),
            ()=>queryInfo(file.Value),
            (acl,mode)=>
            {
                using var aclValue=BStrHandle.Allocate(acl);
                HResult.ThrowIfFailed(setAcl(file.Value,aclValue.DangerousGetHandle(),mode),"IFile.SetACL");
            },
            (offset,count,timeout)=>
            {
                var result=readAt(file.Value,offset,count,timeout);
                using var data=ComSafeArrayHandle.FromOwned(result.Data);
                HResult.ThrowIfFailed(result.Result,"IFile.ReadAt");
                var bytes=ComSafeArrayMarshaller.ReadByteArray(data);
                if(bytes.Length>count) throw new InvalidOperationException("The guest file reader returned more bytes than requested.");
                return bytes;
            },
            (offset,contents,timeout)=>
            {
                using var data=ComSafeArrayMarshaller.CreateByteArray(contents);
                var result=writeAt(file.Value,offset,data.DangerousGetHandle(),timeout);
                HResult.ThrowIfFailed(result.Result,"IFile.WriteAt");
                if(result.Written>(uint)contents.Length) throw new InvalidOperationException("The guest file writer reported more bytes than supplied.");
                return result.Written;
            },
            eventTypes=>subscribeEvents(file.Value,eventTypes));
    }

    private static void ExecuteGuestSymbolicLinkCreate<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,VirtualBoxGuestSymbolicLinkType,int> create,string path,string target,VirtualBoxGuestSymbolicLinkType type)
    {
        using var linkValue=BStrHandle.Allocate(path);
        using var targetValue=BStrHandle.Allocate(target);
        HResult.ThrowIfFailed(create(session,linkValue.DangerousGetHandle(),targetValue.DangerousGetHandle(),type),"IGuestSession.SymlinkCreate");
    }

    private static string ReadGuestSymbolicLink<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,(int Result,IntPtr Value)> read,string path)
    {
        using var pathValue=BStrHandle.Allocate(path);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(Array.Empty<int>());
        return ReadGuestBStr(()=>read(session,pathValue.DangerousGetHandle(),flags.DangerousGetHandle()),"IGuestSession.SymlinkRead");
    }

    private static void ExecuteGuestFileSystemObjectRename<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,IntPtr,int> rename,string oldPath,string newPath,bool replace)
    {
        using var oldValue=BStrHandle.Allocate(oldPath);
        using var newValue=BStrHandle.Allocate(newPath);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(replace ? new[] { 1 } : Array.Empty<int>());
        HResult.ThrowIfFailed(rename(session,oldValue.DangerousGetHandle(),newValue.DangerousGetHandle(),flags.DangerousGetHandle()),"IGuestSession.FsObjRename");
    }

    internal static int[] BuildGuestFileCopyFlags(VirtualBoxGuestFileCopyOptions options)
    {
        const VirtualBoxGuestFileCopyOptions all = VirtualBoxGuestFileCopyOptions.NoReplace |
            VirtualBoxGuestFileCopyOptions.FollowLinks | VirtualBoxGuestFileCopyOptions.Update;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        var flags = new List<int>(3);
        if (options.HasFlag(VirtualBoxGuestFileCopyOptions.NoReplace)) flags.Add(1);
        if (options.HasFlag(VirtualBoxGuestFileCopyOptions.FollowLinks)) flags.Add(2);
        if (options.HasFlag(VirtualBoxGuestFileCopyOptions.Update)) flags.Add(4);
        return flags.ToArray();
    }

    internal static int[] BuildGuestDirectoryCopyFlags(VirtualBoxGuestDirectoryCopyOptions options, bool supportsAdvancedOptions)
    {
        const VirtualBoxGuestDirectoryCopyOptions all = VirtualBoxGuestDirectoryCopyOptions.CopyIntoExisting |
            VirtualBoxGuestDirectoryCopyOptions.Recursive | VirtualBoxGuestDirectoryCopyOptions.FollowLinks;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        const VirtualBoxGuestDirectoryCopyOptions advanced = VirtualBoxGuestDirectoryCopyOptions.Recursive |
            VirtualBoxGuestDirectoryCopyOptions.FollowLinks;
        if (!supportsAdvancedOptions && (options & advanced) != 0)
            throw new NotSupportedException("Recursive and follow-link directory copy flags require VirtualBox 7.0 or later.");
        var flags = new List<int>(3);
        if (options.HasFlag(VirtualBoxGuestDirectoryCopyOptions.CopyIntoExisting)) flags.Add(1);
        if (options.HasFlag(VirtualBoxGuestDirectoryCopyOptions.Recursive)) flags.Add(2);
        if (options.HasFlag(VirtualBoxGuestDirectoryCopyOptions.FollowLinks)) flags.Add(4);
        return flags.ToArray();
    }

    private static void ExecuteGuestFileSystemCopy<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,IntPtr,(int Result,IntPtr Progress)> copy,
        string sourcePath,string destinationPath,int[] flagValues,string operation)
    {
        using var source=BStrHandle.Allocate(sourcePath);
        using var destination=BStrHandle.Allocate(destinationPath);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(flagValues);
        var result=copy(session,source.DangerousGetHandle(),destination.DangerousGetHandle(),flags.DangerousGetHandle());
        using var progress=AdoptGuestInterface<VirtualBox.Interop.V7_2_24.IProgress>(result.Result,result.Progress,operation);
        HResult.ThrowIfFailed(progress.Value.WaitForCompletion(-1),"IProgress.WaitForCompletion");
        HResult.ThrowIfFailed(progress.Value.Completed(out var completed),"IProgress.Completed");
        if(completed==0)throw new TimeoutException($"{operation} did not complete.");
        HResult.ThrowIfFailed(progress.Value.ResultCode(out var resultCode),"IProgress.ResultCode");
        HResult.ThrowIfFailed(resultCode,operation);
    }

    private static void ExecuteGuestFileSystemBatchCopy<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,IntPtr,IntPtr,(int Result,IntPtr Progress)> copy,
        string[] sources,string[] filters,string[] flags,string destination,string operation)
    {
        using var sourceValues=ComSafeArrayMarshaller.CreateBstrArray(sources);
        using var filterValues=ComSafeArrayMarshaller.CreateBstrArray(filters);
        using var flagValues=ComSafeArrayMarshaller.CreateBstrArray(flags);
        using var destinationValue=BStrHandle.Allocate(destination);
        var result=copy(session,sourceValues.DangerousGetHandle(),filterValues.DangerousGetHandle(),flagValues.DangerousGetHandle(),destinationValue.DangerousGetHandle());
        using var progress=AdoptGuestInterface<VirtualBox.Interop.V7_2_24.IProgress>(result.Result,result.Progress,operation);
        HResult.ThrowIfFailed(progress.Value.WaitForCompletion(-1),"IProgress.WaitForCompletion");
        HResult.ThrowIfFailed(progress.Value.Completed(out var completed),"IProgress.Completed");
        if(completed==0)throw new TimeoutException($"{operation} did not complete.");
        HResult.ThrowIfFailed(progress.Value.ResultCode(out var resultCode),"IProgress.ResultCode");
        HResult.ThrowIfFailed(resultCode,operation);
    }

    internal static int[] BuildGuestFileSystemObjectMoveFlags(VirtualBoxGuestFileSystemObjectMoveOptions options)
    {
        const VirtualBoxGuestFileSystemObjectMoveOptions all = VirtualBoxGuestFileSystemObjectMoveOptions.Replace |
            VirtualBoxGuestFileSystemObjectMoveOptions.FollowLinks | VirtualBoxGuestFileSystemObjectMoveOptions.AllowDirectoryMoves;
        if ((options & ~all) != 0) throw new ArgumentOutOfRangeException(nameof(options));
        var values = new List<int>();
        if (options.HasFlag(VirtualBoxGuestFileSystemObjectMoveOptions.Replace)) values.Add(1);
        if (options.HasFlag(VirtualBoxGuestFileSystemObjectMoveOptions.FollowLinks)) values.Add(2);
        if (options.HasFlag(VirtualBoxGuestFileSystemObjectMoveOptions.AllowDirectoryMoves)) values.Add(4);
        return values.ToArray();
    }

    private static void ExecuteGuestFileSystemObjectMove<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,IntPtr,(int Result,IntPtr Progress)> move,
        string sourcePath,string destinationPath,VirtualBoxGuestFileSystemObjectMoveOptions options)
    {
        using var source=BStrHandle.Allocate(sourcePath);
        using var destination=BStrHandle.Allocate(destinationPath);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(BuildGuestFileSystemObjectMoveFlags(options));
        var result=move(session,source.DangerousGetHandle(),destination.DangerousGetHandle(),flags.DangerousGetHandle());
        using var progress=AdoptGuestInterface<VirtualBox.Interop.V7_2_24.IProgress>(result.Result,result.Progress,"IGuestSession.FsObjMove");
        HResult.ThrowIfFailed(progress.Value.WaitForCompletion(-1),"IProgress.WaitForCompletion");
        HResult.ThrowIfFailed(progress.Value.Completed(out var completed),"IProgress.Completed");
        if(completed==0)throw new TimeoutException("IGuestSession.FsObjMove did not complete.");
        HResult.ThrowIfFailed(progress.Value.ResultCode(out var resultCode),"IProgress.ResultCode");
        HResult.ThrowIfFailed(resultCode,"IGuestSession.FsObjMove");
    }

    private static void CompleteGuestProgress(int result, IntPtr progressPointer, string operation)
    {
        using var progress=AdoptGuestInterface<VirtualBox.Interop.V7_2_24.IProgress>(result,progressPointer,operation);
        HResult.ThrowIfFailed(progress.Value.WaitForCompletion(-1),"IProgress.WaitForCompletion");
        HResult.ThrowIfFailed(progress.Value.Completed(out var completed),"IProgress.Completed");
        if(completed==0) throw new TimeoutException($"{operation} did not complete.");
        HResult.ThrowIfFailed(progress.Value.ResultCode(out var resultCode),"IProgress.ResultCode");
        HResult.ThrowIfFailed(resultCode,operation);
    }

    private static void ExecuteGuestFileSystemObjectRemoveArray<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,(int Result,IntPtr Progress)> remove,string[] paths,string operation)
    {
        using var pathValues=ComSafeArrayMarshaller.CreateBstrArray(paths);
        var result=remove(session,pathValues.DangerousGetHandle());
        CompleteGuestProgress(result.Result,result.Progress,operation);
    }

    private static void ExecuteGuestFileSystemObjectMoveArray<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,IntPtr,(int Result,IntPtr Progress)> move,string[] sources,string destinationPath,
        VirtualBoxGuestFileSystemObjectMoveOptions options,string operation)
    {
        using var sourceValues=ComSafeArrayMarshaller.CreateBstrArray(sources);
        using var destinationValue=BStrHandle.Allocate(destinationPath);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(BuildGuestFileSystemObjectMoveFlags(options));
        var result=move(session,sourceValues.DangerousGetHandle(),destinationValue.DangerousGetHandle(),flags.DangerousGetHandle());
        CompleteGuestProgress(result.Result,result.Progress,operation);
    }

    private static void ExecuteGuestFileSystemObjectCopyArray<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,IntPtr,(int Result,IntPtr Progress)> copy,string[] sources,string destinationPath,
        VirtualBoxGuestFileCopyOptions options,string operation)
    {
        using var sourceValues=ComSafeArrayMarshaller.CreateBstrArray(sources);
        using var destinationValue=BStrHandle.Allocate(destinationPath);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(BuildGuestFileCopyFlags(options));
        var result=copy(session,sourceValues.DangerousGetHandle(),destinationValue.DangerousGetHandle(),flags.DangerousGetHandle());
        CompleteGuestProgress(result.Result,result.Progress,operation);
    }

    private static void ExecuteGuestFileSystemObjectSetAcl<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,int,IntPtr,uint,int> setAcl,string path,bool followSymlinks,string acl,uint mode,string operation)
    {
        using var pathValue=BStrHandle.Allocate(path);
        using var aclValue=BStrHandle.Allocate(acl);
        HResult.ThrowIfFailed(setAcl(session,pathValue.DangerousGetHandle(),followSymlinks?1:0,aclValue.DangerousGetHandle(),mode),operation);
    }

    private static VirtualBoxGuestDirectory CreateGuestDirectory<TGuestSession,TDirectory,TInfo>(
        TGuestSession session, Func<TGuestSession,IntPtr,IntPtr,IntPtr,(int Result,IntPtr Pointer)> open,
        Func<TDirectory,(int Result,IntPtr Pointer)> read, Func<TDirectory,int> rewind, Func<TDirectory,int> close,
        string path, string filter, Func<TInfo,VirtualBoxGuestDirectoryEntry> create,
        Func<TDirectory,IReadOnlyCollection<VirtualBoxGuestDirectoryEventType>,VirtualBoxGuestDirectoryEventSubscription>? subscribeEvents = null)
        where TDirectory:class where TInfo:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        using var filterValue=BStrHandle.Allocate(filter);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(Array.Empty<int>());
        var opened=open(session,pathValue.DangerousGetHandle(),filterValue.DangerousGetHandle(),flags.DangerousGetHandle());
        var directory=AdoptGuestInterface<TDirectory>(opened.Result,opened.Pointer,"IGuestSession.DirectoryOpen");
        try
        {
            return new VirtualBoxGuestDirectory(directory,path,filter,
                () =>
                {
                    var next=read(directory.Value);
                    if(next.Result==unchecked((int)0x80BB0001))
                    {
                        if(next.Pointer!=IntPtr.Zero) using(var endOfDirectory=ComObjectLease<TInfo>.FromOwnedIUnknown(next.Pointer)) { }
                        return null;
                    }
                    using var info=AdoptGuestInterface<TInfo>(next.Result,next.Pointer,"IDirectory.Read");
                    return create(info.Value);
                },
                () => HResult.ThrowIfFailed(rewind(directory.Value),"IDirectory.Rewind"),
                () => HResult.ThrowIfFailed(close(directory.Value),"IDirectory.Close"),
                subscribeEvents is null ? null : eventTypes => subscribeEvents(directory.Value,eventTypes));
        }
        catch { directory.Dispose(); throw; }
    }

    private static IReadOnlyList<VirtualBoxGuestDirectoryEntry> ExecuteGuestDirectoryContents<TGuestSession,TDirectory,TInfo>(
        TGuestSession session,Func<TGuestSession,IntPtr,IntPtr,IntPtr,(int Result,IntPtr Pointer)> open,
        Func<TDirectory,(int Result,IntPtr Pointer)> read,Func<TDirectory,int> close,string path,string filter,
        Func<TInfo,VirtualBoxGuestDirectoryEntry> create) where TDirectory:class where TInfo:class
    {
        using var pathValue=BStrHandle.Allocate(path);
        using var filterValue=BStrHandle.Allocate(filter);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(Array.Empty<int>());
        var opened=open(session,pathValue.DangerousGetHandle(),filterValue.DangerousGetHandle(),flags.DangerousGetHandle());
        using var directory=AdoptGuestInterface<TDirectory>(opened.Result,opened.Pointer,"IGuestSession.DirectoryOpen");
        var entries=new List<VirtualBoxGuestDirectoryEntry>();
        try
        {
            while(true)
            {
                var next=read(directory.Value);
                if(next.Result==unchecked((int)0x80BB0001))
                {
                    if(next.Pointer!=IntPtr.Zero) using(var endOfDirectory=ComObjectLease<TInfo>.FromOwnedIUnknown(next.Pointer)) { }
                    break;
                }
                using var info=AdoptGuestInterface<TInfo>(next.Result,next.Pointer,"IDirectory.Read");
                entries.Add(create(info.Value));
            }
        }
        catch
        {
            try { close(directory.Value); } catch { }
            throw;
        }
        HResult.ThrowIfFailed(close(directory.Value),"IDirectory.Close");
        return entries.AsReadOnly();
    }

    private static string ReadGuestBStr(Func<(int Result,IntPtr Value)> getter,string operation)
    {
        var result=getter();
        using var value=BStrHandle.FromOwned(result.Value);
        HResult.ThrowIfFailed(result.Result,operation);
        return value.ToManagedString() ?? string.Empty;
    }

    private static TValue ReadGuestValue<TValue>(Func<(int Result,TValue Value)> getter,string operation)
    {
        var result=getter();
        HResult.ThrowIfFailed(result.Result,operation);
        return result.Value;
    }

    private static void ExecuteGuestDirectoryCreate<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,int> create,string path,uint mode,bool createParents)
    {
        using var pathValue=BStrHandle.Allocate(path);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(createParents ? new[] { 1 } : Array.Empty<int>());
        HResult.ThrowIfFailed(create(session,pathValue.DangerousGetHandle(),flags.DangerousGetHandle()),"IGuestSession.DirectoryCreate");
    }

    private static void ExecuteGuestPath<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,int> operation,string path,string operationName)
    {
        using var pathValue=BStrHandle.Allocate(path);
        HResult.ThrowIfFailed(operation(session,pathValue.DangerousGetHandle()),operationName);
    }

    private static void ExecuteGuestProgressOperation<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,(int Result,IntPtr Progress)> operation,string path,string operationName)
    {
        using var pathValue=BStrHandle.Allocate(path);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(Array.Empty<int>());
        var result=operation(session,pathValue.DangerousGetHandle(),flags.DangerousGetHandle());
        using var progress=AdoptGuestInterface<VirtualBox.Interop.V7_2_24.IProgress>(result.Result,result.Progress,operationName);
        HResult.ThrowIfFailed(progress.Value.WaitForCompletion(-1),"IProgress.WaitForCompletion");
        HResult.ThrowIfFailed(progress.Value.Completed(out var completed),"IProgress.Completed");
        if(completed==0)throw new TimeoutException($"{operationName} did not complete.");
        HResult.ThrowIfFailed(progress.Value.ResultCode(out var resultCode),"IProgress.ResultCode");
        HResult.ThrowIfFailed(resultCode,operationName);
    }

    private static void ExecuteGuestFileCopy<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,IntPtr,(int Result,IntPtr Progress)> copy,
        string sourcePath,string destinationPath,string operation)
    {
        using var source=BStrHandle.Allocate(sourcePath);
        using var destination=BStrHandle.Allocate(destinationPath);
        using var flags=ComSafeArrayMarshaller.CreateInt32Array(Array.Empty<int>());
        var result=copy(session,source.DangerousGetHandle(),destination.DangerousGetHandle(),flags.DangerousGetHandle());
        using var progress=AdoptGuestInterface<VirtualBox.Interop.V7_2_24.IProgress>(result.Result,result.Progress,operation);
        HResult.ThrowIfFailed(progress.Value.WaitForCompletion(-1),"IProgress.WaitForCompletion");
        HResult.ThrowIfFailed(progress.Value.Completed(out var completed),"IProgress.Completed");
        if(completed==0)throw new TimeoutException($"{operation} did not complete.");
        HResult.ThrowIfFailed(progress.Value.ResultCode(out var resultCode),"IProgress.ResultCode");
        HResult.ThrowIfFailed(resultCode,operation);
    }

    internal static int[] BuildGuestProcessCreateFlags(VirtualBoxGuestProcessOutputOptions outputOptions,
        VirtualBoxGuestProcessCreationOptions creationOptions)
    {
        const VirtualBoxGuestProcessOutputOptions validOutputOptions =
            VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput | VirtualBoxGuestProcessOutputOptions.CaptureStandardError;
        const VirtualBoxGuestProcessCreationOptions validCreationOptions = (VirtualBoxGuestProcessCreationOptions)255;
        if ((outputOptions & ~validOutputOptions) != 0) throw new ArgumentOutOfRangeException(nameof(outputOptions));
        if ((creationOptions & ~validCreationOptions) != 0) throw new ArgumentOutOfRangeException(nameof(creationOptions));

        var flags = new List<int>(9);
        foreach (VirtualBoxGuestProcessCreationOptions flag in Enum.GetValues(typeof(VirtualBoxGuestProcessCreationOptions)))
        {
            if (flag != VirtualBoxGuestProcessCreationOptions.None && (creationOptions & flag) == flag)
                flags.Add((int)flag);
        }
        if ((outputOptions & VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput) != 0 && !flags.Contains(16)) flags.Add(16);
        if ((outputOptions & VirtualBoxGuestProcessOutputOptions.CaptureStandardError) != 0 && !flags.Contains(32)) flags.Add(32);
        return flags.ToArray();
    }

    private static VirtualBoxGuestProcess CreateGuestProcess<TGuestSession,TProcess>(TGuestSession session,
        Func<TGuestSession,IntPtr,IntPtr,IntPtr,IntPtr,IntPtr,uint,(int Result,IntPtr Pointer)> create,
        string executablePath,string[] arguments,string? workingDirectory,uint timeoutMilliseconds,VirtualBoxGuestProcessOutputOptions outputOptions,string[] environment,VirtualBoxGuestProcessCreationOptions creationOptions,
        Func<TProcess,(int Result,uint Value)> getProcessId,Func<TProcess,(int Result,int Value)> getStatus,
        Func<TProcess,(int Result,int Value)> getExitCode,Func<TProcess,uint,uint,(int Result,int Reason)> waitFor,
        Func<TProcess,IReadOnlyList<VirtualBoxGuestProcessWaitForFlag>,uint,(int Result,int Reason)> waitForArray,
        Func<TProcess,int> terminate,
        Func<TProcess,(int Result,IntPtr Value)> getExecutablePath,
        Func<TProcess,(int Result,IntPtr Value)> getName,
        Func<TProcess,(int Result,IntPtr Value)> getArguments,
        Func<TProcess,(int Result,IntPtr Value)> getEnvironment,
        Func<TProcess,uint,uint,uint,(int Result,IntPtr Data)> readOutput,
        Func<TProcess,uint,uint,IntPtr,uint,(int Result,uint Written)> writeInput,
    string operationName = "IGuestSession.ProcessCreate",
        Func<TProcess,IReadOnlyCollection<VirtualBoxGuestProcessEventType>,VirtualBoxGuestProcessEventSubscription>? subscribeEvents = null) where TProcess:class
    {
        using var executable=BStrHandle.Allocate(executablePath);
        using var argumentArray=ComSafeArrayMarshaller.CreateBstrArray(arguments);
        using var environmentArray=ComSafeArrayMarshaller.CreateBstrArray(environment);
        using var flagsArray=ComSafeArrayMarshaller.CreateInt32Array(BuildGuestProcessCreateFlags(outputOptions,creationOptions));
        using var workingDirectoryValue=workingDirectory is null ? null : BStrHandle.Allocate(workingDirectory);
        var result=create(session,executable.DangerousGetHandle(),argumentArray.DangerousGetHandle(),
            workingDirectoryValue?.DangerousGetHandle() ?? IntPtr.Zero,environmentArray.DangerousGetHandle(),
            flagsArray.DangerousGetHandle(),timeoutMilliseconds);
        var lease=AdoptGuestInterface<TProcess>(result.Result,result.Pointer,operationName);
        try
        {
            return WrapGuestProcess(lease,lease.Value,
                getProcessId,getStatus,getExitCode,waitFor,waitForArray,terminate,getExecutablePath,getName,getArguments,getEnvironment,readOutput,writeInput,subscribeEvents);
        }
        catch { lease.Dispose(); throw; }
    }

    private static VirtualBoxGuestProcess WrapGuestProcess<TProcess>(IDisposable lease,TProcess process,
        Func<TProcess,(int Result,uint Value)> getProcessId,Func<TProcess,(int Result,int Value)> getStatus,
        Func<TProcess,(int Result,int Value)> getExitCode,Func<TProcess,uint,uint,(int Result,int Reason)> waitFor,
        Func<TProcess,IReadOnlyList<VirtualBoxGuestProcessWaitForFlag>,uint,(int Result,int Reason)> waitForArray,
        Func<TProcess,int> terminate,Func<TProcess,(int Result,IntPtr Value)> getExecutablePath,
        Func<TProcess,(int Result,IntPtr Value)> getName,Func<TProcess,(int Result,IntPtr Value)> getArguments,
        Func<TProcess,(int Result,IntPtr Value)> getEnvironment,
        Func<TProcess,uint,uint,uint,(int Result,IntPtr Data)> readOutput,
        Func<TProcess,uint,uint,IntPtr,uint,(int Result,uint Written)> writeInput,
        Func<TProcess,IReadOnlyCollection<VirtualBoxGuestProcessEventType>,VirtualBoxGuestProcessEventSubscription>? subscribeEvents = null) where TProcess:class
    {
        return new VirtualBoxGuestProcess(lease,
            ()=>{var value=getProcessId(process);HResult.ThrowIfFailed(value.Result,"IProcess.PID");return value.Value;},
            ()=>{var value=getStatus(process);HResult.ThrowIfFailed(value.Result,"IProcess.Status");return value.Value;},
            ()=>{var value=getExitCode(process);HResult.ThrowIfFailed(value.Result,"IProcess.ExitCode");return value.Value;},
            (waitForFlags,waitTimeout)=>{var value=waitFor(process,waitForFlags,waitTimeout);HResult.ThrowIfFailed(value.Result,"IProcess.WaitFor");return value.Reason;},
            ()=>HResult.ThrowIfFailed(terminate(process),"IProcess.Terminate"),
            (stream,count,timeout)=>ReadGuestProcessOutput(process,readOutput,stream,count,timeout),
            (contents,endOfFile,timeout)=>WriteGuestProcessInput(process,writeInput,contents,endOfFile,timeout),
            ()=>ReadGuestBStr(()=>getExecutablePath(process),"IProcess.ExecutablePath"),
            ()=>ReadGuestBStr(()=>getName(process),"IProcess.Name"),
            ()=>ReadGuestBstrArray(process,getArguments,"IProcess.Arguments"),
            ()=>ReadGuestBstrArray(process,getEnvironment,"IProcess.Environment"),
            (flags,timeout)=>{var value=waitForArray(process,flags,timeout);HResult.ThrowIfFailed(value.Result,"IProcess.WaitForArray");return (VirtualBoxGuestProcessWaitResult)value.Reason;},
            subscribeEvents: subscribeEvents is null ? null : eventTypes=>subscribeEvents(process,eventTypes));
    }

    private static IReadOnlyList<VirtualBoxGuestFileHandleSnapshot> ReadGuestFileHandles<TGuestSession,TFile>(
        TGuestSession session, Func<TGuestSession,(int Result,IntPtr Pointer)> getFiles,
        Func<TFile,(int Result,uint Id)> getId, Func<TFile,(int Result,IntPtr Filename)> getFilename) where TFile:class
    {
        var result=getFiles(session);
        using var array=ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result,"IGuestSession.Files");
        var files=ComSafeArrayMarshaller.ReadInterfaceArray<TFile>(array);
        try
        {
            var snapshot=new List<VirtualBoxGuestFileHandleSnapshot>(files.Count);
            var seen=new HashSet<uint>();
            foreach(var file in files)
            {
                var id=getId(file); HResult.ThrowIfFailed(id.Result,"IFile.Id");
                if(id.Id==0) throw new InvalidOperationException("VirtualBox returned a zero guest file identifier.");
                if(!seen.Add(id.Id)) throw new InvalidOperationException($"VirtualBox returned duplicate guest file identifier {id.Id}.");
                var filename=getFilename(file);
                snapshot.Add(new VirtualBoxGuestFileHandleSnapshot(id.Id,ReadGuestBStr(()=>filename,"IFile.Filename")));
            }
            return Array.AsReadOnly(snapshot.ToArray());
        }
        finally { foreach(var file in files) ComObjectMarshaller.Release(file); }
    }

    private static IReadOnlyList<string> ReadGuestDirectoryNames<TGuestSession,TDirectory>(
        TGuestSession session, Func<TGuestSession,(int Result,IntPtr Pointer)> getDirectories,
        Func<TDirectory,(int Result,IntPtr Name)> getName) where TDirectory:class
    {
        var result=getDirectories(session);
        using var array=ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result,"IGuestSession.Directories");
        var directories=ComSafeArrayMarshaller.ReadInterfaceArray<TDirectory>(array);
        try
        {
            var snapshot=new List<string>(directories.Count);
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var directory in directories)
            {
                var name=getName(directory);
                var value=ReadGuestBStr(()=>name,"IDirectory.DirectoryName");
                if(string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("VirtualBox returned an empty guest directory name.");
                if(!seen.Add(value)) throw new InvalidOperationException($"VirtualBox returned duplicate guest directory name '{value}'.");
                snapshot.Add(value);
            }
            return Array.AsReadOnly(snapshot.ToArray());
        }
        finally { foreach(var directory in directories) ComObjectMarshaller.Release(directory); }
    }

    private static IReadOnlyList<uint> ReadGuestProcessIds<TGuestSession,TProcess>(
        TGuestSession session,
        Func<TGuestSession,(int Result,IntPtr Pointer)> getProcesses,
        Func<TProcess,(int Result,uint ProcessId)> getProcessId)
        where TProcess : class
    {
        var result = getProcesses(session);
        using var processesArray = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, "IGuestSession.Processes");
        var processes = ComSafeArrayMarshaller.ReadInterfaceArray<TProcess>(processesArray);
        try
        {
            var processIds = new List<uint>(processes.Count);
            var seen = new HashSet<uint>();
            foreach (var process in processes)
            {
                var processId = getProcessId(process);
                HResult.ThrowIfFailed(processId.Result, "IProcess.PID");
                if (processId.ProcessId == 0)
                    throw new InvalidOperationException("VirtualBox returned a zero guest process identifier.");
                if (!seen.Add(processId.ProcessId))
                    throw new InvalidOperationException($"VirtualBox returned duplicate guest process identifier {processId.ProcessId}.");
                processIds.Add(processId.ProcessId);
            }
            return Array.AsReadOnly(processIds.ToArray());
        }
        finally
        {
            foreach (var process in processes) ComObjectMarshaller.Release(process);
        }
    }

    private static VirtualBoxGuestProcess GetGuestProcess<TGuestSession,TProcess>(TGuestSession session,uint processId,
        Func<TGuestSession,uint,(int Result,IntPtr Pointer)> get,
        Func<TProcess,(int Result,uint Value)> getProcessId,Func<TProcess,(int Result,int Value)> getStatus,
        Func<TProcess,(int Result,int Value)> getExitCode,Func<TProcess,uint,uint,(int Result,int Reason)> waitFor,
        Func<TProcess,IReadOnlyList<VirtualBoxGuestProcessWaitForFlag>,uint,(int Result,int Reason)> waitForArray,
        Func<TProcess,int> terminate,Func<TProcess,(int Result,IntPtr Value)> getExecutablePath,
        Func<TProcess,(int Result,IntPtr Value)> getName,Func<TProcess,(int Result,IntPtr Value)> getArguments,
        Func<TProcess,(int Result,IntPtr Value)> getEnvironment,
        Func<TProcess,uint,uint,uint,(int Result,IntPtr Data)> readOutput,
        Func<TProcess,uint,uint,IntPtr,uint,(int Result,uint Written)> writeInput,
        Func<TProcess,IReadOnlyCollection<VirtualBoxGuestProcessEventType>,VirtualBoxGuestProcessEventSubscription>? subscribeEvents = null) where TProcess:class
    {
        var result=get(session,processId);
        var lease=AdoptGuestInterface<TProcess>(result.Result,result.Pointer,"IGuestSession.ProcessGet");
        try { return WrapGuestProcess(lease,lease.Value,getProcessId,getStatus,getExitCode,waitFor,waitForArray,terminate,
            getExecutablePath,getName,getArguments,getEnvironment,readOutput,writeInput,subscribeEvents); }
        catch { lease.Dispose(); throw; }
    }

    private static VirtualBoxGuestProcessEventSubscription CreateGuestProcessEventSubscription<TProcess,TEventSource,TListener,TEvent>(
        TProcess process,Func<TProcess,(int Result,IntPtr Pointer)> getEventSource,
        Func<TEventSource,(int Result,IntPtr Pointer)> createListener,
        Func<TEventSource,IntPtr,IntPtr,int,int> registerListener,
        Func<TEventSource,IntPtr,int,(int Result,IntPtr Pointer)> getEvent,
        Func<TEventSource,IntPtr,IntPtr,int> eventProcessed,
        Func<TEventSource,IntPtr,int> unregisterListener,
        Func<TEvent,(int Result,int Type)> getEventType,
        Func<ComObjectLease<TEvent>,int,VirtualBoxGuestProcessEvent> getEventPayload,
        IReadOnlyCollection<VirtualBoxGuestProcessEventType> eventTypes)
        where TProcess:class where TEventSource:class where TListener:class where TEvent:class
    {
        var sourceResult=getEventSource(process);
        var source=AdoptGuestInterface<TEventSource>(sourceResult.Result,sourceResult.Pointer,"IProcess.EventSource");
        ComObjectLease<TListener>? listener=null; ComInterfacePointerHandle? listenerPointer=null; var registered=false;
        try
        {
            var listenerResult=createListener(source.Value);
            listener=AdoptGuestInterface<TListener>(listenerResult.Result,listenerResult.Pointer,"IEventSource.CreateListener");
            listenerPointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(listener.Value,typeof(TListener)));
            var values=new List<int>(eventTypes.Count); foreach(var eventType in eventTypes) values.Add((int)eventType);
            using(var interesting=ComSafeArrayMarshaller.CreateInt32Array(values))
                HResult.ThrowIfFailed(registerListener(source.Value,listenerPointer.DangerousGetHandle(),interesting.DangerousGetHandle(),1),"IEventSource.RegisterListener");
            registered=true; var ownedListener=listener; var ownedPointer=listenerPointer;
            return new VirtualBoxGuestProcessEventSubscription(source,ownedListener,ownedPointer,timeout=>
            {
                var result=getEvent(source.Value,ownedPointer.DangerousGetHandle(),timeout);
                if(result.Pointer==IntPtr.Zero) { HResult.ThrowIfFailed(result.Result,"IEventSource.GetEvent"); return null; }
                var eventLease=AdoptGuestInterface<TEvent>(result.Result,result.Pointer,"IEventSource.GetEvent");
                using(eventLease)
                using(var eventPointer=ComInterfacePointerHandle.Adopt(Marshal.GetComInterfaceForObject(eventLease.Value,typeof(TEvent))))
                {
                    Exception? failure=null; int eventType=0; VirtualBoxGuestProcessEvent? guestEvent=null;
                     try
                     {
                         var type=getEventType(eventLease.Value); HResult.ThrowIfFailed(type.Result,"IEvent.Type"); eventType=type.Type;
                         guestEvent=getEventPayload(eventLease,eventType);
                     }
                     catch(Exception ex) { failure=ex; }
                     try { HResult.ThrowIfFailed(eventProcessed(source.Value,ownedPointer.DangerousGetHandle(),eventPointer.DangerousGetHandle()),"IEventSource.EventProcessed"); }
                     catch(Exception ex) { failure ??= ex; }
                     if(failure is not null) throw failure;
                     return guestEvent ?? throw new InvalidOperationException("The guest-process event payload reader returned null.");
                }
            },()=>HResult.ThrowIfFailed(unregisterListener(source.Value,ownedPointer.DangerousGetHandle()),"IEventSource.UnregisterListener"));
        }
        catch
        {
            if(registered && listenerPointer is not null) { try { unregisterListener(source.Value,listenerPointer.DangerousGetHandle()); } catch { } }
            try { listenerPointer?.Dispose(); } catch { } try { listener?.Dispose(); } catch { } try { source.Dispose(); } catch { } throw;
        }
    }

    private static VirtualBoxErrorInfo? ReadGuestErrorInfo<TInfo>(
        Func<(int Result,IntPtr Pointer)> getErrorInfo,
        Func<TInfo,(int Result,int Value)> getResultCode,
        Func<TInfo,(int Result,int Value)> getResultDetail,
        Func<TInfo,(int Result,IntPtr Value)> getInterfaceId,
        Func<TInfo,(int Result,IntPtr Value)> getComponent,
        Func<TInfo,(int Result,IntPtr Value)> getText,
        Func<TInfo,(int Result,IntPtr Value)> getNext,
        int depth=0)
        where TInfo:class
    {
        var errorResult=getErrorInfo();
        if(errorResult.Pointer==IntPtr.Zero)
        {
            HResult.ThrowIfFailed(errorResult.Result,"IVirtualBoxErrorInfo");
            return null;
        }
        if(depth>=32)
        {
            using var abandoned=AdoptGuestInterface<TInfo>(errorResult.Result,errorResult.Pointer,"IVirtualBoxErrorInfo.Next");
            throw new InvalidOperationException("The VirtualBox extended error chain exceeded the supported maximum depth of 32.");
        }
        using var errorInfo=AdoptGuestInterface<TInfo>(errorResult.Result,errorResult.Pointer,"IVirtualBoxErrorInfo");
        var resultCode=ReadGuestValue(()=>getResultCode(errorInfo.Value),"IVirtualBoxErrorInfo.ResultCode");
        var resultDetail=ReadGuestValue(()=>getResultDetail(errorInfo.Value),"IVirtualBoxErrorInfo.ResultDetail");
        var interfaceId=ReadGuestBStr(()=>getInterfaceId(errorInfo.Value),"IVirtualBoxErrorInfo.InterfaceID");
        var component=ReadGuestBStr(()=>getComponent(errorInfo.Value),"IVirtualBoxErrorInfo.Component");
        var text=ReadGuestBStr(()=>getText(errorInfo.Value),"IVirtualBoxErrorInfo.Text");
        var nextResult=getNext(errorInfo.Value);
        var next=ReadGuestErrorInfo<TInfo>(()=>nextResult,getResultCode,getResultDetail,getInterfaceId,getComponent,getText,getNext,depth+1);
        return new VirtualBoxErrorInfo(resultCode,resultDetail,interfaceId,component,text,next);
    }

    private static VirtualBoxErrorInfo? ReadGuestErrorInfoV6_1_4((int Result,IntPtr Value) result) =>
        ReadGuestErrorInfo<VirtualBox.Interop.V6_1_4.IVirtualBoxErrorInfo>(()=>result,
            e=>{var hr=e.ResultCode(out var v);return(hr,v);},e=>{var hr=e.ResultDetail(out var v);return(hr,v);},
            e=>{var hr=e.InterfaceID(out var v);return(hr,v);},e=>{var hr=e.Component(out var v);return(hr,v);},
            e=>{var hr=e.Text(out var v);return(hr,v);},e=>{var hr=e.Next(out var v);return(hr,v);});

    private static VirtualBoxErrorInfo? ReadGuestErrorInfoV7_0_6((int Result,IntPtr Value) result) =>
        ReadGuestErrorInfo<VirtualBox.Interop.V7_0_6.IVirtualBoxErrorInfo>(()=>result,
            e=>{var hr=e.ResultCode(out var v);return(hr,v);},e=>{var hr=e.ResultDetail(out var v);return(hr,v);},
            e=>{var hr=e.InterfaceID(out var v);return(hr,v);},e=>{var hr=e.Component(out var v);return(hr,v);},
            e=>{var hr=e.Text(out var v);return(hr,v);},e=>{var hr=e.Next(out var v);return(hr,v);});

    private static VirtualBoxErrorInfo? ReadGuestErrorInfoV7_1_8((int Result,IntPtr Value) result) =>
        ReadGuestErrorInfo<VirtualBox.Interop.V7_1_8.IVirtualBoxErrorInfo>(()=>result,
            e=>{var hr=e.ResultCode(out var v);return(hr,v);},e=>{var hr=e.ResultDetail(out var v);return(hr,v);},
            e=>{var hr=e.InterfaceID(out var v);return(hr,v);},e=>{var hr=e.Component(out var v);return(hr,v);},
            e=>{var hr=e.Text(out var v);return(hr,v);},e=>{var hr=e.Next(out var v);return(hr,v);});

    private static VirtualBoxErrorInfo? ReadGuestErrorInfoV7_2_24((int Result,IntPtr Value) result) =>
        ReadGuestErrorInfo<VirtualBox.Interop.V7_2_24.IVirtualBoxErrorInfo>(()=>result,
            e=>{var hr=e.ResultCode(out var v);return(hr,v);},e=>{var hr=e.ResultDetail(out var v);return(hr,v);},
            e=>{var hr=e.InterfaceID(out var v);return(hr,v);},e=>{var hr=e.Component(out var v);return(hr,v);},
            e=>{var hr=e.Text(out var v);return(hr,v);},e=>{var hr=e.Next(out var v);return(hr,v);});

    private static VirtualBoxGuestProcessEvent ReadGuestProcessEventPayload<TEvent,TProcessEvent,TRegisteredEvent,TStateChangedEvent,TInputNotifyEvent,TOutputEvent>(
        ComObjectLease<TEvent> eventLease,int eventType,
        Func<ComObjectLease<TEvent>,ComObjectLease<TProcessEvent>> queryProcessEvent,
        Func<TProcessEvent,(int Result,uint Value)> getProcessId,
        Func<ComObjectLease<TEvent>,ComObjectLease<TRegisteredEvent>> queryRegisteredEvent,
        Func<TRegisteredEvent,(int Result,int Value)> getRegistered,
        Func<ComObjectLease<TEvent>,ComObjectLease<TStateChangedEvent>> queryStateChangedEvent,
        Func<TStateChangedEvent,(int Result,int Value)> getState,
        Func<TStateChangedEvent,(int Result,IntPtr Value)> getError,
        Func<(int Result,IntPtr Value),VirtualBoxErrorInfo?> readErrorInfo,
        Func<ComObjectLease<TEvent>,ComObjectLease<TInputNotifyEvent>> queryInputNotifyEvent,
        Func<TInputNotifyEvent,(int Result,int Value)> getInputStatus,
        Func<TInputNotifyEvent,(int Result,uint Value)> getInputHandle,
        Func<TInputNotifyEvent,(int Result,uint Value)> getInputProcessed,
        Func<ComObjectLease<TEvent>,ComObjectLease<TOutputEvent>> queryOutputEvent,
        Func<TOutputEvent,(int Result,uint Value)> getOutputHandle,
        Func<TOutputEvent,(int Result,uint Value)> getOutputProcessed,
        Func<TOutputEvent,(int Result,IntPtr Value)> getOutputData)
        where TEvent:class where TProcessEvent:class where TRegisteredEvent:class
        where TStateChangedEvent:class where TInputNotifyEvent:class where TOutputEvent:class
    {
        var type=(VirtualBoxGuestProcessEventType)eventType;
        using var processEvent=queryProcessEvent(eventLease);
        var processId=ReadGuestValue(()=>getProcessId(processEvent.Value),"IGuestProcessEvent.PID");
        switch(type)
        {
            case VirtualBoxGuestProcessEventType.OnGuestProcessRegistered:
                using(var registeredEvent=queryRegisteredEvent(eventLease))
                {
                    var registered=ReadGuestValue(()=>getRegistered(registeredEvent.Value),"IGuestProcessRegisteredEvent.Registered");
                    return new VirtualBoxGuestProcessEvent(type,processId:processId,registered:registered!=0);
                }
            case VirtualBoxGuestProcessEventType.OnGuestProcessStateChanged:
                using(var stateEvent=queryStateChangedEvent(eventLease))
                {
                    var status=ReadGuestValue(()=>getState(stateEvent.Value),"IGuestProcessStateChangedEvent.Status");
                    var errorResult=getError(stateEvent.Value);
                    var error=readErrorInfo(errorResult);
                    return new VirtualBoxGuestProcessEvent(type,processId:processId,status:status,error:error);
                }
            case VirtualBoxGuestProcessEventType.OnGuestProcessInputNotify:
                using(var inputEvent=queryInputNotifyEvent(eventLease))
                {
                    var handle=ReadGuestValue(()=>getInputHandle(inputEvent.Value),"IGuestProcessIOEvent.Handle");
                    var processed=ReadGuestValue(()=>getInputProcessed(inputEvent.Value),"IGuestProcessIOEvent.Processed");
                    var status=ReadGuestValue(()=>getInputStatus(inputEvent.Value),"IGuestProcessInputNotifyEvent.Status");
                    return new VirtualBoxGuestProcessEvent(type,processId:processId,inputStatus:status,handle:handle,processed:processed);
                }
            case VirtualBoxGuestProcessEventType.OnGuestProcessOutput:
                using(var outputEvent=queryOutputEvent(eventLease))
                {
                    var handle=ReadGuestValue(()=>getOutputHandle(outputEvent.Value),"IGuestProcessIOEvent.Handle");
                    var processed=ReadGuestValue(()=>getOutputProcessed(outputEvent.Value),"IGuestProcessIOEvent.Processed");
                    var dataResult=getOutputData(outputEvent.Value);
                    using var data=ComSafeArrayHandle.FromOwned(dataResult.Value);
                    HResult.ThrowIfFailed(dataResult.Result,"IGuestProcessOutputEvent.Data");
                    return new VirtualBoxGuestProcessEvent(type,processId:processId,handle:handle,processed:processed,data:ComSafeArrayMarshaller.ReadByteArray(data));
                }
            default:
                return new VirtualBoxGuestProcessEvent(type,processId:processId);
        }
    }

    private static VirtualBoxGuestProcessEvent ReadGuestProcessEventPayloadV6_1_4(ComObjectLease<VirtualBox.Interop.V6_1_4.IEvent> eventLease,int eventType) =>
        ReadGuestProcessEventPayload<VirtualBox.Interop.V6_1_4.IEvent,VirtualBox.Interop.V6_1_4.IGuestProcessEvent,VirtualBox.Interop.V6_1_4.IGuestProcessRegisteredEvent,VirtualBox.Interop.V6_1_4.IGuestProcessStateChangedEvent,VirtualBox.Interop.V6_1_4.IGuestProcessInputNotifyEvent,VirtualBox.Interop.V6_1_4.IGuestProcessOutputEvent>(eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V6_1_4.IGuestProcessEvent>(),e=>{var hr=e.PID(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V6_1_4.IGuestProcessRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V6_1_4.IGuestProcessStateChangedEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV6_1_4,
            lease=>lease.QueryInterface<VirtualBox.Interop.V6_1_4.IGuestProcessInputNotifyEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Handle(out var v);return(hr,v);},e=>{var hr=e.Processed(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V6_1_4.IGuestProcessOutputEvent>(),e=>{var hr=e.Handle(out var v);return(hr,v);},e=>{var hr=e.Processed(out var v);return(hr,v);},e=>{var hr=e.Data(out var v);return(hr,v);});

    private static VirtualBoxGuestProcessEvent ReadGuestProcessEventPayloadV7_0_6(ComObjectLease<VirtualBox.Interop.V7_0_6.IEvent> eventLease,int eventType) =>
        ReadGuestProcessEventPayload<VirtualBox.Interop.V7_0_6.IEvent,VirtualBox.Interop.V7_0_6.IGuestProcessEvent,VirtualBox.Interop.V7_0_6.IGuestProcessRegisteredEvent,VirtualBox.Interop.V7_0_6.IGuestProcessStateChangedEvent,VirtualBox.Interop.V7_0_6.IGuestProcessInputNotifyEvent,VirtualBox.Interop.V7_0_6.IGuestProcessOutputEvent>(eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_0_6.IGuestProcessEvent>(),e=>{var hr=e.PID(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_0_6.IGuestProcessRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_0_6.IGuestProcessStateChangedEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV7_0_6,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_0_6.IGuestProcessInputNotifyEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Handle(out var v);return(hr,v);},e=>{var hr=e.Processed(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_0_6.IGuestProcessOutputEvent>(),e=>{var hr=e.Handle(out var v);return(hr,v);},e=>{var hr=e.Processed(out var v);return(hr,v);},e=>{var hr=e.Data(out var v);return(hr,v);});

    private static VirtualBoxGuestProcessEvent ReadGuestProcessEventPayloadV7_1_8(ComObjectLease<VirtualBox.Interop.V7_1_8.IEvent> eventLease,int eventType) =>
        ReadGuestProcessEventPayload<VirtualBox.Interop.V7_1_8.IEvent,VirtualBox.Interop.V7_1_8.IGuestProcessEvent,VirtualBox.Interop.V7_1_8.IGuestProcessRegisteredEvent,VirtualBox.Interop.V7_1_8.IGuestProcessStateChangedEvent,VirtualBox.Interop.V7_1_8.IGuestProcessInputNotifyEvent,VirtualBox.Interop.V7_1_8.IGuestProcessOutputEvent>(eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestProcessEvent>(),e=>{var hr=e.PID(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestProcessRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestProcessStateChangedEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV7_1_8,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestProcessInputNotifyEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Handle(out var v);return(hr,v);},e=>{var hr=e.Processed(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_1_8.IGuestProcessOutputEvent>(),e=>{var hr=e.Handle(out var v);return(hr,v);},e=>{var hr=e.Processed(out var v);return(hr,v);},e=>{var hr=e.Data(out var v);return(hr,v);});

    private static VirtualBoxGuestProcessEvent ReadGuestProcessEventPayloadV7_2_24(ComObjectLease<VirtualBox.Interop.V7_2_24.IEvent> eventLease,int eventType) =>
        ReadGuestProcessEventPayload<VirtualBox.Interop.V7_2_24.IEvent,VirtualBox.Interop.V7_2_24.IGuestProcessEvent,VirtualBox.Interop.V7_2_24.IGuestProcessRegisteredEvent,VirtualBox.Interop.V7_2_24.IGuestProcessStateChangedEvent,VirtualBox.Interop.V7_2_24.IGuestProcessInputNotifyEvent,VirtualBox.Interop.V7_2_24.IGuestProcessOutputEvent>(eventLease,eventType,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestProcessEvent>(),e=>{var hr=e.PID(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestProcessRegisteredEvent>(),e=>{var hr=e.Registered(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestProcessStateChangedEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Error(out var v);return(hr,v);},ReadGuestErrorInfoV7_2_24,
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestProcessInputNotifyEvent>(),e=>{var hr=e.Status(out var v);return(hr,(int)v);},e=>{var hr=e.Handle(out var v);return(hr,v);},e=>{var hr=e.Processed(out var v);return(hr,v);},
            lease=>lease.QueryInterface<VirtualBox.Interop.V7_2_24.IGuestProcessOutputEvent>(),e=>{var hr=e.Handle(out var v);return(hr,v);},e=>{var hr=e.Processed(out var v);return(hr,v);},e=>{var hr=e.Data(out var v);return(hr,v);});

    private static byte[] ReadGuestProcessOutput<TProcess>(TProcess process,
        Func<TProcess,uint,uint,uint,(int Result,IntPtr Data)> read,
        VirtualBoxGuestProcessStreamHandle stream,uint bytesToRead,uint timeoutMilliseconds) where TProcess:class
    {
        var result=read(process,(uint)stream,bytesToRead,timeoutMilliseconds);
        using var data=ComSafeArrayHandle.FromOwned(result.Data);
        HResult.ThrowIfFailed(result.Result,"IProcess.Read");
        return ComSafeArrayMarshaller.ReadByteArray(data);
    }

    private static uint WriteGuestProcessInput<TProcess>(TProcess process,
        Func<TProcess,uint,uint,IntPtr,uint,(int Result,uint Written)> write,
        byte[] contents,bool endOfFile,uint timeoutMilliseconds) where TProcess:class
    {
        using var data=ComSafeArrayMarshaller.CreateByteArray(contents);
        var flags=endOfFile ? (uint)VirtualBoxGuestProcessInputOptions.EndOfFile : (uint)VirtualBoxGuestProcessInputOptions.None;
        var result=write(process,(uint)VirtualBoxGuestProcessStreamHandle.StandardInput,flags,data.DangerousGetHandle(),timeoutMilliseconds);
        HResult.ThrowIfFailed(result.Result,"IProcess.Write");
        if (result.Written>(uint)contents.Length) throw new InvalidOperationException("IProcess.Write reported more bytes than were supplied.");
        return result.Written;
    }


    private static long QueryGuestFreeSpace<TGuestSession>(TGuestSession session,string path,
        Func<TGuestSession,IntPtr,(int Result,long FreeSpace)> query)
    {
        using var pathValue=BStrHandle.Allocate(path);
        var result=query(session,pathValue.DangerousGetHandle());
        HResult.ThrowIfFailed(result.Result,"IGuestSession.FsQueryFreeSpace");
        return result.FreeSpace;
    }

    private static long QueryGuestFileSize<TGuestSession>(TGuestSession session,string path,
        Func<TGuestSession,IntPtr,int,(int Result,long Size)> query)
    {
        using var pathValue=BStrHandle.Allocate(path);
        var result=query(session,pathValue.DangerousGetHandle(),1);
        HResult.ThrowIfFailed(result.Result,"IGuestSession.FileQuerySize");
        return result.Size;
    }

    private static void SetGuestCurrentDirectory<TGuestSession>(TGuestSession session,Func<TGuestSession,IntPtr,int> set,string path)
    {
        using var value=BStrHandle.Allocate(path);
        HResult.ThrowIfFailed(set(session,value.DangerousGetHandle()),"IGuestSession.CurrentDirectory");
    }

    private static uint ReadGuestUInt32<TObject>(TObject instance,Func<TObject,(int Result,uint Value)> get,string operation)
    {
        var result=get(instance);
        HResult.ThrowIfFailed(result.Result,operation);
        return result.Value;
    }

    private static void SetGuestEnvironmentChanges<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,int> set,IReadOnlyList<string> changes)
    {
        using var values=ComSafeArrayMarshaller.CreateBstrArray(changes);
        HResult.ThrowIfFailed(set(session,values.DangerousGetHandle()),"IGuestSession.EnvironmentChanges");
    }

    private static IReadOnlyList<string> ReadGuestMountPoints<TGuestSession>(TGuestSession session,
        Func<TGuestSession,(int Result,IntPtr Value)> get) => ReadGuestBstrArray(session,get,"IGuestSession.MountPoints");

    private static IReadOnlyList<string> ReadGuestBstrArray<TObject>(TObject instance,
        Func<TObject,(int Result,IntPtr Value)> get,string operation)
    {
        var result=get(instance);
        using var values=ComSafeArrayHandle.FromOwned(result.Value);
        HResult.ThrowIfFailed(result.Result,operation);
        return Array.AsReadOnly(new List<string>(ComSafeArrayMarshaller.ReadBstrArray(values)).ToArray());
    }

    private static VirtualBoxGuestPathStyle ReadGuestPathStyle<TGuestSession>(TGuestSession session,
        Func<TGuestSession,(int Result,int Value)> get)
    {
        var result=get(session);
        HResult.ThrowIfFailed(result.Result,"IGuestSession.PathStyle");
        return (VirtualBoxGuestPathStyle)result.Value;
    }

    private static void ExecuteGuestEnvironmentSet<TGuestSession>(TGuestSession session,Func<TGuestSession,IntPtr,IntPtr,int> set,string name,string value)
    {
        using var nameValue=BStrHandle.Allocate(name);
        using var dataValue=BStrHandle.Allocate(value);
        HResult.ThrowIfFailed(set(session,nameValue.DangerousGetHandle(),dataValue.DangerousGetHandle()),"IGuestSession.EnvironmentScheduleSet");
    }

    private static void ExecuteGuestEnvironmentUnset<TGuestSession>(TGuestSession session,Func<TGuestSession,IntPtr,int> unset,string name)
    {
        using var nameValue=BStrHandle.Allocate(name);
        HResult.ThrowIfFailed(unset(session,nameValue.DangerousGetHandle()),"IGuestSession.EnvironmentScheduleUnset");
    }

    private static string ExecuteGuestEnvironmentGet<TGuestSession>(TGuestSession session,Func<TGuestSession,IntPtr,(int Result,IntPtr Value)> get,string name)
    {
        using var nameValue=BStrHandle.Allocate(name);
        return ReadGuestBStr(()=>get(session,nameValue.DangerousGetHandle()),"IGuestSession.EnvironmentGetBaseVariable");
    }

    private static bool ExecuteGuestEnvironmentExists<TGuestSession>(TGuestSession session,Func<TGuestSession,IntPtr,(int Result,int Exists)> exists,string name)
    {
        using var nameValue=BStrHandle.Allocate(name);
        var result=exists(session,nameValue.DangerousGetHandle());
        HResult.ThrowIfFailed(result.Result,"IGuestSession.EnvironmentDoesBaseVariableExist");
        return result.Exists!=0;
    }

    private static string ExecuteGuestDirectoryCreateTemp<TGuestSession>(TGuestSession session,
        Func<TGuestSession,IntPtr,uint,IntPtr,int,(int Result,IntPtr Value)> create,
        string templateName,uint mode,string path,bool secure)
    {
        using var templateValue=BStrHandle.Allocate(templateName);
        using var pathValue=BStrHandle.Allocate(path);
        return ReadGuestBStr(()=>create(session,templateValue.DangerousGetHandle(),mode,pathValue.DangerousGetHandle(),secure?1:0),"IGuestSession.DirectoryCreateTemp");
    }

    private static bool QueryGuestPath<TGuestSession>(TGuestSession session,string path,
        Func<TGuestSession,IntPtr,int,(int Result,int Exists)> query,string operation,bool followSymlinks = true)
    {
        using var pathValue=BStrHandle.Allocate(path);
        var result=query(session,pathValue.DangerousGetHandle(),followSymlinks ? 1 : 0);
        HResult.ThrowIfFailed(result.Result,operation);
        return result.Exists!=0;
    }

    private static VirtualBoxGuestSessionInformation ReadGuestSessionInformation<TGuestSession>(TGuestSession session,
        Func<TGuestSession,(int Result,IntPtr Value)> getUser,Func<TGuestSession,(int Result,IntPtr Value)> getDomain,
        Func<TGuestSession,(int Result,IntPtr Value)> getName,Func<TGuestSession,(int Result,uint Value)> getTimeout,
        Func<TGuestSession,(int Result,string Value)> getStatus)
    {
        var user=getUser(session);using var userValue=BStrHandle.FromOwned(user.Value);HResult.ThrowIfFailed(user.Result,"IGuestSession.User");
        var domain=getDomain(session);using var domainValue=BStrHandle.FromOwned(domain.Value);HResult.ThrowIfFailed(domain.Result,"IGuestSession.Domain");
        var name=getName(session);using var nameValue=BStrHandle.FromOwned(name.Value);HResult.ThrowIfFailed(name.Result,"IGuestSession.Name");
        var timeout=getTimeout(session);HResult.ThrowIfFailed(timeout.Result,"IGuestSession.Timeout");
        var status=getStatus(session);HResult.ThrowIfFailed(status.Result,"IGuestSession.Status");
        return new VirtualBoxGuestSessionInformation(userValue.ToManagedString(),domainValue.ToManagedString(),nameValue.ToManagedString(),timeout.Value,status.Value);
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
