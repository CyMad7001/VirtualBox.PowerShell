using System;
using System.Linq;
using Xunit;
using VirtualBox.Runtime;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxHostUpdateAgentSurfaceTests
{
    [Fact]
    public void UpdateAgentInterfaceGuidAndMemberOrderAreStableAcrossVirtualBoxSeven()
    {
        var expected = new[] { "Name", "EventSource", "Order", "DependsOn", "Version", "DownloadUrl", "WebUrl", "ReleaseNotes", "Enabled", "Enabled", "Hidden", "State", "CheckFrequency", "CheckFrequency", "Channel", "Channel", "RepositoryURL", "RepositoryURL", "LastCheckDate", "CheckCount", "IsCheckNeeded", "SupportedChannels", "InternalAndReservedAttribute1IUpdateAgent", "InternalAndReservedAttribute2IUpdateAgent", "InternalAndReservedAttribute3IUpdateAgent", "InternalAndReservedAttribute4IUpdateAgent", "CheckFor", "Download", "Install", "Rollback", "InternalAndReservedMethod1IUpdateAgent", "InternalAndReservedMethod2IUpdateAgent" };
        Assert.Equal(typeof(VirtualBox.Interop.V7_0_6.IUpdateAgent).GUID, typeof(VirtualBox.Interop.V7_1_8.IUpdateAgent).GUID);
        Assert.Equal(typeof(VirtualBox.Interop.V7_0_6.IUpdateAgent).GUID, typeof(VirtualBox.Interop.V7_2_24.IUpdateAgent).GUID);
        Assert.Equal(expected, typeof(VirtualBox.Interop.V7_0_6.IUpdateAgent).GetMethods().Select(method => method.Name));
        Assert.Equal(expected, typeof(VirtualBox.Interop.V7_1_8.IUpdateAgent).GetMethods().Select(method => method.Name));
        Assert.Equal(expected, typeof(VirtualBox.Interop.V7_2_24.IUpdateAgent).GetMethods().Select(method => method.Name));
    }

    [Fact]
    public void HostUpdateAgentPropertiesAreAbsentFromVirtualBoxSixOne()
    {
        var host = typeof(VirtualBox.Interop.V6_1_4.IHost);
        Assert.Null(host.GetMethod("UpdateHost"));
        Assert.Null(host.GetMethod("UpdateExtPack"));
        Assert.Null(host.GetMethod("UpdateGuestAdditions"));
        Assert.Null(host.Assembly.GetType("VirtualBox.Interop.V6_1_4.IUpdateAgent", throwOnError: false));
    }

    [Fact]
    public void ManagedUpdateEnumsMatchTheGeneratedSevenAbi()
    {
        Assert.Equal(0, (int)VirtualBoxUpdateState.Invalid);
        Assert.Equal(1, (int)VirtualBoxUpdateState.Available);
        Assert.Equal(2, (int)VirtualBoxUpdateState.NotAvailable);
        Assert.Equal(3, (int)VirtualBoxUpdateState.Downloading);
        Assert.Equal(4, (int)VirtualBoxUpdateState.Downloaded);
        Assert.Equal(5, (int)VirtualBoxUpdateState.Installing);
        Assert.Equal(6, (int)VirtualBoxUpdateState.Installed);
        Assert.Equal(7, (int)VirtualBoxUpdateState.UserInteraction);
        Assert.Equal(8, (int)VirtualBoxUpdateState.Canceled);
        Assert.Equal(9, (int)VirtualBoxUpdateState.Maintenance);
        Assert.Equal(10, (int)VirtualBoxUpdateState.Error);
        Assert.Equal(0, (int)VirtualBoxUpdateChannel.Invalid);
        Assert.Equal(1, (int)VirtualBoxUpdateChannel.Stable);
        Assert.Equal(2, (int)VirtualBoxUpdateChannel.All);
        Assert.Equal(3, (int)VirtualBoxUpdateChannel.WithBetas);
        Assert.Equal(4, (int)VirtualBoxUpdateChannel.WithTesting);
    }

    [Fact]
    public void PublicSnapshotQueryIsExposedAsAnExtensionMethod()
    {
        var method = typeof(VirtualBoxHostUpdateAgentExtensions).GetMethod(nameof(VirtualBoxHostUpdateAgentExtensions.GetHostUpdateAgentInfo));
        Assert.NotNull(method);
        Assert.Equal(typeof(VirtualBoxUpdateAgentInfo), method!.ReturnType);
        Assert.Equal(typeof(VirtualBoxConnection), method.GetParameters()[0].ParameterType);
        Assert.Equal(typeof(VirtualBoxHostUpdateAgentKind), method.GetParameters()[1].ParameterType);
    }
}
