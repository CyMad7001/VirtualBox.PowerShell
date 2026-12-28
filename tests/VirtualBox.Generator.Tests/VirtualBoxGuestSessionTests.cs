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
        var session = new VirtualBoxGuestSession(lease, () => { }, () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"), _ => true, _ => false, _ => 4096);
        Assert.True(session.FileExists("/tmp/test"));
        Assert.False(session.DirectoryExists("/tmp/test"));
        Assert.Equal(4096L, session.GetFileSize("/tmp/test"));
        Assert.Throws<ArgumentException>(() => session.FileExists(" "));
        Assert.Throws<ArgumentException>(() => session.DirectoryExists(" "));
        Assert.Throws<ArgumentException>(() => session.GetFileSize(" "));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.FileExists("/tmp/test"));
        Assert.Throws<ObjectDisposedException>(() => session.GetFileSize("/tmp/test"));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGuestFileCopy()
    {
        AssertFileCopy(typeof(VirtualBox.Interop.V6_1_4.IGuestSession));
        AssertFileCopy(typeof(VirtualBox.Interop.V7_0_6.IGuestSession));
        AssertFileCopy(typeof(VirtualBox.Interop.V7_1_8.IGuestSession));
        AssertFileCopy(typeof(VirtualBox.Interop.V7_2_24.IGuestSession));
        AssertProgress(typeof(VirtualBox.Interop.V6_1_4.IProgress));
        AssertProgress(typeof(VirtualBox.Interop.V7_0_6.IProgress));
        AssertProgress(typeof(VirtualBox.Interop.V7_1_8.IProgress));
        AssertProgress(typeof(VirtualBox.Interop.V7_2_24.IProgress));
    }

    private static void AssertProgress(Type progress)
    {
        Assert.Equal(new Guid("d7b98d2b-30e8-447e-99cb-e31becae6ae4"), progress.GUID);
        var wait = progress.GetMethod("WaitForCompletion", new[] { typeof(int) });
        Assert.NotNull(wait);
        Assert.Equal(typeof(int), wait!.ReturnType);
        foreach (var name in new[] { "Completed", "ResultCode" })
        {
            var method = progress.GetMethod(name, new[] { typeof(int).MakeByRefType() });
            Assert.NotNull(method);
            Assert.Equal(typeof(int), method!.ReturnType);
        }
    }

    private static void AssertFileCopy(Type session)
    {
        foreach (var name in new[] { "FileCopyFromGuest", "FileCopyToGuest" })
        {
            var method = session.GetMethod(name, new[] { typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType() });
            Assert.NotNull(method);
            Assert.Equal(typeof(int), method!.ReturnType);
        }
    }

    [Fact]
    public void GuestSessionCopiesFilesUsingConfiguredCallbacks()
    {
        string? guestSource = null, hostDestination = null, hostSource = null, guestDestination = null;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            copyFileFromGuest: (guest, host) => { guestSource = guest; hostDestination = host; },
            copyFileToGuest: (host, guest) => { hostSource = host; guestDestination = guest; });

        session.CopyFileFromGuest("/var/log/app.log", "C:\\Temp\\app.log");
        session.CopyFileToGuest("C:\\Temp\\input.txt", "/tmp/input.txt");

        Assert.Equal("/var/log/app.log", guestSource);
        Assert.Equal("C:\\Temp\\app.log", hostDestination);
        Assert.Equal("C:\\Temp\\input.txt", hostSource);
        Assert.Equal("/tmp/input.txt", guestDestination);
        session.Dispose();
    }

    [Fact]
    public void GuestSessionCopyMethodsValidatePathsAndRequireConfiguredCallbacks()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.CopyFileFromGuest(" ", "/tmp/file"));
        Assert.Throws<ArgumentException>(() => session.CopyFileFromGuest("/tmp/file", " "));
        Assert.Throws<ArgumentException>(() => session.CopyFileToGuest(" ", "/tmp/file"));
        Assert.Throws<ArgumentException>(() => session.CopyFileToGuest("/tmp/file", " "));
        Assert.Throws<NotSupportedException>(() => session.CopyFileFromGuest("/tmp/file", "C:\\Temp\\file"));
        Assert.Throws<NotSupportedException>(() => session.CopyFileToGuest("C:\\Temp\\file", "/tmp/file"));
        session.Dispose();
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGuestDirectoryMutation()
    {
        AssertDirectoryMutation(typeof(VirtualBox.Interop.V6_1_4.IGuestSession));
        AssertDirectoryMutation(typeof(VirtualBox.Interop.V7_0_6.IGuestSession));
        AssertDirectoryMutation(typeof(VirtualBox.Interop.V7_1_8.IGuestSession));
        AssertDirectoryMutation(typeof(VirtualBox.Interop.V7_2_24.IGuestSession));
    }

    private static void AssertDirectoryMutation(Type session)
    {
        AssertComMethod(session, "DirectoryCreate", typeof(IntPtr), typeof(uint), typeof(IntPtr));
        AssertComMethod(session, "DirectoryRemove", typeof(IntPtr));
        AssertComMethod(session, "DirectoryRemoveRecursive", typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertComMethod(session, "FsObjRemove", typeof(IntPtr));
    }

    private static void AssertComMethod(Type declaringType, string name, params Type[] parameters)
    {
        var method = declaringType.GetMethod(name, parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    [Fact]
    public void GuestSessionCreatesAndRemovesDirectoriesAndFilesystemObjects()
    {
        string? created = null, removedDirectory = null, removedRecursive = null, removedObject = null;
        uint createdMode = 0;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            createDirectory: (path, mode) => { created = path; createdMode = mode; },
            removeDirectory: path => removedDirectory = path,
            removeDirectoryRecursive: path => removedRecursive = path,
            removeFileSystemObject: path => removedObject = path);

        session.CreateDirectory("/tmp/new");
        Assert.Equal("/tmp/new", created);
        Assert.Equal(511u, createdMode);
        session.CreateDirectory("/tmp/private", 448);
        Assert.Equal(448u, createdMode);
        session.RemoveDirectory("/tmp/empty");
        session.RemoveDirectoryRecursive("/tmp/tree");
        session.RemoveFileSystemObject("/tmp/file");
        Assert.Equal("/tmp/empty", removedDirectory);
        Assert.Equal("/tmp/tree", removedRecursive);
        Assert.Equal("/tmp/file", removedObject);
        session.Dispose();
    }

    [Fact]
    public void GuestSessionDirectoryMutationsValidatePathsAndRequireCapabilities()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.CreateDirectory(" "));
        Assert.Throws<ArgumentException>(() => session.RemoveDirectory(" "));
        Assert.Throws<ArgumentException>(() => session.RemoveDirectoryRecursive(" "));
        Assert.Throws<ArgumentException>(() => session.RemoveFileSystemObject(" "));
        Assert.Throws<NotSupportedException>(() => session.CreateDirectory("/tmp/new"));
        Assert.Throws<NotSupportedException>(() => session.RemoveDirectory("/tmp/empty"));
        Assert.Throws<NotSupportedException>(() => session.RemoveDirectoryRecursive("/tmp/tree"));
        Assert.Throws<NotSupportedException>(() => session.RemoveFileSystemObject("/tmp/file"));
        session.Dispose();
    }

}
