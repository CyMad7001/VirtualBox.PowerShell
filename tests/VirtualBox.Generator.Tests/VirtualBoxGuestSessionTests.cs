using System;
using System.Collections.Generic;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxGuestSessionTests
{
    [Fact]
    public void GuestSessionInformationIsImmutable()
    {
        var value=new VirtualBoxGuestSessionInformation("builder","EXAMPLE","PowerShell",60000,"Started");
        Assert.Equal("builder",value.User);Assert.Equal("EXAMPLE",value.Domain);Assert.Equal("PowerShell",value.Name);Assert.Equal((uint)60000,value.Timeout);Assert.Equal("Started",value.Status);
        Assert.All(typeof(VirtualBoxGuestSessionInformation).GetProperties(),p=>Assert.False(p.CanWrite));
    }

    [Fact]
    public void AllReleaseContractsExposeGuestSessionCreationAndStatus()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IGuest),typeof(VirtualBox.Interop.V6_1_4.IGuestSession),typeof(VirtualBox.Interop.V6_1_4.GuestSessionStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IGuest),typeof(VirtualBox.Interop.V7_0_6.IGuestSession),typeof(VirtualBox.Interop.V7_0_6.GuestSessionStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IGuest),typeof(VirtualBox.Interop.V7_1_8.IGuestSession),typeof(VirtualBox.Interop.V7_1_8.GuestSessionStatus));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IGuest),typeof(VirtualBox.Interop.V7_2_24.IGuestSession),typeof(VirtualBox.Interop.V7_2_24.GuestSessionStatus));
    }
    private static void AssertRelease(Type guest,Type session,Type status)
    {
        var create=guest.GetMethod("CreateSession",new[]{typeof(IntPtr),typeof(IntPtr),typeof(IntPtr),typeof(IntPtr),typeof(IntPtr).MakeByRefType()});
        Assert.NotNull(create);Assert.Equal(typeof(int),create!.ReturnType);
        var close=session.GetMethod("Close",Type.EmptyTypes);Assert.NotNull(close);Assert.Equal(typeof(int),close!.ReturnType);
        AssertOut(session,"User",typeof(IntPtr));AssertOut(session,"Domain",typeof(IntPtr));AssertOut(session,"Name",typeof(IntPtr));
        AssertOut(session,"Timeout",typeof(uint));AssertOut(session,"Status",status);
    }
    private static void AssertOut(Type type,string name,Type valueType)
    {var method=type.GetMethod(name,new[]{valueType.MakeByRefType()});Assert.NotNull(method);Assert.Equal(typeof(int),method!.ReturnType);}

    [Fact]
    public void MachineSessionExposesGuestSessionCreation()
    {var method=typeof(VirtualBoxMachineSession).GetMethod(nameof(VirtualBoxMachineSession.CreateGuestSession));Assert.NotNull(method);Assert.Equal(typeof(VirtualBoxGuestSession),method!.ReturnType);Assert.Equal(4,method.GetParameters().Length);}

    [Fact]
    public void GuestSessionDisposalClosesAndReleasesExactlyOnce()
    {
        var events=new List<string>();var lease=new DisposableProbe();
        var child=new VirtualBoxGuestSession(lease,()=>events.Add("close"),()=>new VirtualBoxGuestSessionInformation("u","d","n",1,"Started"));
        child.Dispose();child.Dispose();Assert.Equal(new[]{"close"},events);Assert.Equal(1,lease.DisposeCount);
        Assert.Throws<ObjectDisposedException>(()=>child.GetInformation());
    }

    [Fact]
    public void MachineSessionClosesChildGuestSessionsBeforeUnlocking()
    {
        var events=new List<string>();var parentLease=new DisposableProbe();var childLease=new DisposableProbe();
        var child=new VirtualBoxGuestSession(childLease,()=>events.Add("guest-close"),()=>new VirtualBoxGuestSessionInformation("u","d","n",1,"Started"));
        var parent=new VirtualBoxMachineSession(new IDisposable[]{parentLease},()=>events.Add("machine-unlock"),
            ()=>new VirtualBoxGuestInformation("os","v",1,"Userland"),(_,_,_,_)=>child);
        parent.CreateGuestSession("user","secret","domain","name");
        parent.Dispose();parent.Dispose();
        Assert.Equal(new[]{"guest-close","machine-unlock"},events);Assert.Equal(1,childLease.DisposeCount);Assert.Equal(1,parentLease.DisposeCount);
    }

    [Fact]
    public void GuestSessionCreationRejectsMissingIdentityBeforeCallingFactory()
    {
        var called=false;var parent=new VirtualBoxMachineSession(new IDisposable[]{new DisposableProbe()},()=>{},
            ()=>new VirtualBoxGuestInformation("os","v",1,"Userland"),(_,_,_,_)=>{called=true;throw new InvalidOperationException();});
        Assert.Throws<ArgumentException>(()=>parent.CreateGuestSession(" ","p","d","n"));Assert.False(called);parent.Dispose();
    }

    [Fact]
    public void GuestFreeSpaceQueryIsNotSupportedWhenNoReleaseCapabilityExists()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<NotSupportedException>(() => session.GetFreeSpace("/tmp"));
        session.Dispose();
    }

    private sealed class DisposableProbe:IDisposable{public int DisposeCount{get;private set;}public void Dispose()=>DisposeCount++;}
    [Fact]
    public void AllSupportedReleaseContractsExposeGuestFileAndDirectoryExists()
    {
        AssertFilesystem(typeof(VirtualBox.Interop.V6_1_4.IGuestSession));
        AssertFilesystem(typeof(VirtualBox.Interop.V7_0_6.IGuestSession));
        AssertFilesystem(typeof(VirtualBox.Interop.V7_1_8.IGuestSession));
        AssertFilesystem(typeof(VirtualBox.Interop.V7_2_24.IGuestSession));
    }

    private static void AssertFilesystem(Type session)
    {
        AssertPathExists(session, "FileExists");
        AssertPathExists(session, "DirectoryExists");
        var size = session.GetMethod("FileQuerySize", new[] { typeof(IntPtr), typeof(int), typeof(long).MakeByRefType() });
        Assert.NotNull(size);
        Assert.Equal(typeof(int), size!.ReturnType);
        Assert.Null(typeof(VirtualBox.Interop.V6_1_4.IGuestSession).GetMethod("FsQueryFreeSpace"));
        foreach (var release in new[] { typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IGuestSession) })
        {
            var freeSpace = release.GetMethod("FsQueryFreeSpace", new[] { typeof(IntPtr), typeof(long).MakeByRefType() });
            Assert.NotNull(freeSpace);
            Assert.Equal(typeof(int), freeSpace!.ReturnType);
        }
    }

    private static void AssertPathExists(Type session, string name)
    {
        var method = session.GetMethod(name, new[] { typeof(IntPtr), typeof(int), typeof(int).MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    [Fact]
    public void GuestSessionExposesFilesystemQueriesAndValidatesPaths()
    {
        Assert.Equal(typeof(bool), typeof(VirtualBoxGuestSession).GetMethod(nameof(VirtualBoxGuestSession.FileExists))!.ReturnType);
        Assert.Equal(typeof(bool), typeof(VirtualBoxGuestSession).GetMethod(nameof(VirtualBoxGuestSession.DirectoryExists))!.ReturnType);
        var lease = new DisposableProbe();
        var session = new VirtualBoxGuestSession(lease, () => { }, () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"), _ => true, _ => false, _ => 4096, _ => 8192);
        Assert.True(session.FileExists("/tmp/test"));
        Assert.False(session.DirectoryExists("/tmp/test"));
        Assert.Equal(4096L, session.GetFileSize("/tmp/test"));
        Assert.Equal(8192L, session.GetFreeSpace("/tmp"));
        Assert.Throws<ArgumentException>(() => session.FileExists(" "));
        Assert.Throws<ArgumentException>(() => session.DirectoryExists(" "));
        Assert.Throws<ArgumentException>(() => session.GetFileSize(" "));
        Assert.Throws<ArgumentException>(() => session.GetFreeSpace(" "));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.FileExists("/tmp/test"));
        Assert.Throws<ObjectDisposedException>(() => session.GetFileSize("/tmp/test"));
        Assert.Throws<ObjectDisposedException>(() => session.GetFreeSpace("/tmp"));
    }

}
