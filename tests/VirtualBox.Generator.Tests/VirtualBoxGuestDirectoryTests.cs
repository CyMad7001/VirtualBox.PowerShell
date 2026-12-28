using System;
using System.Collections.Generic;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxGuestDirectoryTests
{
    [Fact]
    public void DirectorySupportsIncrementalReadsBatchReadsAndRewind()
    {
        var entries = new[] {
            new VirtualBoxGuestDirectoryEntry("alpha.txt", VirtualBoxGuestFileSystemObjectType.File),
            new VirtualBoxGuestDirectoryEntry("beta", VirtualBoxGuestFileSystemObjectType.Directory),
            new VirtualBoxGuestDirectoryEntry("gamma.txt", VirtualBoxGuestFileSystemObjectType.File) };
        var index = 0;
        var directory = new VirtualBoxGuestDirectory(new Probe(), "/tmp", "*",
            () => index < entries.Length ? entries[index++] : null, () => index = 0, () => { });

        Assert.Equal("/tmp", directory.Path);
        Assert.Equal("*", directory.Filter);
        Assert.Equal("alpha.txt", directory.ReadNext()!.Name);
        var batch = directory.Read(2);
        Assert.Equal(new[] { "beta", "gamma.txt" }, new[] { batch[0].Name, batch[1].Name });
        Assert.Empty(directory.Read(10));
        Assert.Null(directory.ReadNext());
        directory.Rewind();
        Assert.Equal("alpha.txt", directory.ReadNext()!.Name);
        directory.Dispose();
    }

    [Fact]
    public void DirectoryValidatesBatchSizeAndDisposal()
    {
        var directory = new VirtualBoxGuestDirectory(new Probe(), "/tmp", "*", () => null, () => { }, () => { });
        Assert.Throws<ArgumentOutOfRangeException>(() => directory.Read((uint)int.MaxValue + 1));
        directory.Dispose();
        directory.Dispose();
        Assert.Throws<ObjectDisposedException>(() => directory.ReadNext());
        Assert.Throws<ObjectDisposedException>(() => directory.Read(1));
        Assert.Throws<ObjectDisposedException>(() => directory.Rewind());
    }

    [Fact]
    public void GuestSessionDisposesDirectoriesBeforeClosingSession()
    {
        var calls = new List<string>();
        VirtualBoxGuestDirectory? directory = null;
        var session = new VirtualBoxGuestSession(new Probe(), () => calls.Add("session-close"),
            () => throw new NotSupportedException(),
            openDirectory: (path, filter) => directory = new VirtualBoxGuestDirectory(
                new Probe(() => calls.Add("directory-lease")), path, filter, () => null, () => { },
                () => calls.Add("directory-close")));

        var opened = session.OpenDirectory("/tmp", "*.txt");
        Assert.Same(directory, opened);
        Assert.Equal("/tmp", directory!.Path);
        session.Dispose();
        session.Dispose();
        Assert.Equal(new[] { "directory-close", "directory-lease", "session-close" }, calls);
        Assert.Throws<ObjectDisposedException>(() => directory.ReadNext());
    }

    [Fact]
    public void SessionRejectsInvalidDirectoryArgumentsAndUnavailableFactory()
    {
        var session = new VirtualBoxGuestSession(new Probe(), () => { }, () => throw new NotSupportedException());
        Assert.Throws<ArgumentException>(() => session.OpenDirectory(" "));
        Assert.Throws<ArgumentNullException>(() => session.OpenDirectory("/tmp", null!));
        Assert.Throws<NotSupportedException>(() => session.OpenDirectory("/tmp"));
        session.Dispose();
        Assert.Throws<ObjectDisposedException>(() => session.OpenDirectory("/tmp"));
    }

    [Fact]
    public void DirectoryComAbiMatchesEverySupportedRelease()
    {
        AssertDirectoryAbi(typeof(VirtualBox.Interop.V6_1_4.IGuestSession), typeof(VirtualBox.Interop.V6_1_4.IGuestDirectory), typeof(VirtualBox.Interop.V6_1_4.IDirectory), false);
        AssertDirectoryAbi(typeof(VirtualBox.Interop.V7_0_6.IGuestSession), typeof(VirtualBox.Interop.V7_0_6.IGuestDirectory), typeof(VirtualBox.Interop.V7_0_6.IDirectory), false);
        AssertDirectoryAbi(typeof(VirtualBox.Interop.V7_1_8.IGuestSession), typeof(VirtualBox.Interop.V7_1_8.IGuestDirectory), typeof(VirtualBox.Interop.V7_1_8.IDirectory), true);
        AssertDirectoryAbi(typeof(VirtualBox.Interop.V7_2_24.IGuestSession), typeof(VirtualBox.Interop.V7_2_24.IGuestDirectory), typeof(VirtualBox.Interop.V7_2_24.IDirectory), true);
    }

    private static void AssertDirectoryAbi(Type guestSession, Type guestDirectory, Type directoryBase, bool supportsRewind)
    {
        Assert.True(directoryBase.IsAssignableFrom(guestDirectory));
        AssertComMethod(guestSession, "DirectoryOpen", typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertComMethod(directoryBase, "Read", typeof(IntPtr).MakeByRefType());
        AssertComMethod(directoryBase, "Close");
        Assert.Equal(supportsRewind, directoryBase.GetMethod("Rewind", Type.EmptyTypes) is not null);
    }

    private static void AssertComMethod(Type type, string name, params Type[] parameters)
    {
        var method = type.GetMethod(name, parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    private sealed class Probe : IDisposable
    {
        private readonly Action? _onDispose;
        public Probe(Action? onDispose = null) => _onDispose = onDispose;
        public void Dispose() => _onDispose?.Invoke();
    }
    [Fact]
    public void DirectoryEntryRetainsCompleteFilesystemMetadata()
    {
        var information = new VirtualBoxGuestFileInformation(
            "alpha.txt", VirtualBoxGuestFileSystemObjectType.File, "-rw-r--r--", 123, 4096,
            1, 2, 3, 4, 1000, "user", 100, "group", 55, 2, 1, 0, 7, 9);
        var entry = new VirtualBoxGuestDirectoryEntry(information.Name, information.Type, information);

        Assert.Equal("alpha.txt", entry.Name);
        Assert.Equal(VirtualBoxGuestFileSystemObjectType.File, entry.Type);
        Assert.Same(information, entry.Information);
        Assert.Equal(123, entry.Information!.ObjectSize);
        Assert.Equal("user", entry.Information.UserName);
        Assert.Equal(9u, entry.Information.UserFlags);
    }

}
