using System;
using System.Linq;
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
    public void AllSupportedReleaseContractsExposeGuestSessionProcessCollection()
    {
        AssertProcessCollection(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IProcess));
        AssertProcessCollection(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IProcess));
        AssertProcessCollection(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IProcess));
        AssertProcessCollection(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IProcess));
    }

    private static void AssertProcessCollection(Type session, Type process)
    {
        var processes = session.GetMethod("Processes", new[] { typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(processes);
        Assert.Equal(typeof(int), processes!.ReturnType);
        var processId = process.GetMethod("PID", new[] { typeof(uint).MakeByRefType() });
        Assert.NotNull(processId);
        Assert.Equal(typeof(int), processId!.ReturnType);
    }

    [Fact]
    public void GetProcessIdsReturnsImmutableSnapshotFromConfiguredAdapter()
    {
        var values = new List<uint> { 17, 23 };
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            getProcessIds: () => values);

        var snapshot = session.GetProcessIds();
        values.Add(42);

        Assert.Equal(new uint[] { 17, 23 }, snapshot);
        Assert.Throws<NotSupportedException>(() => ((IList<uint>)snapshot).Add(99));
        Assert.Empty(session.Processes);
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.GetProcessIds());
    }

    [Fact]
    public void GetProcessIdsRequiresConfiguredAdapterAndRejectsInvalidSnapshots()
    {
        var unsupported = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<NotSupportedException>(() => unsupported.GetProcessIds());
        unsupported.Dispose();

        var zero = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            getProcessIds: () => new uint[] { 0 });
        Assert.Throws<InvalidOperationException>(() => zero.GetProcessIds());
        zero.Dispose();

        var duplicate = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            getProcessIds: () => new uint[] { 17, 17 });
        Assert.Throws<InvalidOperationException>(() => duplicate.GetProcessIds());
        duplicate.Dispose();
    }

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
        var method = declaringType.GetMethods().FirstOrDefault(candidate => candidate.Name == name);
        Assert.True(method is not null, $"{declaringType.FullName} does not expose {name}.");
        var actualParameters = method!.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
        Assert.Equal(parameters, actualParameters);
        Assert.Equal(typeof(int), method.ReturnType);
    }

    [Fact]
    public void GuestSessionCreatesAndRemovesDirectoriesAndFilesystemObjects()
    {
        string? created = null, removedDirectory = null, removedRecursive = null, removedObject = null;
        uint createdMode = 0; bool? createParents = null;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            createDirectory: (path, mode, parents) => { created = path; createdMode = mode; createParents = parents; },
            removeDirectory: path => removedDirectory = path,
            removeDirectoryRecursive: path => removedRecursive = path,
            removeFileSystemObject: path => removedObject = path);

        session.CreateDirectory("/tmp/new");
        Assert.Equal("/tmp/new", created);
        Assert.Equal(511u, createdMode); Assert.Equal(false, createParents);
        session.CreateDirectory("/tmp/private", 448, createParents: true);
        Assert.Equal(true, createParents);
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
    public void GuestSessionCopyOperationsForwardPathsAndOptions()
    {
        string? fileSource = null; string? fileDestination = null;
        VirtualBoxGuestFileCopyOptions fileOptions = VirtualBoxGuestFileCopyOptions.None;
        string? directorySource = null; string? directoryDestination = null;
        VirtualBoxGuestDirectoryCopyOptions directoryOptions = VirtualBoxGuestDirectoryCopyOptions.None;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            copyFile: (source, destination, options) =>
            { fileSource = source; fileDestination = destination; fileOptions = options; },
            copyDirectory: (source, destination, options) =>
            { directorySource = source; directoryDestination = destination; directoryOptions = options; });

        var fileFlags = VirtualBoxGuestFileCopyOptions.NoReplace | VirtualBoxGuestFileCopyOptions.Update;
        var directoryFlags = VirtualBoxGuestDirectoryCopyOptions.CopyIntoExisting |
            VirtualBoxGuestDirectoryCopyOptions.Recursive | VirtualBoxGuestDirectoryCopyOptions.FollowLinks;
        session.CopyFile("/tmp/source.txt", "/tmp/destination.txt", fileFlags);
        session.CopyDirectory("/tmp/source-tree", "/tmp/destination-tree", directoryFlags);

        Assert.Equal("/tmp/source.txt", fileSource);
        Assert.Equal("/tmp/destination.txt", fileDestination);
        Assert.Equal(fileFlags, fileOptions);
        Assert.Equal("/tmp/source-tree", directorySource);
        Assert.Equal("/tmp/destination-tree", directoryDestination);
        Assert.Equal(directoryFlags, directoryOptions);
        session.Dispose();
    }

    [Fact]
    public void GuestSessionCopyOperationsValidatePathsOptionsAndCapabilities()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.CopyFile(" ", "/tmp/destination"));
        Assert.Throws<ArgumentException>(() => session.CopyFile("/tmp/source", " "));
        Assert.Throws<ArgumentException>(() => session.CopyDirectory(" ", "/tmp/destination"));
        Assert.Throws<ArgumentException>(() => session.CopyDirectory("/tmp/source", " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.CopyFile("/tmp/source", "/tmp/destination", (VirtualBoxGuestFileCopyOptions)8));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.CopyDirectory("/tmp/source", "/tmp/destination", (VirtualBoxGuestDirectoryCopyOptions)8));
        Assert.Throws<NotSupportedException>(() => session.CopyFile("/tmp/source", "/tmp/destination"));
        Assert.Throws<NotSupportedException>(() => session.CopyDirectory("/tmp/source", "/tmp/destination"));
        session.Dispose();
    }

    [Fact]
    public void GuestSessionDirectoryTransferOperationsForwardPathsAndOptions()
    {
        string? guestSource = null, hostDestination = null, hostSource = null, guestDestination = null;
        VirtualBoxGuestDirectoryCopyOptions fromOptions = VirtualBoxGuestDirectoryCopyOptions.None;
        VirtualBoxGuestDirectoryCopyOptions toOptions = VirtualBoxGuestDirectoryCopyOptions.None;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            copyDirectoryFromGuest: (guest, host, options) => { guestSource = guest; hostDestination = host; fromOptions = options; },
            copyDirectoryToGuest: (host, guest, options) => { hostSource = host; guestDestination = guest; toOptions = options; });
        var options = VirtualBoxGuestDirectoryCopyOptions.CopyIntoExisting | VirtualBoxGuestDirectoryCopyOptions.Recursive;
        session.CopyDirectoryFromGuest("/var/log/tree", "C:\\Temp\\tree", options);
        session.CopyDirectoryToGuest("C:\\Temp\\input", "/tmp/input", options);
        Assert.Equal("/var/log/tree", guestSource);
        Assert.Equal("C:\\Temp\\tree", hostDestination);
        Assert.Equal("C:\\Temp\\input", hostSource);
        Assert.Equal("/tmp/input", guestDestination);
        Assert.Equal(options, fromOptions);
        Assert.Equal(options, toOptions);
        session.Dispose();
    }

    [Fact]
    public void GuestSessionDirectoryTransferValidatesPathsOptionsAndCapabilities()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.CopyDirectoryFromGuest(" ", "C:\\Temp"));
        Assert.Throws<ArgumentException>(() => session.CopyDirectoryFromGuest("/tmp", " "));
        Assert.Throws<ArgumentException>(() => session.CopyDirectoryToGuest(" ", "/tmp"));
        Assert.Throws<ArgumentException>(() => session.CopyDirectoryToGuest("C:\\Temp", " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.CopyDirectoryFromGuest("/tmp", "C:\\Temp", (VirtualBoxGuestDirectoryCopyOptions)8));
        Assert.Throws<NotSupportedException>(() => session.CopyDirectoryFromGuest("/tmp", "C:\\Temp"));
        Assert.Throws<NotSupportedException>(() => session.CopyDirectoryToGuest("C:\\Temp", "/tmp"));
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

    [Fact]
    public void AllSupportedReleaseContractsExposeGuestFilesystemObjectInformation()
    {
        AssertFileInformation(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IFsObjInfo));
        AssertFileInformation(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IFsObjInfo));
        AssertFileInformation(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IFsObjInfo));
        AssertFileInformation(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IFsObjInfo));
    }

    private static void AssertFileInformation(Type guestSession, Type info)
    {
        var query = guestSession.GetMethod("FsObjQueryInfo", new[] { typeof(IntPtr), typeof(int), typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(query);
        Assert.Equal(typeof(int), query!.ReturnType);
        Assert.Equal(new Guid("081fc833-c6fa-430e-6020-6a505d086387"), info.GUID);
        AssertInfoGetter(info, "Name", typeof(IntPtr));
        var fsObjType = info.Assembly.GetType(info.Namespace + ".FsObjType")!;
        AssertInfoGetter(info, "Type", fsObjType);
        var expectedTypes = new[] { "Unknown", "Fifo", "DevChar", "Directory", "DevBlock", "File", "Symlink", "Socket", "WhiteOut" };
        var managedTypes = new[] { "Unknown", "Fifo", "CharacterDevice", "Directory", "BlockDevice", "File", "SymbolicLink", "Socket", "WhiteOut" };
        for (var index = 0; index < expectedTypes.Length; index++)
        {
            Assert.Equal(index + 1, Convert.ToInt32(Enum.Parse(fsObjType, expectedTypes[index])));
            Assert.Equal(index + 1, Convert.ToInt32(Enum.Parse(typeof(VirtualBoxGuestFileSystemObjectType), managedTypes[index])));
        }
        AssertInfoGetter(info, "FileAttributes", typeof(IntPtr));
        foreach (var name in new[] { "ObjectSize", "AllocatedSize", "AccessTime", "BirthTime", "ChangeTime", "ModificationTime", "NodeId" }) AssertInfoGetter(info, name, typeof(long));
        foreach (var name in new[] { "UID", "GID" }) AssertInfoGetter(info, name, typeof(int));
        foreach (var name in new[] { "UserName", "GroupName" }) AssertInfoGetter(info, name, typeof(IntPtr));
        foreach (var name in new[] { "NodeIdDevice", "HardLinks", "DeviceNumber", "GenerationId", "UserFlags" }) AssertInfoGetter(info, name, typeof(uint));
    }

    private static void AssertInfoGetter(Type info, string name, Type valueType)
    {
        var method = info.GetMethod(name, new[] { valueType.MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    [Fact]
    public void GuestFileInformationDtoIsImmutableAndPreservesMetadata()
    {
        var info = new VirtualBoxGuestFileInformation("sample.txt", VirtualBoxGuestFileSystemObjectType.File,
            "ReadOnly", 123, 128, 1, 2, 3, 4, 1000, "guest", 100, "users", 42, 7, 1, 8, 9, 10);
        Assert.Equal("sample.txt", info.Name);
        Assert.Equal(VirtualBoxGuestFileSystemObjectType.File, info.Type);
        Assert.Equal(123L, info.ObjectSize);
        Assert.Equal(128L, info.AllocatedSize);
        Assert.Equal(1000, info.UserId);
        Assert.Equal("guest", info.UserName);
        Assert.Equal(100, info.GroupId);
        Assert.Equal("users", info.GroupName);
        Assert.Equal(42L, info.NodeId);
        Assert.Null(typeof(VirtualBoxGuestFileInformation).GetProperty(nameof(VirtualBoxGuestFileInformation.Name))!.SetMethod);
    }

    [Fact]
    public void GuestSessionGetsFilesystemInformationWithRequestedSymlinkBehavior()
    {
        var expected = new VirtualBoxGuestFileInformation("file.txt", VirtualBoxGuestFileSystemObjectType.File,
            "", 64, 64, 10, 11, 12, 13, 1000, "user", 100, "group", 21, 2, 1, 3, 4, 5);
        string? capturedPath = null;
        bool capturedFollow = true;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            getFileInformation: (path, follow) => { capturedPath = path; capturedFollow = follow; return expected; });
        Assert.Same(expected, session.GetFileInformation("/tmp/file.txt", followSymlinks: false));
        Assert.Equal("/tmp/file.txt", capturedPath);
        Assert.False(capturedFollow);
        Assert.Same(expected, session.GetFileInformation("/tmp/file.txt"));
        Assert.True(capturedFollow);
        session.Dispose();
    }

    [Fact]
    public void GuestSessionFileInformationValidatesPathAndCapability()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.GetFileInformation(" "));
        Assert.Throws<NotSupportedException>(() => session.GetFileInformation("/tmp/file"));
        session.Dispose();
    }


    [Fact]
    public void GuestSessionFileSystemInformationReturnsSnapshotAndValidatesLifetime()
    {
        string? capturedPath = null;
        var expected = new VirtualBoxGuestFileSystemInformation(1024, 4096, 512, 512, 123,
            isRemote: false, isCaseSensitive: true, isReadOnly: false, isCompressed: false,
            supportsFileCompression: true, maxComponent: 255, fileSystemType: "ext4", label: "rootfs", mountPoint: "/");
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            getFileSystemInformation: path => { capturedPath = path; return expected; });

        Assert.Same(expected, session.GetFileSystemInformation("/var/log"));
        Assert.Equal("/var/log", capturedPath);
        Assert.Equal(1024L, expected.FreeSize);
        Assert.Equal(4096L, expected.TotalSize);
        Assert.Equal(512u, expected.BlockSize);
        Assert.Equal(512u, expected.SectorSize);
        Assert.Equal(123u, expected.SerialNumber);
        Assert.False(expected.IsRemote);
        Assert.True(expected.IsCaseSensitive);
        Assert.False(expected.IsReadOnly);
        Assert.False(expected.IsCompressed);
        Assert.True(expected.SupportsFileCompression);
        Assert.Equal(255u, expected.MaxComponent);
        Assert.Equal("ext4", expected.FileSystemType);
        Assert.Equal("rootfs", expected.Label);
        Assert.Equal("/", expected.MountPoint);

        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.GetFileSystemInformation("/var/log"));
    }

    [Fact]
    public void GuestSessionFileSystemInformationValidatesPathAndCapability()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.GetFileSystemInformation(" "));
        Assert.Throws<NotSupportedException>(() => session.GetFileSystemInformation("/"));
        session.Dispose();
    }

    [Fact]
    public void GuestSessionFileSystemInformationPropagatesQueryFailures()
    {
        var expected = new System.Runtime.InteropServices.COMException("Guest filesystem query failed.", unchecked((int)0x80004005));
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            getFileSystemInformation: _ => throw expected);
        Assert.Same(expected, Assert.Throws<System.Runtime.InteropServices.COMException>(() => session.GetFileSystemInformation("/")));
        session.Dispose();
    }

    [Fact]
    public void FsQueryInfoIsVersionGatedAndUsesTheInheritedFilesystemInfoContract()
    {
        Assert.Null(typeof(VirtualBox.Interop.V6_1_4.IGuestSession).GetMethod("FsQueryInfo"));
        AssertGuestFileSystemInformation(typeof(VirtualBox.Interop.V7_0_6.IGuestSession),
            typeof(VirtualBox.Interop.V7_0_6.IGuestFsInfo), typeof(VirtualBox.Interop.V7_0_6.IFsInfo));
        AssertGuestFileSystemInformation(typeof(VirtualBox.Interop.V7_1_8.IGuestSession),
            typeof(VirtualBox.Interop.V7_1_8.IGuestFsInfo), typeof(VirtualBox.Interop.V7_1_8.IFsInfo));
        AssertGuestFileSystemInformation(typeof(VirtualBox.Interop.V7_2_24.IGuestSession),
            typeof(VirtualBox.Interop.V7_2_24.IGuestFsInfo), typeof(VirtualBox.Interop.V7_2_24.IFsInfo));
    }

    private static void AssertGuestFileSystemInformation(Type session, Type guestFsInfo, Type fsInfo)
    {
        AssertComMethod(session, "FsQueryInfo", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        Assert.True(guestFsInfo.GetInterfaces().Contains(fsInfo));
        AssertComMethod(fsInfo, "FreeSize", typeof(long).MakeByRefType());
        AssertComMethod(fsInfo, "TotalSize", typeof(long).MakeByRefType());
        AssertComMethod(fsInfo, "BlockSize", typeof(uint).MakeByRefType());
        AssertComMethod(fsInfo, "SectorSize", typeof(uint).MakeByRefType());
        AssertComMethod(fsInfo, "SerialNumber", typeof(uint).MakeByRefType());
        AssertComMethod(fsInfo, "IsRemote", typeof(int).MakeByRefType());
        AssertComMethod(fsInfo, "IsCaseSensitive", typeof(int).MakeByRefType());
        AssertComMethod(fsInfo, "IsReadOnly", typeof(int).MakeByRefType());
        AssertComMethod(fsInfo, "IsCompressed", typeof(int).MakeByRefType());
        AssertComMethod(fsInfo, "SupportsFileCompression", typeof(int).MakeByRefType());
        AssertComMethod(fsInfo, "MaxComponent", typeof(uint).MakeByRefType());
        AssertComMethod(fsInfo, "Type", typeof(IntPtr).MakeByRefType());
        AssertComMethod(fsInfo, "Label", typeof(IntPtr).MakeByRefType());
        AssertComMethod(fsInfo, "MountPoint", typeof(IntPtr).MakeByRefType());
    }

    [Fact]
    public void GuestSessionBulkFilesystemOperationsValidateAndForwardArguments()
    {
        string[]? removed = null;
        string[]? moved = null;
        string? moveDestination = null;
        VirtualBoxGuestFileSystemObjectMoveOptions moveOptions = VirtualBoxGuestFileSystemObjectMoveOptions.None;
        string[]? copied = null;
        string? copyDestination = null;
        VirtualBoxGuestFileCopyOptions copyOptions = VirtualBoxGuestFileCopyOptions.None;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            removeFileSystemObjects: paths => removed = paths,
            moveFileSystemObjects: (sources, destination, options) => { moved = sources; moveDestination = destination; moveOptions = options; },
            copyFileSystemObjects: (sources, destination, options) => { copied = sources; copyDestination = destination; copyOptions = options; });

        session.RemoveFileSystemObjects(new[] { "/tmp/a", "/tmp/b" });
        Assert.Equal(new[] { "/tmp/a", "/tmp/b" }, removed);
        session.MoveFileSystemObjects(new[] { "/tmp/a", "/tmp/b" }, "/target",
            VirtualBoxGuestFileSystemObjectMoveOptions.Replace | VirtualBoxGuestFileSystemObjectMoveOptions.FollowLinks);
        Assert.Equal(new[] { "/tmp/a", "/tmp/b" }, moved);
        Assert.Equal("/target", moveDestination);
        Assert.Equal(VirtualBoxGuestFileSystemObjectMoveOptions.Replace | VirtualBoxGuestFileSystemObjectMoveOptions.FollowLinks, moveOptions);
        session.CopyFileSystemObjects(new[] { "/tmp/a" }, "/target",
            VirtualBoxGuestFileCopyOptions.NoReplace | VirtualBoxGuestFileCopyOptions.Update);
        Assert.Equal(new[] { "/tmp/a" }, copied);
        Assert.Equal("/target", copyDestination);
        Assert.Equal(VirtualBoxGuestFileCopyOptions.NoReplace | VirtualBoxGuestFileCopyOptions.Update, copyOptions);

        Assert.Throws<ArgumentException>(() => session.RemoveFileSystemObjects(Array.Empty<string>()));
        Assert.Throws<ArgumentException>(() => session.RemoveFileSystemObjects(new[] { "/tmp/a", " " }));
        Assert.Throws<ArgumentException>(() => session.MoveFileSystemObjects(Array.Empty<string>(), "/target"));
        Assert.Throws<ArgumentException>(() => session.CopyFileSystemObjects(new[] { "/tmp/a" }, " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.MoveFileSystemObjects(new[] { "/tmp/a" }, "/target", (VirtualBoxGuestFileSystemObjectMoveOptions)8));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.CopyFileSystemObjects(new[] { "/tmp/a" }, "/target", (VirtualBoxGuestFileCopyOptions)8));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.RemoveFileSystemObjects(new[] { "/tmp/a" }));
    }

    [Fact]
    public void GuestSessionFileSystemObjectAclValidatesAndForwardsArguments()
    {
        string? capturedPath = null;
        string? capturedAcl = null;
        bool capturedFollow = false;
        uint capturedMode = 0;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            setFileSystemObjectAcl: (path, follow, acl, mode) => { capturedPath = path; capturedFollow = follow; capturedAcl = acl; capturedMode = mode; });

        session.SetFileSystemObjectAcl("/tmp/a", true, "user::rwx", 0x1ff);
        Assert.Equal("/tmp/a", capturedPath);
        Assert.True(capturedFollow);
        Assert.Equal("user::rwx", capturedAcl);
        Assert.Equal(0x1ffu, capturedMode);
        session.SetFileSystemObjectAcl("/tmp/a", false, string.Empty, 0x1a4);
        Assert.Equal(string.Empty, capturedAcl);
        Assert.False(capturedFollow);
        Assert.Throws<ArgumentException>(() => session.SetFileSystemObjectAcl(" ", false, string.Empty, 0));
        Assert.Throws<ArgumentNullException>(() => session.SetFileSystemObjectAcl("/tmp/a", false, null!, 0));
        session.Dispose();
    }

    [Fact]
    public void GuestSessionBulkFilesystemOperationsPropagateServerErrors()
    {
        var expected = new System.Runtime.InteropServices.COMException("Not implemented.", unchecked((int)0x80004001));
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            removeFileSystemObjects: _ => throw expected);
        Assert.Same(expected, Assert.Throws<System.Runtime.InteropServices.COMException>(() => session.RemoveFileSystemObjects(new[] { "/tmp/a" })));
        session.Dispose();
    }

    [Fact]
    public void GuestFileSystemObjectMoveFlagsMapToIndividualComEnumValues()
    {
        Assert.Equal(new[] { 1, 2, 4 }, VirtualBoxMachineSession.BuildGuestFileSystemObjectMoveFlags(
            VirtualBoxGuestFileSystemObjectMoveOptions.Replace |
            VirtualBoxGuestFileSystemObjectMoveOptions.FollowLinks |
            VirtualBoxGuestFileSystemObjectMoveOptions.AllowDirectoryMoves));
        Assert.Empty(VirtualBoxMachineSession.BuildGuestFileSystemObjectMoveFlags(VirtualBoxGuestFileSystemObjectMoveOptions.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => VirtualBoxMachineSession.BuildGuestFileSystemObjectMoveFlags((VirtualBoxGuestFileSystemObjectMoveOptions)8));
    }

    [Fact]
    public void GuestFilesystemArrayAndAclComContractsMatchAllSupportedReleases()
    {
        AssertGuestFilesystemArrayContracts(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.FsObjMoveFlag), typeof(VirtualBox.Interop.V6_1_4.FileCopyFlag));
        AssertGuestFilesystemArrayContracts(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.FsObjMoveFlag), typeof(VirtualBox.Interop.V7_0_6.FileCopyFlag));
        AssertGuestFilesystemArrayContracts(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.FsObjMoveFlag), typeof(VirtualBox.Interop.V7_1_8.FileCopyFlag));
        AssertGuestFilesystemArrayContracts(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.FsObjMoveFlag), typeof(VirtualBox.Interop.V7_2_24.FileCopyFlag));
    }

    private static void AssertGuestFilesystemArrayContracts(Type session, Type moveFlag, Type copyFlag)
    {
        AssertComMethod(session, "FsObjRemoveArray", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertComMethod(session, "FsObjMoveArray", typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertComMethod(session, "FsObjCopyArray", typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertComMethod(session, "FsObjSetACL", typeof(IntPtr), typeof(int), typeof(IntPtr), typeof(uint));
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(moveFlag, "Replace")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(moveFlag, "FollowLinks")));
        Assert.Equal(4, Convert.ToInt32(Enum.Parse(moveFlag, "AllowDirectoryMoves")));
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(copyFlag, "NoReplace")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(copyFlag, "FollowLinks")));
        Assert.Equal(4, Convert.ToInt32(Enum.Parse(copyFlag, "Update")));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGuestDirectoryEnumeration()
    {
        AssertGuestDirectory(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IGuestDirectory), typeof(VirtualBox.Interop.V6_1_4.IDirectory), typeof(VirtualBox.Interop.V6_1_4.IFsObjInfo));
        AssertGuestDirectory(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IGuestDirectory), typeof(VirtualBox.Interop.V7_0_6.IDirectory), typeof(VirtualBox.Interop.V7_0_6.IFsObjInfo));
        AssertGuestDirectory(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IGuestDirectory), typeof(VirtualBox.Interop.V7_1_8.IDirectory), typeof(VirtualBox.Interop.V7_1_8.IFsObjInfo));
        AssertGuestDirectory(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IGuestDirectory), typeof(VirtualBox.Interop.V7_2_24.IDirectory), typeof(VirtualBox.Interop.V7_2_24.IFsObjInfo));
    }

    private static void AssertGuestDirectory(Type session, Type guestDirectory, Type directory, Type fileInfo)
    {
        Assert.True(guestDirectory.GetInterfaces().Contains(directory));
        AssertComMethod(session, "DirectoryOpen", typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertComMethod(directory, "Read", typeof(IntPtr).MakeByRefType());
        AssertComMethod(directory, "Close");
        AssertComMethod(fileInfo, "Name", typeof(IntPtr).MakeByRefType());
        var objectType = fileInfo.GetMethod("Type")!.GetParameters()[0].ParameterType;
        if (objectType.IsByRef) objectType = objectType.GetElementType()!;
        Assert.True(objectType.IsEnum);
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(objectType));
    }

    [Fact]
    public void GuestSessionListsDirectoryEntriesAndAppliesFilter()
    {
        string? actualPath = null, actualFilter = null;
        var expected = new[] {
            new VirtualBoxGuestDirectoryEntry("app.log", VirtualBoxGuestFileSystemObjectType.File),
            new VirtualBoxGuestDirectoryEntry("archive", VirtualBoxGuestFileSystemObjectType.Directory)
        };
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            getDirectoryContents: (path, filter) => { actualPath = path; actualFilter = filter; return expected; });
        var entries = session.GetDirectoryContents("/var/log", "*.log");
        Assert.Equal("/var/log", actualPath); Assert.Equal("*.log", actualFilter); Assert.Equal(2, entries.Count);
        Assert.Equal("app.log", entries[0].Name); Assert.Equal(VirtualBoxGuestFileSystemObjectType.Directory, entries[1].Type);
        Assert.Throws<ArgumentException>(() => session.GetDirectoryContents(" "));
        session.Dispose(); Assert.Throws<ObjectDisposedException>(() => session.GetDirectoryContents("/var/log"));
    }

    [Fact]
    public void GuestDirectoryEnumerationRequiresConfiguredCallback()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<NotSupportedException>(() => session.GetDirectoryContents("/tmp"));
        Assert.Throws<ArgumentNullException>(() => session.GetDirectoryContents("/tmp", null!));
        session.Dispose();
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGuestSymbolicLinksAndRename()
    {
        AssertGuestSymbolicLinks(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.SymlinkType));
        AssertGuestSymbolicLinks(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.SymlinkType));
        AssertGuestSymbolicLinks(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.SymlinkType));
        AssertGuestSymbolicLinks(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.SymlinkType));
    }

    private static void AssertGuestSymbolicLinks(Type session, Type symlinkType)
    {
        AssertComMethod(session, "SymlinkCreate", typeof(IntPtr), typeof(IntPtr), symlinkType);
        AssertComMethod(session, "SymlinkExists", typeof(IntPtr), typeof(int).MakeByRefType());
        AssertComMethod(session, "SymlinkRead", typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertComMethod(session, "FsObjRename", typeof(IntPtr), typeof(IntPtr), typeof(IntPtr));
        Assert.True(symlinkType.IsEnum);
        Assert.Equal(typeof(int), Enum.GetUnderlyingType(symlinkType));
    }

    [Fact]
    public void GuestSessionCreatesQueriesReadsAndRenamesSymbolicLinks()
    {
        string? linkPath = null, linkTarget = null, readPath = null, renameSource = null, renameDestination = null;
        var linkType = VirtualBoxGuestSymbolicLinkType.Unknown;
        var replace = false;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            createSymbolicLink: (path, target, type) => { linkPath = path; linkTarget = target; linkType = type; },
            symbolicLinkExists: path => path == "/tmp/current",
            readSymbolicLink: path => { readPath = path; return "../releases/current"; },
            renameFileSystemObject: (oldPath, newPath, shouldReplace) => { renameSource = oldPath; renameDestination = newPath; replace = shouldReplace; });

        session.CreateSymbolicLink("/tmp/current", "../releases/current", VirtualBoxGuestSymbolicLinkType.Directory);
        Assert.Equal("/tmp/current", linkPath); Assert.Equal("../releases/current", linkTarget);
        Assert.Equal(VirtualBoxGuestSymbolicLinkType.Directory, linkType);
        Assert.True(session.SymbolicLinkExists("/tmp/current"));
        Assert.Equal("../releases/current", session.ReadSymbolicLink("/tmp/current"));
        Assert.Equal("/tmp/current", readPath);
        session.RenameFileSystemObject("/tmp/current", "/tmp/previous", replace: true);
        Assert.Equal("/tmp/current", renameSource); Assert.Equal("/tmp/previous", renameDestination); Assert.True(replace);
        Assert.Throws<ArgumentException>(() => session.CreateSymbolicLink(" ", "/tmp/target"));
        Assert.Throws<ArgumentException>(() => session.CreateSymbolicLink("/tmp/link", " "));
        Assert.Throws<ArgumentException>(() => session.SymbolicLinkExists(" "));
        Assert.Throws<ArgumentException>(() => session.ReadSymbolicLink(" "));
        Assert.Throws<ArgumentException>(() => session.RenameFileSystemObject(" ", "/tmp/new"));
        Assert.Throws<ArgumentException>(() => session.RenameFileSystemObject("/tmp/old", " "));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.SymbolicLinkExists("/tmp/current"));
    }

    [Fact]
    public void GuestSymbolicLinkAndRenameOperationsRequireConfiguredCallbacks()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<NotSupportedException>(() => session.CreateSymbolicLink("/tmp/link", "/tmp/target"));
        Assert.Throws<NotSupportedException>(() => session.SymbolicLinkExists("/tmp/link"));
        Assert.Throws<NotSupportedException>(() => session.ReadSymbolicLink("/tmp/link"));
        Assert.Throws<NotSupportedException>(() => session.RenameFileSystemObject("/tmp/old", "/tmp/new"));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.CreateSymbolicLink("/tmp/link", "/tmp/target", (VirtualBoxGuestSymbolicLinkType)99));
        session.Dispose();
    }


    [Fact]
    public void GuestSessionMovesFilesystemObjectsWithValidatedOptions()
    {
        string? source = null, destination = null;
        var received = VirtualBoxGuestFileSystemObjectMoveOptions.None;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            moveFileSystemObject: (from, to, options) => { source = from; destination = to; received = options; });

        var options = VirtualBoxGuestFileSystemObjectMoveOptions.Replace |
            VirtualBoxGuestFileSystemObjectMoveOptions.FollowLinks |
            VirtualBoxGuestFileSystemObjectMoveOptions.AllowDirectoryMoves;
        session.MoveFileSystemObject("/tmp/source", "/tmp/destination", options);
        Assert.Equal("/tmp/source", source);
        Assert.Equal("/tmp/destination", destination);
        Assert.Equal(options, received);
        Assert.Throws<ArgumentException>(() => session.MoveFileSystemObject(" ", "/tmp/destination"));
        Assert.Throws<ArgumentException>(() => session.MoveFileSystemObject("/tmp/source", " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.MoveFileSystemObject("/tmp/source", "/tmp/destination", (VirtualBoxGuestFileSystemObjectMoveOptions)8));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.MoveFileSystemObject("/tmp/source", "/tmp/destination"));
    }

    [Fact]
    public void GuestSessionMoveRequiresConfiguredCallback()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<NotSupportedException>(() => session.MoveFileSystemObject("/tmp/source", "/tmp/destination"));
        session.Dispose();
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeFilesystemObjectMove()
    {
        AssertMove(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.FsObjMoveFlag));
        AssertMove(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.FsObjMoveFlag));
        AssertMove(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.FsObjMoveFlag));
        AssertMove(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.FsObjMoveFlag));
    }

    private static void AssertMove(Type session, Type flags)
    {
        var method = session.GetMethod("FsObjMove", new[] { typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
        Assert.True(flags.IsEnum);
        Assert.Equal(0, Convert.ToInt32(Enum.Parse(flags, "None")));
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(flags, "Replace")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(flags, "FollowLinks")));
        Assert.Equal(4, Convert.ToInt32(Enum.Parse(flags, "AllowDirectoryMoves")));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGuestFileReadAndWrite()
    {
        AssertGuestFileIo(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IGuestFile), typeof(VirtualBox.Interop.V6_1_4.IFile), typeof(VirtualBox.Interop.V6_1_4.FileAccessMode), typeof(VirtualBox.Interop.V6_1_4.FileOpenAction));
        AssertGuestFileIo(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IGuestFile), typeof(VirtualBox.Interop.V7_0_6.IFile), typeof(VirtualBox.Interop.V7_0_6.FileAccessMode), typeof(VirtualBox.Interop.V7_0_6.FileOpenAction));
        AssertGuestFileIo(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IGuestFile), typeof(VirtualBox.Interop.V7_1_8.IFile), typeof(VirtualBox.Interop.V7_1_8.FileAccessMode), typeof(VirtualBox.Interop.V7_1_8.FileOpenAction));
        AssertGuestFileIo(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IGuestFile), typeof(VirtualBox.Interop.V7_2_24.IFile), typeof(VirtualBox.Interop.V7_2_24.FileAccessMode), typeof(VirtualBox.Interop.V7_2_24.FileOpenAction));
    }

    private static void AssertGuestFileIo(Type session, Type guestFile, Type file, Type accessMode, Type openAction)
    {
        Assert.True(guestFile.GetInterfaces().Contains(file));
        AssertComMethod(session, "FileOpen", typeof(IntPtr), accessMode, openAction, typeof(uint), typeof(IntPtr).MakeByRefType());
        AssertComMethod(file, "QuerySize", typeof(long).MakeByRefType());
        AssertComMethod(file, "Read", typeof(uint), typeof(uint), typeof(IntPtr).MakeByRefType());
        AssertComMethod(file, "Write", typeof(IntPtr), typeof(uint), typeof(uint).MakeByRefType());
        AssertComMethod(file, "Close");
    }

    [Fact]
    public void GuestSessionReadsAndWritesFilesThroughConfiguredCallbacks()
    {
        var expected = new byte[] { 0, 1, 127, 128, 254, 255 };
        string? readPath = null, writePath = null;
        uint readBuffer = 0, readTimeout = 0, creationMode = 0, writeBuffer = 0, writeTimeout = 0;
        byte[]? writtenContents = null;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            readFile: (path, buffer, timeout) => { readPath = path; readBuffer = buffer; readTimeout = timeout; return expected; },
            writeFile: (path, contents, mode, buffer, timeout) => { writePath = path; writtenContents = contents; creationMode = mode; writeBuffer = buffer; writeTimeout = timeout; return contents.LongLength; });

        Assert.Equal(expected, session.ReadFile("/tmp/source.bin", 2, 1234));
        Assert.Equal("/tmp/source.bin", readPath); Assert.Equal((uint)2, readBuffer); Assert.Equal((uint)1234, readTimeout);
        Assert.Equal(6L, session.WriteFile("/tmp/destination.bin", expected, 420, 3, 5678));
        Assert.Equal("/tmp/destination.bin", writePath); Assert.Equal(expected, writtenContents);
        Assert.Equal((uint)420, creationMode); Assert.Equal((uint)3, writeBuffer); Assert.Equal((uint)5678, writeTimeout);
        Assert.Throws<ArgumentException>(() => session.ReadFile(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.ReadFile("/tmp/file", 0));
        Assert.Throws<ArgumentException>(() => session.WriteFile(" ", expected));
        Assert.Throws<ArgumentNullException>(() => session.WriteFile("/tmp/file", null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.WriteFile("/tmp/file", expected, bufferSize: 0));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.ReadFile("/tmp/source.bin"));
    }

    [Fact]
    public void GuestFileTransfersRequireConfiguredCallbacks()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<NotSupportedException>(() => session.ReadFile("/tmp/file"));
        Assert.Throws<NotSupportedException>(() => session.WriteFile("/tmp/file", Array.Empty<byte>()));
        session.Dispose();
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGenericFileSystemObjectExists()
    {
        AssertComMethod(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), "FsObjExists", typeof(IntPtr), typeof(int), typeof(int).MakeByRefType());
        AssertComMethod(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), "FsObjExists", typeof(IntPtr), typeof(int), typeof(int).MakeByRefType());
        AssertComMethod(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), "FsObjExists", typeof(IntPtr), typeof(int), typeof(int).MakeByRefType());
        AssertComMethod(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), "FsObjExists", typeof(IntPtr), typeof(int), typeof(int).MakeByRefType());
    }

    [Fact]
    public void GuestSessionChecksGenericFileSystemObjectExistence()
    {
        string? queriedPath = null; bool? follow = null;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            fileSystemObjectExists: (path, followSymlinks) => { queriedPath = path; follow = followSymlinks; return true; });
        Assert.True(session.FileSystemObjectExists("/tmp/link", followSymlinks: true));
        Assert.Equal("/tmp/link", queriedPath); Assert.Equal(true, follow);
        Assert.True(session.FileSystemObjectExists("/tmp/link", followSymlinks: false));
        Assert.Equal(false, follow);
        Assert.Throws<ArgumentException>(() => session.FileSystemObjectExists(" "));
        session.Dispose(); Assert.Throws<ObjectDisposedException>(() => session.FileSystemObjectExists("/tmp/link"));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeDirectoryCreateTemp()
    {
        AssertComMethod(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), "DirectoryCreateTemp", typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(int), typeof(IntPtr).MakeByRefType());
        AssertComMethod(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), "DirectoryCreateTemp", typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(int), typeof(IntPtr).MakeByRefType());
        AssertComMethod(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), "DirectoryCreateTemp", typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(int), typeof(IntPtr).MakeByRefType());
        AssertComMethod(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), "DirectoryCreateTemp", typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(int), typeof(IntPtr).MakeByRefType());
    }

    [Fact]
    public void GuestSessionCreatesTemporaryDirectoriesAndValidatesTemplates()
    {
        string? actualTemplate = null, actualPath = null; uint actualMode = 0; bool? actualSecure = null;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            createTemporaryDirectory: (template, mode, path, secure) => { actualTemplate = template; actualMode = mode; actualPath = path; actualSecure = secure; return "/tmp/vbox-A1B2C3"; });
        Assert.Equal("/tmp/vbox-A1B2C3", session.CreateTemporaryDirectory("vbox-XXXXXX", "/tmp", 448, secure: true));
        Assert.Equal("vbox-XXXXXX", actualTemplate); Assert.Equal((uint)448, actualMode); Assert.Equal("/tmp", actualPath); Assert.Equal(true, actualSecure);
        Assert.Throws<ArgumentException>(() => session.CreateTemporaryDirectory("temporary", "/tmp"));
        Assert.Throws<ArgumentNullException>(() => session.CreateTemporaryDirectory("tmp-XXXX", null!));
        session.Dispose(); Assert.Throws<ObjectDisposedException>(() => session.CreateTemporaryDirectory("tmp-XXXX"));
    }

    [Fact]
    public void DirectoryCreateUsesAnIntegerFlagArrayContract()
    {
        AssertComMethod(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), "DirectoryCreate", typeof(IntPtr), typeof(uint), typeof(IntPtr));
        AssertComMethod(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), "DirectoryCreate", typeof(IntPtr), typeof(uint), typeof(IntPtr));
        AssertComMethod(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), "DirectoryCreate", typeof(IntPtr), typeof(uint), typeof(IntPtr));
        AssertComMethod(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), "DirectoryCreate", typeof(IntPtr), typeof(uint), typeof(IntPtr));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGuestFileResize()
    {
        AssertComMethod(typeof(VirtualBox.Interop.V6_1_4.IFile), "SetSize", typeof(long));
        AssertComMethod(typeof(VirtualBox.Interop.V7_0_6.IFile), "SetSize", typeof(long));
        AssertComMethod(typeof(VirtualBox.Interop.V7_1_8.IFile), "SetSize", typeof(long));
        AssertComMethod(typeof(VirtualBox.Interop.V7_2_24.IFile), "SetSize", typeof(long));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeInheritedGuestFileOffsetIo()
    {
        AssertGuestFileOffsetIo(typeof(VirtualBox.Interop.V6_1_4.IFile));
        AssertGuestFileOffsetIo(typeof(VirtualBox.Interop.V7_0_6.IFile));
        AssertGuestFileOffsetIo(typeof(VirtualBox.Interop.V7_1_8.IFile));
        AssertGuestFileOffsetIo(typeof(VirtualBox.Interop.V7_2_24.IFile));
    }

    private static void AssertGuestFileOffsetIo(Type file)
    {
        var readAt = file.GetMethod("ReadAt", new[] { typeof(long), typeof(uint), typeof(uint), typeof(IntPtr).MakeByRefType() });
        var writeAt = file.GetMethod("WriteAt", new[] { typeof(long), typeof(IntPtr), typeof(uint), typeof(uint).MakeByRefType() });
        var seekOrigin = file.Assembly.GetType(file.Namespace + ".FileSeekOrigin");
        Assert.NotNull(readAt); Assert.NotNull(writeAt); Assert.NotNull(seekOrigin);
        var seek = file.GetMethod("Seek", new[] { typeof(long), seekOrigin!, typeof(long).MakeByRefType() });
        Assert.NotNull(seek);
        Assert.Equal(typeof(int), readAt!.ReturnType);
        Assert.Equal(typeof(int), writeAt!.ReturnType);
        Assert.Equal(typeof(int), seek!.ReturnType);
        Assert.Equal(0, Convert.ToInt32(Enum.Parse(seekOrigin!, "Begin")));
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(seekOrigin!, "Current")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(seekOrigin!, "End")));
    }

    [Fact]
    public void GuestFileOffsetIoInvokesCallbacksAndValidatesArguments()
    {
        string? readPath = null, writePath = null; long readOffset = -1, writeOffset = -1;
        byte[] payload = { 1, 2, 3 };
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            readFileAt: (path, offset, count, timeout) => { readPath = path; readOffset = offset; return payload; },
            writeFileAt: (path, offset, contents, timeout) => { writePath = path; writeOffset = offset; return contents.LongLength; });
        Assert.Equal(payload, session.ReadFileAt("/tmp/data", 12, 3));
        Assert.Equal(3L, session.WriteFileAt("/tmp/data", 12, payload));
        Assert.Equal("/tmp/data", readPath); Assert.Equal(12L, readOffset);
        Assert.Equal("/tmp/data", writePath); Assert.Equal(12L, writeOffset);
        Assert.Throws<ArgumentOutOfRangeException>(() => session.ReadFileAt("/tmp/data", -1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.WriteFileAt("/tmp/data", -1, payload));
        Assert.Throws<ArgumentNullException>(() => session.WriteFileAt("/tmp/data", 0, null!));
        Assert.Throws<OverflowException>(() => session.WriteFileAt("/tmp/data", long.MaxValue, payload));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.ReadFileAt("/tmp/data", 0, 1));
    }

    [Fact]
    public void PersistentGuestFileHandleSupportsSequentialIoSeekAndSize()
    {
        var events = new List<string>(); long position = 0; long size = 0;
        var written = new List<byte>();
        var file = new VirtualBoxGuestFile(new DisposableProbe(), () => events.Add("close"),
            (count, timeout) => { events.Add("read:" + count); return new byte[] { 4, 5 }; },
            (bytes, timeout) => { var take = Math.Min(1, bytes.Length); for (var i = 0; i < take; i++) written.Add(bytes[i]); position += take; return (uint)take; },
            (offset, origin) => { position = origin == VirtualBoxGuestFileSeekOrigin.Begin ? offset : origin == VirtualBoxGuestFileSeekOrigin.Current ? position + offset : size + offset; return position; },
            () => size,
            value => { size = value; });
        Assert.Equal(new byte[] { 4, 5 }, file.Read(2));
        Assert.Equal(3L, file.Write(new byte[] { 1, 2, 3 }, bufferSize: 2));
        Assert.Equal(new byte[] { 1, 2, 3 }, written);
        Assert.Equal(20L, file.Seek(20));
        Assert.Equal(24L, file.Seek(4, VirtualBoxGuestFileSeekOrigin.Current));
        file.SetSize(100); Assert.Equal(100L, file.GetSize());
        Assert.Equal(80L, file.Seek(-20, VirtualBoxGuestFileSeekOrigin.End));
        file.Dispose(); file.Dispose();
        Assert.Equal(new[] { "read:2", "close" }, events);
        Assert.Throws<ObjectDisposedException>(() => file.Read(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => file.SetSize(-1));
    }

    [Fact]
    public void PersistentGuestFileHandleSupportsOffsetIoWithoutChangingSequentialPosition()
    {
        long sequentialPosition = 17;
        var writes = new List<(long Offset, byte[] Contents)>();
        var file = new VirtualBoxGuestFile(new DisposableProbe(), () => { },
            (_, _) => Array.Empty<byte>(), (_, _) => 0,
            (_, _) => sequentialPosition, () => 0, _ => { },
            readAt: (offset, count, timeout) => { Assert.Equal(50L, offset); Assert.Equal(3u, count); return new byte[] { 9, 8 }; },
            writeAt: (offset, contents, timeout) =>
            {
                var written = Math.Min(1, contents.Length);
                writes.Add((offset, contents.Take(written).ToArray()));
                return written;
            });

        Assert.Equal(new byte[] { 9, 8 }, file.ReadAt(50, 3));
        Assert.Equal(3L, file.WriteAt(100, new byte[] { 1, 2, 3 }, bufferSize: 2));
        Assert.Equal(new long[] { 100, 101, 102 }, writes.Select(write => write.Offset));
        Assert.Equal(new byte[] { 1, 2, 3 }, writes.SelectMany(write => write.Contents).ToArray());
        Assert.Equal(17L, sequentialPosition);

        Assert.Throws<ArgumentOutOfRangeException>(() => file.ReadAt(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => file.WriteAt(-1, new byte[] { 1 }));
        Assert.Throws<ArgumentNullException>(() => file.WriteAt(0, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => file.WriteAt(0, new byte[] { 1 }, bufferSize: 0));
        Assert.Throws<OverflowException>(() => file.ReadAt(long.MaxValue, 1));
        Assert.Throws<OverflowException>(() => file.WriteAt(long.MaxValue, new byte[] { 1 }));
        file.Dispose();
        Assert.Throws<ObjectDisposedException>(() => file.ReadAt(0, 1));
        Assert.Throws<ObjectDisposedException>(() => file.WriteAt(0, new byte[] { 1 }));
    }

    [Fact]
    public void PersistentGuestFileHandleOffsetIoRequiresConfiguredCallbacks()
    {
        var file = new VirtualBoxGuestFile(new DisposableProbe(), () => { }, (_, _) => Array.Empty<byte>(),
            (_, _) => 0, (_, _) => 0, () => 0, _ => { });
        Assert.Throws<NotSupportedException>(() => file.ReadAt(0, 1));
        Assert.Throws<NotSupportedException>(() => file.WriteAt(0, new byte[] { 1 }));
        file.Dispose();
    }

    [Fact]
    public void GuestFileHandleInformationIsImmutableAndReturnedByHandle()
    {
        var information = new VirtualBoxGuestFileHandleInformation(7, 128, 16, VirtualBoxGuestFileStatus.Open,
            "/tmp/data.bin", 420, VirtualBoxGuestFileOpenAction.OpenExisting, VirtualBoxGuestFileAccessMode.ReadWrite);
        var objectInformation = new VirtualBoxGuestFileInformation("data.bin", VirtualBoxGuestFileSystemObjectType.File,
            "-rw-r--r--", 128, 4096, 1, 2, 3, 4, 1000, "user", 1000, "group", 5, 6, 1, 0, 7, 0);
        string? aclValue = null; uint aclMode = 0;
        var file = new VirtualBoxGuestFile(new DisposableProbe(), () => { }, (_, _) => Array.Empty<byte>(),
            (_, _) => 0, (_, _) => 0, () => 128, _ => { }, () => information, () => objectInformation,
            (acl, mode) => { aclValue = acl; aclMode = mode; });
        Assert.Same(information, file.GetInformation());
        Assert.Same(objectInformation, file.QueryInfo());
        file.SetAcl("user::rw,group::r,other::", 7);
        Assert.Equal("user::rw,group::r,other::", aclValue); Assert.Equal(7u, aclMode);
        Assert.Throws<ArgumentException>(() => file.SetAcl(" ", 0));
        Assert.Equal(7u, information.Id); Assert.Equal(128L, information.InitialSize);
        Assert.Equal(16L, information.Offset); Assert.Equal(VirtualBoxGuestFileStatus.Open, information.Status);
        Assert.Equal("/tmp/data.bin", information.FileName); Assert.Equal(420u, information.CreationMode);
        Assert.All(typeof(VirtualBoxGuestFileHandleInformation).GetProperties(), property => Assert.False(property.CanWrite));
        file.Dispose();
        Assert.Throws<ObjectDisposedException>(() => file.GetInformation());
        Assert.Throws<ObjectDisposedException>(() => file.QueryInfo());
        Assert.Throws<ObjectDisposedException>(() => file.SetAcl("user::rw", 0));
    }

    [Fact]
    public void GuestFileSetAclRequiresConfiguredCallback()
    {
        var file = new VirtualBoxGuestFile(new DisposableProbe(), () => { }, (_, _) => Array.Empty<byte>(),
            (_, _) => 0, (_, _) => 0, () => 0, _ => { });
        Assert.Throws<NotSupportedException>(() => file.SetAcl("user::rw", 0));
        file.Dispose();
    }

    [Fact]
    public void GuestSessionClosesOpenFileHandlesBeforeClosingGuestSession()
    {
        var events = new List<string>(); var lease = new DisposableProbe();
        string? openedPath = null; var openedAccess = VirtualBoxGuestFileAccessMode.ReadOnly;
        var openedAction = VirtualBoxGuestFileOpenAction.CreateNew; uint openedMode = 99;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => events.Add("session-close"),
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            openFile: (path, access, action, sharing, mode) => { openedPath = path; openedAccess = access; openedAction = action; Assert.Equal(0, sharing); openedMode = mode; return new VirtualBoxGuestFile(lease,
                () => events.Add("file-close"), (_, _) => Array.Empty<byte>(), (_, _) => 0,
                (_, _) => 0, () => 0, _ => { }); });
        var file = session.OpenFile("/tmp/data");
        Assert.Equal("/tmp/data", openedPath);
        Assert.Equal(VirtualBoxGuestFileAccessMode.ReadWrite, openedAccess);
        Assert.Equal(VirtualBoxGuestFileOpenAction.OpenExisting, openedAction);
        Assert.Equal(0u, openedMode);
        session.Dispose(); session.Dispose();
        Assert.Equal(new[] { "file-close", "session-close" }, events);
        Assert.Equal(1, lease.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => file.GetSize());
    }

    [Fact]
    public void GuestSessionBulkCopyForwardsParallelArraysAndDestinations()
    {
        string[]? fromSources = null, fromFilters = null, fromFlags = null;
        string? fromDestination = null, toDestination = null;
        string[]? toSources = null, toFilters = null, toFlags = null;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            copyFromGuest: (sources, filters, flags, destination) => { fromSources = sources; fromFilters = filters; fromFlags = flags; fromDestination = destination; },
            copyToGuest: (sources, filters, flags, destination) => { toSources = sources; toFilters = filters; toFlags = flags; toDestination = destination; });
        var sources = new[] { "/var/log/app/", "/etc/app.conf" };
        var filters = new[] { "*.log", "*.conf" };
        var flags = new[] { "Recursive", "" };
        session.CopyFromGuest(sources, filters, flags, @"C:\Temp\guest-copy");
        session.CopyToGuest(new[] { @"C:\Payload\", @"C:\Payload\app.conf" }, filters, flags, "/tmp/host-copy");
        Assert.Equal(sources, fromSources); Assert.Equal(filters, fromFilters); Assert.Equal(flags, fromFlags);
        Assert.Equal(@"C:\Temp\guest-copy", fromDestination);
        Assert.Equal(new[] { @"C:\Payload\", @"C:\Payload\app.conf" }, toSources);
        Assert.Equal(filters, toFilters); Assert.Equal(flags, toFlags); Assert.Equal("/tmp/host-copy", toDestination);
        session.Dispose();
    }

    [Fact]
    public void GuestSessionBulkCopyValidatesParallelArraysAndCapabilities()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.CopyFromGuest(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), "/tmp"));
        Assert.Throws<ArgumentException>(() => session.CopyFromGuest(new[] { "/tmp/a" }, Array.Empty<string>(), new[] { "" }, "/tmp"));
        Assert.Throws<ArgumentException>(() => session.CopyToGuest(new[] { @"C:\a" }, new[] { "*" }, Array.Empty<string>(), "/tmp"));
        Assert.Throws<ArgumentException>(() => session.CopyFromGuest(new[] { " " }, new[] { "*" }, new[] { "" }, "/tmp"));
        Assert.Throws<ArgumentException>(() => session.CopyToGuest(new[] { @"C:\a" }, new[] { "*" }, new[] { "" }, " "));
        Assert.Throws<NotSupportedException>(() => session.CopyFromGuest(new[] { "/tmp/a" }, new[] { "*" }, new[] { "" }, @"C:\Temp"));
        Assert.Throws<NotSupportedException>(() => session.CopyToGuest(new[] { @"C:\a" }, new[] { "*" }, new[] { "" }, "/tmp"));
        session.Dispose();
    }

    [Fact]
    public void BulkGuestTransferAbiMatchesAllSupportedReleases()
    {
        AssertBulkGuestTransferAbi(typeof(VirtualBox.Interop.V6_1_4.IGuestSession));
        AssertBulkGuestTransferAbi(typeof(VirtualBox.Interop.V7_0_6.IGuestSession));
        AssertBulkGuestTransferAbi(typeof(VirtualBox.Interop.V7_1_8.IGuestSession));
        AssertBulkGuestTransferAbi(typeof(VirtualBox.Interop.V7_2_24.IGuestSession));
    }

    private static void AssertBulkGuestTransferAbi(Type session)
    {
        var parameters = new[] { typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType() };
        foreach (var name in new[] { "CopyFromGuest", "CopyToGuest" })
        {
            var method = session.GetMethod(name, parameters);
            Assert.NotNull(method); Assert.Equal(typeof(int), method!.ReturnType);
        }
    }

    [Fact]
    public void GuestSessionChildCollectionsReturnOwnedHandleSnapshots()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            openFile: (path, access, action, sharing, mode) => new VirtualBoxGuestFile(new DisposableProbe(), () => { },
                (_, _) => Array.Empty<byte>(), (_, _) => 0, (_, _) => 0, () => 0, _ => { }));
        var file = session.OpenFile("/tmp/owned-file");
        var snapshot = session.Files;
        Assert.Single(snapshot); Assert.Same(file, snapshot[0]);
        Assert.Empty(session.Directories); Assert.Empty(session.Processes);
        file.Dispose();
        Assert.Empty(session.Files);
        Assert.Single(snapshot);
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.Files);
        Assert.Throws<ObjectDisposedException>(() => session.Directories);
        Assert.Throws<ObjectDisposedException>(() => session.Processes);
    }

    [Fact]
    public void GuestSessionOpenFileExForwardsSharingAndTracksTheReturnedHandle()
    {
        var lease = new DisposableProbe();
        string? actualPath = null;
        var actualAccess = VirtualBoxGuestFileAccessMode.ReadOnly;
        var actualAction = VirtualBoxGuestFileOpenAction.OpenExisting;
        var actualSharing = 0;
        uint actualMode = 0;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            openFile: (path, access, action, sharing, mode) =>
            {
                actualPath = path; actualAccess = access; actualAction = action; actualSharing = sharing; actualMode = mode;
                return new VirtualBoxGuestFile(lease, () => { }, (_, _) => Array.Empty<byte>(), (_, _) => 0,
                    (_, _) => 0, () => 0, _ => { });
            });
        var file = session.OpenFileEx("/tmp/shared", VirtualBoxGuestFileAccessMode.ReadWrite,
            VirtualBoxGuestFileOpenAction.OpenOrCreate, VirtualBoxGuestFileSharingMode.ReadDelete, 384);
        Assert.Equal("/tmp/shared", actualPath);
        Assert.Equal(VirtualBoxGuestFileAccessMode.ReadWrite, actualAccess);
        Assert.Equal(VirtualBoxGuestFileOpenAction.OpenOrCreate, actualAction);
        Assert.Equal((int)VirtualBoxGuestFileSharingMode.ReadDelete, actualSharing);
        Assert.Equal(384u, actualMode);
        session.Dispose();
        Assert.Equal(1, lease.DisposeCount);
        Assert.Throws<ObjectDisposedException>(() => file.GetSize());
    }

    [Fact]
    public void GuestSessionCreatesTemporaryFileAndReturnsGuestPath()
    {
        string? actualTemplate = null, actualPath = null;
        uint actualMode = 0; bool actualSecure = false;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            createTemporaryFile: (template, mode, path, secure) =>
            {
                actualTemplate = template; actualMode = mode; actualPath = path; actualSecure = secure;
                return "/tmp/report-a1b2.tmp";
            });
        var created = session.CreateTemporaryFile("report-XXXX.tmp", "/tmp");
        Assert.Equal("/tmp/report-a1b2.tmp", created);
        Assert.Equal("report-XXXX.tmp", actualTemplate);
        Assert.Equal(384u, actualMode);
        Assert.Equal("/tmp", actualPath);
        Assert.True(actualSecure);
        session.Dispose();
    }

    [Fact]
    public void GuestSessionTemporaryFileValidatesTemplatePathAndCapability()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.CreateTemporaryFile(" ", "/tmp"));
        Assert.Throws<ArgumentException>(() => session.CreateTemporaryFile("no-template", "/tmp"));
        Assert.Throws<ArgumentException>(() => session.CreateTemporaryFile("temp-XXXX", " "));
        Assert.Throws<NotSupportedException>(() => session.CreateTemporaryFile("temp-XXXX", "/tmp"));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.CreateTemporaryFile("temp-XXXX", "/tmp"));
    }

    [Fact]
    public void GuestTemporaryFileAbiMatchesAllSupportedReleases()
    {
        AssertGuestTemporaryFileAbi(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IFile));
        AssertGuestTemporaryFileAbi(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IFile));
        AssertGuestTemporaryFileAbi(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IFile));
        AssertGuestTemporaryFileAbi(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IFile));
    }

    private static void AssertGuestTemporaryFileAbi(Type session, Type file)
    {
        var method = session.GetMethod("FileCreateTemp", new[] { typeof(IntPtr), typeof(uint), typeof(IntPtr), typeof(int), typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(method); Assert.Equal(typeof(int), method!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("Filename", new[] { typeof(IntPtr).MakeByRefType() })!.ReturnType);
    }

    [Fact]
    public void GuestSessionOpenFileExValidatesArgumentsAndRequiresExtendedOpenSupport()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<ArgumentException>(() => session.OpenFileEx(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.OpenFileEx("/tmp/file", sharingMode: (VirtualBoxGuestFileSharingMode)0));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.OpenFileEx("/tmp/file", sharingMode: (VirtualBoxGuestFileSharingMode)8));
        Assert.Throws<NotSupportedException>(() => session.OpenFileEx("/tmp/file"));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.OpenFileEx("/tmp/file"));
    }

    [Fact]
    public void GuestSessionOpenFileExDefaultsToRecommendedAllSharingMode()
    {
        var actualSharing = 0;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            openFile: (path, access, action, sharing, mode) =>
            {
                actualSharing = sharing;
                return new VirtualBoxGuestFile(new DisposableProbe(), () => { }, (_, _) => Array.Empty<byte>(),
                    (_, _) => 0, (_, _) => 0, () => 0, _ => { });
            });
        var file = session.OpenFileEx("/tmp/default-sharing");
        Assert.Equal((int)VirtualBoxGuestFileSharingMode.All, actualSharing);
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => file.GetSize());
    }

    [Fact]
    public void ExtendedGuestFileOpenAbiAndSharingValuesMatchAllSupportedReleases()
    {
        AssertGuestFileExContract(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.FileAccessMode), typeof(VirtualBox.Interop.V6_1_4.FileOpenAction), typeof(VirtualBox.Interop.V6_1_4.FileSharingMode), typeof(VirtualBox.Interop.V6_1_4.FileOpenExFlag));
        AssertGuestFileExContract(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.FileAccessMode), typeof(VirtualBox.Interop.V7_0_6.FileOpenAction), typeof(VirtualBox.Interop.V7_0_6.FileSharingMode), typeof(VirtualBox.Interop.V7_0_6.FileOpenExFlag));
        AssertGuestFileExContract(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.FileAccessMode), typeof(VirtualBox.Interop.V7_1_8.FileOpenAction), typeof(VirtualBox.Interop.V7_1_8.FileSharingMode), typeof(VirtualBox.Interop.V7_1_8.FileOpenExFlag));
        AssertGuestFileExContract(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.FileAccessMode), typeof(VirtualBox.Interop.V7_2_24.FileOpenAction), typeof(VirtualBox.Interop.V7_2_24.FileSharingMode), typeof(VirtualBox.Interop.V7_2_24.FileOpenExFlag));
    }

    private static void AssertGuestFileExContract(Type session, Type access, Type action, Type sharing, Type flags)
    {
        var method = session.GetMethod("FileOpenEx", new[] { typeof(IntPtr), access, action, sharing, typeof(uint), typeof(IntPtr), typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(method); Assert.Equal(typeof(int), method!.ReturnType);
        var expectedSharing = new[] { (Name: "Read", Value: 1), (Name: "Write", Value: 2),
            (Name: "ReadWrite", Value: 3), (Name: "Delete", Value: 4), (Name: "ReadDelete", Value: 5),
            (Name: "WriteDelete", Value: 6), (Name: "All", Value: 7) };
        foreach (var expected in expectedSharing)
            Assert.Equal(expected.Value, Convert.ToInt32(Enum.Parse(sharing, expected.Name)));
        Assert.Equal(0, Convert.ToInt32(Enum.Parse(flags, "None")));
    }

    [Fact]
    public void PersistentGuestFileOpenAndIoContractsMatchAllSupportedReleases()
    {
        AssertGuestFileContract(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IGuestFile), typeof(VirtualBox.Interop.V6_1_4.IFile), typeof(VirtualBox.Interop.V6_1_4.FileAccessMode), typeof(VirtualBox.Interop.V6_1_4.FileOpenAction), typeof(VirtualBox.Interop.V6_1_4.FileSeekOrigin), typeof(VirtualBox.Interop.V6_1_4.FileStatus));
        AssertGuestFileContract(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IGuestFile), typeof(VirtualBox.Interop.V7_0_6.IFile), typeof(VirtualBox.Interop.V7_0_6.FileAccessMode), typeof(VirtualBox.Interop.V7_0_6.FileOpenAction), typeof(VirtualBox.Interop.V7_0_6.FileSeekOrigin), typeof(VirtualBox.Interop.V7_0_6.FileStatus));
        AssertGuestFileContract(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IGuestFile), typeof(VirtualBox.Interop.V7_1_8.IFile), typeof(VirtualBox.Interop.V7_1_8.FileAccessMode), typeof(VirtualBox.Interop.V7_1_8.FileOpenAction), typeof(VirtualBox.Interop.V7_1_8.FileSeekOrigin), typeof(VirtualBox.Interop.V7_1_8.FileStatus));
        AssertGuestFileContract(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IGuestFile), typeof(VirtualBox.Interop.V7_2_24.IFile), typeof(VirtualBox.Interop.V7_2_24.FileAccessMode), typeof(VirtualBox.Interop.V7_2_24.FileOpenAction), typeof(VirtualBox.Interop.V7_2_24.FileSeekOrigin), typeof(VirtualBox.Interop.V7_2_24.FileStatus));
    }

    private static void AssertGuestFileContract(Type session, Type guestFile, Type file, Type access, Type action, Type origin, Type status)
    {
        Assert.Contains(file, guestFile.GetInterfaces());
        var open = session.GetMethod("FileOpen", new[] { typeof(IntPtr), access, action, typeof(uint), typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(open); Assert.Equal(typeof(int), open!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("Read", new[] { typeof(uint), typeof(uint), typeof(IntPtr).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("Write", new[] { typeof(IntPtr), typeof(uint), typeof(uint).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("Seek", new[] { typeof(long), origin, typeof(long).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("QuerySize", new[] { typeof(long).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("SetSize", new[] { typeof(long) })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("Close", Type.EmptyTypes)!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("QueryInfo", new[] { typeof(IntPtr).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("SetACL", new[] { typeof(IntPtr), typeof(uint) })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("Id", new[] { typeof(uint).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("InitialSize", new[] { typeof(long).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("Offset", new[] { typeof(long).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("Status", new[] { status.MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("Filename", new[] { typeof(IntPtr).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("CreationMode", new[] { typeof(uint).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("OpenAction", new[] { action.MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), file.GetMethod("AccessMode", new[] { access.MakeByRefType() })!.ReturnType);
        Assert.Equal(100, Convert.ToInt32(Enum.Parse(status, "Open")));
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(access, "ReadOnly")));
        Assert.Equal(5, Convert.ToInt32(Enum.Parse(action, "OpenExistingTruncated")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(origin, "End")));
    }

    [Fact]
    public void GuestFileOffsetIoRequiresConfiguredCallbacks()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<NotSupportedException>(() => session.ReadFileAt("/tmp/data", 0, 1));
        Assert.Throws<NotSupportedException>(() => session.WriteFileAt("/tmp/data", 0, new byte[] { 1 }));
        session.Dispose();
    }

    [Fact]
    public void GuestFileResizeInvokesCallbackAndValidatesArguments()
    {
        string? actualPath = null; long? actualSize = null;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            setFileSize: (path, size) => { actualPath = path; actualSize = size; });
        session.SetFileSize("/tmp/archive.bin", 4096);
        Assert.Equal("/tmp/archive.bin", actualPath); Assert.Equal(4096L, actualSize);
        Assert.Throws<ArgumentException>(() => session.SetFileSize(" ", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.SetFileSize("/tmp/file", -1));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.SetFileSize("/tmp/file", 1));
    }

    [Fact]
    public void GuestFileResizeRequiresConfiguredCallback()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<NotSupportedException>(() => session.SetFileSize("/tmp/file", 1));
        session.Dispose();
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGuestEnvironmentOperations()
    {
        AssertGuestEnvironmentAbi(typeof(VirtualBox.Interop.V6_1_4.IGuestSession));
        AssertGuestEnvironmentAbi(typeof(VirtualBox.Interop.V7_0_6.IGuestSession));
        AssertGuestEnvironmentAbi(typeof(VirtualBox.Interop.V7_1_8.IGuestSession));
        AssertGuestEnvironmentAbi(typeof(VirtualBox.Interop.V7_2_24.IGuestSession));
    }

    private static void AssertGuestEnvironmentAbi(Type session)
    {
        AssertComMethod(session,"EnvironmentScheduleSet",typeof(IntPtr),typeof(IntPtr));
        AssertComMethod(session,"EnvironmentScheduleUnset",typeof(IntPtr));
        AssertComMethod(session,"EnvironmentGetBaseVariable",typeof(IntPtr),typeof(IntPtr).MakeByRefType());
        AssertComMethod(session,"EnvironmentDoesBaseVariableExist",typeof(IntPtr),typeof(int).MakeByRefType());
    }

    [Fact]
    public void GuestSessionSchedulesAndQueriesEnvironmentVariables()
    {
        string? scheduledName=null,scheduledValue=null,unscheduledName=null,getName=null,existsName=null;
        var session=new VirtualBoxGuestSession(new DisposableProbe(),()=>{},
            ()=>new VirtualBoxGuestSessionInformation("u","d","n",1,"Started"),
            scheduleEnvironmentVariable:(name,value)=>{scheduledName=name;scheduledValue=value;},
            unscheduleEnvironmentVariable:name=>unscheduledName=name,
            getBaseEnvironmentVariable:name=>{getName=name;return "base-value";},
            baseEnvironmentVariableExists:name=>{existsName=name;return name=="PATH";});
        session.ScheduleEnvironmentVariable("APP_MODE","scheduled");
        Assert.Equal("APP_MODE",scheduledName); Assert.Equal("scheduled",scheduledValue);
        session.UnscheduleEnvironmentVariable("APP_MODE"); Assert.Equal("APP_MODE",unscheduledName);
        Assert.Equal("base-value",session.GetBaseEnvironmentVariable("HOME")); Assert.Equal("HOME",getName);
        Assert.True(session.BaseEnvironmentVariableExists("PATH")); Assert.Equal("PATH",existsName);
        Assert.Throws<ArgumentException>(()=>session.ScheduleEnvironmentVariable(" ","x"));
        Assert.Throws<ArgumentNullException>(()=>session.ScheduleEnvironmentVariable("NAME",null!));
        Assert.Throws<ArgumentException>(()=>session.UnscheduleEnvironmentVariable(" "));
        session.Dispose(); Assert.Throws<ObjectDisposedException>(()=>session.BaseEnvironmentVariableExists("PATH"));
    }

    [Fact]
    public void AllSupportedReleasesExposeGuestSessionPathContracts()
    {
        AssertGuestSessionPathContract(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), hasMountPoints: false, waitForFlags: typeof(VirtualBox.Interop.V6_1_4.GuestSessionWaitForFlag), waitResult: typeof(VirtualBox.Interop.V6_1_4.GuestSessionWaitResult));
        AssertGuestSessionPathContract(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), hasMountPoints: false, waitForFlags: typeof(VirtualBox.Interop.V7_0_6.GuestSessionWaitForFlag), waitResult: typeof(VirtualBox.Interop.V7_0_6.GuestSessionWaitResult));
        AssertGuestSessionPathContract(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), hasMountPoints: true, waitForFlags: typeof(VirtualBox.Interop.V7_1_8.GuestSessionWaitForFlag), waitResult: typeof(VirtualBox.Interop.V7_1_8.GuestSessionWaitResult));
        AssertGuestSessionPathContract(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), hasMountPoints: true, waitForFlags: typeof(VirtualBox.Interop.V7_2_24.GuestSessionWaitForFlag), waitResult: typeof(VirtualBox.Interop.V7_2_24.GuestSessionWaitResult));
    }

    private static void AssertGuestSessionPathContract(Type session, bool hasMountPoints, Type waitForFlags, Type waitResult)
    {
        AssertOut(session, "CurrentDirectory", typeof(IntPtr));
        var setter = session.GetMethod("CurrentDirectory", new[] { typeof(IntPtr) });
        Assert.NotNull(setter);
        Assert.Equal(typeof(int), setter!.ReturnType);
        AssertOut(session, "UserHome", typeof(IntPtr));
        AssertOut(session, "UserDocuments", typeof(IntPtr));
        AssertOut(session, "EnvironmentBase", typeof(IntPtr));
        AssertOut(session, "EnvironmentChanges", typeof(IntPtr));
        var processGet = session.GetMethod("ProcessGet", new[] { typeof(uint), typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(processGet);
        Assert.Equal(typeof(int), processGet!.ReturnType);
        var environmentChangesSetter = session.GetMethod("EnvironmentChanges", new[] { typeof(IntPtr) });
        Assert.NotNull(environmentChangesSetter);
        Assert.Equal(typeof(int), environmentChangesSetter!.ReturnType);
        var pathStyle = session.GetMethod("PathStyle");
        Assert.NotNull(pathStyle);
        Assert.Equal(typeof(int), pathStyle!.ReturnType);
        Assert.Equal("PathStyle", pathStyle.GetParameters()[0].ParameterType.GetElementType()!.Name);
        var waitForArray = session.GetMethod("WaitForArray");
        Assert.NotNull(waitForArray);
        Assert.Equal(typeof(int), waitForArray!.ReturnType);
        Assert.Equal("GuestSessionWaitResult", waitForArray.GetParameters()[2].ParameterType.GetElementType()!.Name);
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(waitForFlags, "Start")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(waitForFlags, "Terminate")));
        Assert.Equal(4, Convert.ToInt32(Enum.Parse(waitForFlags, "Status")));
        Assert.Equal(0, Convert.ToInt32(Enum.Parse(waitResult, "None")));
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(waitResult, "Start")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(waitResult, "Terminate")));
        Assert.Equal(3, Convert.ToInt32(Enum.Parse(waitResult, "Status")));
        Assert.Equal(4, Convert.ToInt32(Enum.Parse(waitResult, "Error")));
        Assert.Equal(5, Convert.ToInt32(Enum.Parse(waitResult, "Timeout")));
        Assert.Equal(6, Convert.ToInt32(Enum.Parse(waitResult, "WaitFlagNotSupported")));
        var mountPoints = session.GetMethod("MountPoints", new[] { typeof(IntPtr).MakeByRefType() });
        Assert.Equal(hasMountPoints, mountPoints is not null);
        if (mountPoints is not null) Assert.Equal(typeof(int), mountPoints.ReturnType);
    }

    [Fact]
    public void GuestSessionPathPropertiesUseConfiguredDelegatesAndValidateUpdates()
    {
        var currentDirectory = "/home/vbox";
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"),
            getCurrentDirectory: () => currentDirectory,
            setCurrentDirectory: value => currentDirectory = value,
            getUserHome: () => "/home/vbox",
            getUserDocuments: () => "/home/vbox/Documents",
            getMountPoints: () => new[] { "/", "/media" },
            getPathStyle: () => VirtualBoxGuestPathStyle.Unix);

        Assert.Equal("/home/vbox", session.CurrentDirectory);
        session.CurrentDirectory = "/tmp";
        Assert.Equal("/tmp", currentDirectory);
        Assert.Equal("/home/vbox", session.UserHome);
        Assert.Equal("/home/vbox/Documents", session.UserDocuments);
        Assert.Equal(new[] { "/", "/media" }, session.MountPoints);
        Assert.Equal(VirtualBoxGuestPathStyle.Unix, session.PathStyle);
        Assert.Throws<ArgumentException>(() => session.CurrentDirectory = " ");
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => _ = session.UserHome);
    }

    [Fact]
    public void GuestMountPointsAreExplicitlyUnsupportedOnOlderAdapters()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"));
        Assert.Throws<NotSupportedException>(() => session.MountPoints);
        session.Dispose();
    }


    [Fact]
    public void GuestSessionPassesOutputCaptureOptionsToProcessFactory()
    {
        var expected = new VirtualBoxGuestProcess(new DisposableProbe(), () => 17, () => 100, () => 0, (_, _) => 2, () => { });
        var captured = VirtualBoxGuestProcessOutputOptions.None;
        string[]? capturedEnvironment = null;
        VirtualBoxGuestProcessCreationOptions capturedCreationOptions = VirtualBoxGuestProcessCreationOptions.None;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"),
            startProcessWithOptions: (executable, arguments, workingDirectory, timeout, options, environment, creationOptions) =>
            {
                Assert.Equal("/usr/bin/id", executable);
                Assert.Equal(1000u, timeout);
                captured = options;
                capturedEnvironment = environment;
                capturedCreationOptions = creationOptions;
                return expected;
            });

        Assert.Same(expected, session.StartProcess("/usr/bin/id", timeoutMilliseconds: 1000,
            outputOptions: VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput | VirtualBoxGuestProcessOutputOptions.CaptureStandardError,
            environment: new[] { "LANG=en_GB.UTF-8", "TOKEN=a=b" },
            creationOptions: VirtualBoxGuestProcessCreationOptions.WaitForProcessStartOnly |
                VirtualBoxGuestProcessCreationOptions.Hidden | VirtualBoxGuestProcessCreationOptions.ExpandArguments));
        Assert.Equal(VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput | VirtualBoxGuestProcessOutputOptions.CaptureStandardError, captured);
        Assert.Equal(new[] { "LANG=en_GB.UTF-8", "TOKEN=a=b" }, capturedEnvironment);
        Assert.Equal(VirtualBoxGuestProcessCreationOptions.WaitForProcessStartOnly |
            VirtualBoxGuestProcessCreationOptions.Hidden | VirtualBoxGuestProcessCreationOptions.ExpandArguments, capturedCreationOptions);
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.StartProcess("/usr/bin/id"));
    }


    [Fact]
    public void GuestSessionStartProcessExForwardsCpuAffinityAndTracksTheProcess()
    {
        var expected = new VirtualBoxGuestProcess(new DisposableProbe(), () => 41, () => 100, () => 0, (_, _) => 2, () => { });
        long[]? capturedAffinity = null;
        string? capturedExecutable = null, capturedWorkingDirectory = null;
        string[]? capturedArguments = null, capturedEnvironment = null;
        uint capturedTimeout = 0;
        var capturedOutput = VirtualBoxGuestProcessOutputOptions.None;
        var capturedCreation = VirtualBoxGuestProcessCreationOptions.None;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"),
            startProcessEx: (executable, arguments, workingDirectory, timeout, output, environment, creation, affinity) =>
            {
                capturedExecutable = executable; capturedArguments = arguments; capturedWorkingDirectory = workingDirectory;
                capturedTimeout = timeout; capturedOutput = output; capturedEnvironment = environment;
                capturedCreation = creation; capturedAffinity = affinity; return expected;
            });
        var result = session.StartProcessEx("/usr/bin/task", new[] { "--quiet" }, "/var/tmp", 1500,
            VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput, new[] { "LANG=C" },
            VirtualBoxGuestProcessCreationOptions.Hidden, new long[] { 0, 2, 5 });
        Assert.Same(expected, result);
        Assert.Equal("/usr/bin/task", capturedExecutable);
        Assert.Equal(new[] { "--quiet" }, capturedArguments);
        Assert.Equal("/var/tmp", capturedWorkingDirectory);
        Assert.Equal(1500u, capturedTimeout);
        Assert.Equal(VirtualBoxGuestProcessOutputOptions.CaptureStandardOutput, capturedOutput);
        Assert.Equal(new[] { "LANG=C" }, capturedEnvironment);
        Assert.Equal(VirtualBoxGuestProcessCreationOptions.Hidden, capturedCreation);
        Assert.Equal(new long[] { 0, 2, 5 }, capturedAffinity);
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => expected.ProcessId);
    }

    [Fact]
    public void GuestSessionStartProcessExValidatesAffinityAndRequiresCapability()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.StartProcessEx("/usr/bin/task", cpuAffinity: new long[] { -1 }));
        Assert.Throws<ArgumentException>(() => session.StartProcessEx("/usr/bin/task", cpuAffinity: new long[] { 0, 0 }));
        Assert.Throws<NotSupportedException>(() => session.StartProcessEx("/usr/bin/task"));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.StartProcessEx("/usr/bin/task"));
    }

    [Fact]
    public void ProcessCreateExAbiAndDefaultPriorityMatchAllSupportedReleases()
    {
        AssertProcessCreateExContract(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.ProcessPriority), false);
        AssertProcessCreateExContract(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.ProcessPriority), false);
        AssertProcessCreateExContract(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.ProcessPriority), true);
        AssertProcessCreateExContract(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.ProcessPriority), true);
    }

    private static void AssertProcessCreateExContract(Type session, Type priority, bool hasWorkingDirectory)
    {
        var parameters = hasWorkingDirectory
            ? new[] { typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(uint), priority, typeof(IntPtr), typeof(IntPtr).MakeByRefType() }
            : new[] { typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(uint), priority, typeof(IntPtr), typeof(IntPtr).MakeByRefType() };
        var method = session.GetMethod("ProcessCreateEx", parameters);
        Assert.NotNull(method); Assert.Equal(typeof(int), method!.ReturnType);
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(priority, "Default")));
    }

    [Fact]
    public void LegacyGuestSessionFactoryDoesNotSilentlyIgnoreEnvironmentOverrides()
    {
        var called = false;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"),
            startProcess: (executable, arguments, workingDirectory, timeout) =>
            {
                called = true;
                return new VirtualBoxGuestProcess(new DisposableProbe(), () => 1, () => 0, () => 0, (_, _) => 0, () => { });
            });

        Assert.Throws<NotSupportedException>(() => session.StartProcess("/usr/bin/env", environment: new[] { "LANG=C" }));
        Assert.Throws<NotSupportedException>(() => session.StartProcess("/usr/bin/env", creationOptions: VirtualBoxGuestProcessCreationOptions.Hidden));
        Assert.False(called);
        session.Dispose();
    }

    [Fact]
    public void GuestSessionValidatesPerProcessEnvironmentEntriesBeforeCallingFactory()
    {
        var called = false;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"),
            startProcessWithOptions: (executable, arguments, workingDirectory, timeout, options, environment, creationOptions) =>
            {
                called = true;
                return new VirtualBoxGuestProcess(new DisposableProbe(), () => 1, () => 0, () => 0, (_, _) => 0, () => { });
            });

        Assert.Throws<ArgumentException>(() => session.StartProcess("/usr/bin/env", environment: new[] { "MISSING_EQUALS" }));
        Assert.Throws<ArgumentException>(() => session.StartProcess("/usr/bin/env", environment: new[] { "=EMPTY_NAME" }));
        Assert.Throws<ArgumentException>(() => session.StartProcess("/usr/bin/env", environment: new[] { "BAD\0NAME=value" }));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.StartProcess("/usr/bin/env", creationOptions: (VirtualBoxGuestProcessCreationOptions)256));
        Assert.False(called);
        session.Dispose();
    }

    [Fact]
    public void GuestSessionEnvironmentSnapshotsPreserveRawEntriesAndReplaceChanges()
    {
        var baseEnvironment = new[] { "PATH=/usr/bin", "TOKEN=a=b=c" };
        var currentChanges = new[] { "LANG=C" };
        IReadOnlyList<string>? replacement = null;
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"),
            getEnvironmentBase: () => baseEnvironment,
            getEnvironmentChanges: () => currentChanges,
            setEnvironmentChanges: changes => replacement = changes.ToArray());

        Assert.Equal(baseEnvironment, session.EnvironmentBase);
        Assert.Equal(currentChanges, session.EnvironmentChanges);
        session.EnvironmentChanges = new[] { "LANG=en_GB.UTF-8", "TOKEN=x=y=z" };
        Assert.Equal(new[] { "LANG=en_GB.UTF-8", "TOKEN=x=y=z" }, replacement);
        Assert.Throws<ArgumentNullException>(() => session.EnvironmentChanges = null!);
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => _ = session.EnvironmentBase);
    }


    [Fact]
    public void GuestSessionGetsProcessByIdAndOwnsTheReturnedHandle()
    {
        var process = new VirtualBoxGuestProcess(new DisposableProbe(), () => 73, () => 100, () => 0, (_, _) => 2, () => { });
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"),
            getProcess: processId => { Assert.Equal(73u, processId); return process; });

        Assert.Same(process, session.GetProcess(73));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.GetProcess(0));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => process.ProcessId);
    }


    [Fact]
    public void GuestSessionWaitForAnyValidatesAndDeduplicatesFlags()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"),
            waitForAny: (flags, timeout) =>
            {
                Assert.Equal(new[] { VirtualBoxGuestSessionWaitForFlag.Start, VirtualBoxGuestSessionWaitForFlag.Status }, flags);
                Assert.Equal(250u, timeout);
                return VirtualBoxGuestSessionWaitResult.Status;
            });

        Assert.Equal(VirtualBoxGuestSessionWaitResult.Status, session.WaitForAny(new[] { VirtualBoxGuestSessionWaitForFlag.Start, VirtualBoxGuestSessionWaitForFlag.Status, VirtualBoxGuestSessionWaitForFlag.Start }, 250));
        Assert.Throws<ArgumentException>(() => session.WaitForAny(Array.Empty<VirtualBoxGuestSessionWaitForFlag>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.WaitForAny(new[] { VirtualBoxGuestSessionWaitForFlag.None }));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.WaitForAny(new[] { (VirtualBoxGuestSessionWaitForFlag)99 }));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.WaitForAny(new[] { VirtualBoxGuestSessionWaitForFlag.Start }));
    }


    [Fact]
    public void GuestSessionExposesIdAndProtocolVersionFromConfiguredCallbacks()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"),
            getId: () => 42, getProtocolVersion: () => 7);

        Assert.Equal(42u, session.Id);
        Assert.Equal(7u, session.ProtocolVersion);
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => _ = session.Id);
        Assert.Throws<ObjectDisposedException>(() => _ = session.ProtocolVersion);
    }

    [Fact]
    public void GuestSessionIdentityPropertiesRequireConfiguredCallbacks()
    {
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("user", "", "session", 30, "Started"));

        Assert.Throws<NotSupportedException>(() => _ = session.Id);
        Assert.Throws<NotSupportedException>(() => _ = session.ProtocolVersion);
        session.Dispose();
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeRemoteGuestFileAndDirectoryCollections()
    {
        AssertRemoteCollections(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IFile), typeof(VirtualBox.Interop.V6_1_4.IDirectory));
        AssertRemoteCollections(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IFile), typeof(VirtualBox.Interop.V7_0_6.IDirectory));
        AssertRemoteCollections(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IFile), typeof(VirtualBox.Interop.V7_1_8.IDirectory));
        AssertRemoteCollections(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IFile), typeof(VirtualBox.Interop.V7_2_24.IDirectory));
    }

    private static void AssertRemoteCollections(Type session, Type file, Type directory)
    {
        AssertComMethod(session, "Files", typeof(IntPtr).MakeByRefType());
        AssertComMethod(session, "Directories", typeof(IntPtr).MakeByRefType());
        AssertComMethod(file, "Id", typeof(uint).MakeByRefType());
        AssertComMethod(file, "Filename", typeof(IntPtr).MakeByRefType());
        AssertComMethod(directory, "DirectoryName", typeof(IntPtr).MakeByRefType());
    }

    [Fact]
    public void RemoteGuestFileAndDirectoryCollectionsReturnImmutableSnapshots()
    {
        var files = new List<VirtualBoxGuestFileHandleInformation>
        {
            new VirtualBoxGuestFileHandleInformation(11, "/tmp/a.txt"),
            new VirtualBoxGuestFileHandleInformation(12, "/tmp/b.txt")
        };
        var directories = new List<string> { "/tmp", "/var/log" };
        var session = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            getFileHandles: () => files, getDirectoryNames: () => directories);

        var fileSnapshot = session.GetFileHandles();
        var directorySnapshot = session.GetDirectoryNames();
        files.Clear(); directories.Add("/home");

        Assert.Equal(new uint[] { 11, 12 }, fileSnapshot.Select(item => item.Id));
        Assert.Equal(new[] { "/tmp/a.txt", "/tmp/b.txt" }, fileSnapshot.Select(item => item.Filename));
        Assert.Equal(new[] { "/tmp", "/var/log" }, directorySnapshot);
        Assert.Throws<NotSupportedException>(() => ((IList<VirtualBoxGuestFileHandleInformation>)fileSnapshot).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<string>)directorySnapshot).Add("/etc"));
        Assert.All(typeof(VirtualBoxGuestFileHandleInformation).GetProperties(), property => Assert.False(property.CanWrite));
        Assert.Empty(session.Files); Assert.Empty(session.Directories);
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.GetFileHandles());
        Assert.Throws<ObjectDisposedException>(() => session.GetDirectoryNames());
    }

    [Fact]
    public void RemoteGuestCollectionsRequireAdaptersAndRejectInvalidSnapshots()
    {
        var unsupported = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"));
        Assert.Throws<NotSupportedException>(() => unsupported.GetFileHandles());
        Assert.Throws<NotSupportedException>(() => unsupported.GetDirectoryNames());
        unsupported.Dispose();

        var zero = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"),
            getFileHandles: () => new[] { new VirtualBoxGuestFileHandleInformation(1, "/a"), new VirtualBoxGuestFileHandleInformation(1, "/b") });
        Assert.Throws<InvalidOperationException>(() => zero.GetFileHandles()); zero.Dispose();

        var empty = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"), getDirectoryNames: () => new[] { "/tmp", " " });
        Assert.Throws<InvalidOperationException>(() => empty.GetDirectoryNames()); empty.Dispose();

        var duplicate = new VirtualBoxGuestSession(new DisposableProbe(), () => { },
            () => new VirtualBoxGuestSessionInformation("u", "d", "n", 1, "Started"), getDirectoryNames: () => new[] { "/tmp", "/tmp" });
        Assert.Throws<InvalidOperationException>(() => duplicate.GetDirectoryNames()); duplicate.Dispose();
    }

}
