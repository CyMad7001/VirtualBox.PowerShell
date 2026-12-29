using System;
using Xunit;
using VirtualBox.Runtime;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxGuestFileSystemCopyTests
{
    [Fact]
    public void FileCopyFlagsMatchAllSupportedSdkReleases()
    {
        AssertFileCopyFlag(typeof(VirtualBox.Interop.V6_1_4.FileCopyFlag));
        AssertFileCopyFlag(typeof(VirtualBox.Interop.V7_0_6.FileCopyFlag));
        AssertFileCopyFlag(typeof(VirtualBox.Interop.V7_1_8.FileCopyFlag));
        AssertFileCopyFlag(typeof(VirtualBox.Interop.V7_2_24.FileCopyFlag));
    }

    [Fact]
    public void DirectoryCopyFlagsMatchEachSupportedSdkRelease()
    {
        AssertDirectoryCopyFlag(typeof(VirtualBox.Interop.V6_1_4.DirectoryCopyFlag), supportsAdvanced: false);
        AssertDirectoryCopyFlag(typeof(VirtualBox.Interop.V7_0_6.DirectoryCopyFlag), supportsAdvanced: true);
        AssertDirectoryCopyFlag(typeof(VirtualBox.Interop.V7_1_8.DirectoryCopyFlag), supportsAdvanced: true);
        AssertDirectoryCopyFlag(typeof(VirtualBox.Interop.V7_2_24.DirectoryCopyFlag), supportsAdvanced: true);
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeDirectoryTransferOperations()
    {
        AssertDirectoryTransfer(typeof(VirtualBox.Interop.V6_1_4.IGuestSession));
        AssertDirectoryTransfer(typeof(VirtualBox.Interop.V7_0_6.IGuestSession));
        AssertDirectoryTransfer(typeof(VirtualBox.Interop.V7_1_8.IGuestSession));
        AssertDirectoryTransfer(typeof(VirtualBox.Interop.V7_2_24.IGuestSession));
    }

    private static void AssertDirectoryTransfer(Type session)
    {
        foreach (var name in new[] { "DirectoryCopyFromGuest", "DirectoryCopyToGuest" })
        {
            var method = session.GetMethod(name, new[] { typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr).MakeByRefType() });
            Assert.NotNull(method);
            Assert.Equal(typeof(int), method!.ReturnType);
        }
    }

    [Fact]
    public void FileCopyFlagsAreMarshalledAsDistinctSdkValues()
    {
        var options = VirtualBoxGuestFileCopyOptions.NoReplace | VirtualBoxGuestFileCopyOptions.FollowLinks |
            VirtualBoxGuestFileCopyOptions.Update;
        Assert.Equal(new[] { 1, 2, 4 }, VirtualBoxMachineSession.BuildGuestFileCopyFlags(options));
        Assert.Equal(Array.Empty<int>(), VirtualBoxMachineSession.BuildGuestFileCopyFlags(VirtualBoxGuestFileCopyOptions.None));
        Assert.Throws<ArgumentOutOfRangeException>(() => VirtualBoxMachineSession.BuildGuestFileCopyFlags((VirtualBoxGuestFileCopyOptions)8));
    }

    [Fact]
    public void DirectoryCopyFlagsRespectReleaseCapabilities()
    {
        var all = VirtualBoxGuestDirectoryCopyOptions.CopyIntoExisting | VirtualBoxGuestDirectoryCopyOptions.Recursive |
            VirtualBoxGuestDirectoryCopyOptions.FollowLinks;
        Assert.Equal(new[] { 1, 2, 4 }, VirtualBoxMachineSession.BuildGuestDirectoryCopyFlags(all, supportsAdvancedOptions: true));
        Assert.Equal(new[] { 1 }, VirtualBoxMachineSession.BuildGuestDirectoryCopyFlags(
            VirtualBoxGuestDirectoryCopyOptions.CopyIntoExisting, supportsAdvancedOptions: false));
        Assert.Throws<NotSupportedException>(() => VirtualBoxMachineSession.BuildGuestDirectoryCopyFlags(
            VirtualBoxGuestDirectoryCopyOptions.Recursive, supportsAdvancedOptions: false));
        Assert.Throws<ArgumentOutOfRangeException>(() => VirtualBoxMachineSession.BuildGuestDirectoryCopyFlags(
            (VirtualBoxGuestDirectoryCopyOptions)8, supportsAdvancedOptions: true));
    }

    private static void AssertFileCopyFlag(Type sdkFlags)
    {
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(sdkFlags, "NoReplace")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(sdkFlags, "FollowLinks")));
        Assert.Equal(4, Convert.ToInt32(Enum.Parse(sdkFlags, "Update")));
    }

    private static void AssertDirectoryCopyFlag(Type sdkFlags, bool supportsAdvanced)
    {
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(sdkFlags, "CopyIntoExisting")));
        if (supportsAdvanced)
        {
            Assert.Equal(2, Convert.ToInt32(Enum.Parse(sdkFlags, "Recursive")));
            Assert.Equal(4, Convert.ToInt32(Enum.Parse(sdkFlags, "FollowLinks")));
        }
    }
}
