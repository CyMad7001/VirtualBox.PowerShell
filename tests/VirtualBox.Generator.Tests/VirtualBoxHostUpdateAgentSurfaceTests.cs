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
    public void ManagedUpdateEnumsMatchEveryGeneratedSevenAbi()
    {
        var managedStates = GetEnumValues(typeof(VirtualBoxUpdateState));
        var managedChannels = GetEnumValues(typeof(VirtualBoxUpdateChannel));
        Assert.Equal(GetEnumValues(typeof(VirtualBox.Interop.V7_0_6.UpdateState)), managedStates);
        Assert.Equal(GetEnumValues(typeof(VirtualBox.Interop.V7_1_8.UpdateState)), managedStates);
        Assert.Equal(GetEnumValues(typeof(VirtualBox.Interop.V7_2_24.UpdateState)), managedStates);
        Assert.Equal(GetEnumValues(typeof(VirtualBox.Interop.V7_0_6.UpdateChannel)), managedChannels);
        Assert.Equal(GetEnumValues(typeof(VirtualBox.Interop.V7_1_8.UpdateChannel)), managedChannels);
        Assert.Equal(GetEnumValues(typeof(VirtualBox.Interop.V7_2_24.UpdateChannel)), managedChannels);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }, managedStates);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, managedChannels);
    }

    [Fact]
    public void ProgressInterfaceGuidAndMembersAreStableAcrossVirtualBoxSeven()
    {
        var expectedGuid = typeof(VirtualBox.Interop.V7_0_6.IProgress).GUID;
        var expectedMembers = typeof(VirtualBox.Interop.V7_0_6.IProgress).GetMethods().Select(method => method.Name);
        Assert.Equal(expectedGuid, typeof(VirtualBox.Interop.V7_1_8.IProgress).GUID);
        Assert.Equal(expectedGuid, typeof(VirtualBox.Interop.V7_2_24.IProgress).GUID);
        Assert.Equal(expectedMembers, typeof(VirtualBox.Interop.V7_1_8.IProgress).GetMethods().Select(method => method.Name));
        Assert.Equal(expectedMembers, typeof(VirtualBox.Interop.V7_2_24.IProgress).GetMethods().Select(method => method.Name));
    }

    [Fact]
    public void UpdateAgentProgressOperationsReturnOwnedProgressWrappers()
    {
        var methods = typeof(VirtualBoxHostUpdateAgentExtensions).GetMethods();
        foreach (var name in new[] { "CheckForHostUpdates", "DownloadHostUpdates", "InstallHostUpdates" })
        {
            var method = methods.Single(candidate => candidate.Name == name);
            Assert.Equal(typeof(VirtualBoxProgress), method.ReturnType);
            Assert.Equal(typeof(VirtualBoxConnection), method.GetParameters()[0].ParameterType);
            Assert.Equal(typeof(VirtualBoxHostUpdateAgentKind), method.GetParameters()[1].ParameterType);
        }
        var rollback = methods.Single(candidate => candidate.Name == "RollbackHostUpdates");
        Assert.Equal(typeof(void), rollback.ReturnType);
    }

    [Fact]
    public void UpdateAgentSettingSetterAbiMatchesEveryGeneratedSevenRelease()
    {
        AssertUpdateAgentSetters(typeof(VirtualBox.Interop.V7_0_6.IUpdateAgent), typeof(VirtualBox.Interop.V7_0_6.UpdateChannel));
        AssertUpdateAgentSetters(typeof(VirtualBox.Interop.V7_1_8.IUpdateAgent), typeof(VirtualBox.Interop.V7_1_8.UpdateChannel));
        AssertUpdateAgentSetters(typeof(VirtualBox.Interop.V7_2_24.IUpdateAgent), typeof(VirtualBox.Interop.V7_2_24.UpdateChannel));
    }

    [Fact]
    public void ManagedUpdateAgentSettingsSettersValidateBeforeComAccess()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => VirtualBoxHostUpdateAgentExtensions.SetHostUpdateAgentChannel(null!, VirtualBoxHostUpdateAgentKind.Host, (VirtualBoxUpdateChannel)999));
        Assert.Throws<ArgumentNullException>(() => VirtualBoxHostUpdateAgentExtensions.SetHostUpdateAgentRepositoryUrl(null!, VirtualBoxHostUpdateAgentKind.Host, null!));
        Assert.Throws<ArgumentException>(() => VirtualBoxHostUpdateAgentExtensions.SetHostUpdateAgentRepositoryUrl(null!, VirtualBoxHostUpdateAgentKind.Host, "http://example.test/repository"));
        Assert.Throws<ArgumentException>(() => VirtualBoxHostUpdateAgentExtensions.SetHostUpdateAgentRepositoryUrl(null!, VirtualBoxHostUpdateAgentKind.Host, "not-a-url"));
        foreach (var name in new[] { "SetHostUpdateAgentEnabled", "SetHostUpdateAgentCheckFrequency", "SetHostUpdateAgentChannel", "SetHostUpdateAgentRepositoryUrl" })
        {
            var method = typeof(VirtualBoxHostUpdateAgentExtensions).GetMethods().Single(candidate => candidate.Name == name);
            Assert.Equal(typeof(void), method.ReturnType);
            Assert.Equal(typeof(VirtualBoxConnection), method.GetParameters()[0].ParameterType);
            Assert.Equal(typeof(VirtualBoxHostUpdateAgentKind), method.GetParameters()[1].ParameterType);
        }
    }

    private static void AssertUpdateAgentSetters(Type agentType, Type channelType)
    {
        var methods = agentType.GetMethods();
        Type SetterType(string name) => methods.Single(method => method.Name == name && method.GetParameters().Length == 1 && !method.GetParameters()[0].ParameterType.IsByRef).GetParameters()[0].ParameterType;
        Assert.Equal(typeof(int), SetterType("Enabled"));
        Assert.Equal(typeof(uint), SetterType("CheckFrequency"));
        Assert.Equal(channelType, SetterType("Channel"));
        Assert.Equal(typeof(IntPtr), SetterType("RepositoryURL"));
    }

    private static int[] GetEnumValues(Type enumType) => Enum.GetValues(enumType).Cast<object>().Select(value => Convert.ToInt32(value)).ToArray();

    [Fact]
    public void UpdateAgentSnapshotCopiesAndProtectsArrayProperties()
    {
        var dependencies = new System.Collections.Generic.List<string> { "Host" };
        var channels = new System.Collections.Generic.List<VirtualBoxUpdateChannel> { VirtualBoxUpdateChannel.Stable };
        var snapshot = new VirtualBoxUpdateAgentInfo("agent", 1, dependencies, "1.0", "https://download.invalid", "https://web.invalid", "notes", true, false, VirtualBoxUpdateState.Available, 24, VirtualBoxUpdateChannel.Stable, "https://repo.invalid", "2026-01-01T00:00:00Z", 2, true, channels);
        dependencies.Add("ExtensionPack");
        channels.Add(VirtualBoxUpdateChannel.WithBetas);
        Assert.Single(snapshot.DependsOn);
        Assert.Single(snapshot.SupportedChannels);
        Assert.Throws<NotSupportedException>(() => ((System.Collections.Generic.IList<string>)snapshot.DependsOn).Add("GuestAdditions"));
        Assert.Throws<NotSupportedException>(() => ((System.Collections.Generic.IList<VirtualBoxUpdateChannel>)snapshot.SupportedChannels).Add(VirtualBoxUpdateChannel.WithTesting));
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
