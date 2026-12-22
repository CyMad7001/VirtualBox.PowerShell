using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using VirtualBox.Interop.V7_2_24;
using VBox614 = VirtualBox.Interop.V6_1_4;
using VBox706 = VirtualBox.Interop.V7_0_6;
using VBox718 = VirtualBox.Interop.V7_1_8;
using VBox724 = VirtualBox.Interop.V7_2_4;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxInteropMetadataTests
{
    [Fact]
    public void GeneratedTypeLibraryIdentityMatchesVirtualBoxRelease()
    {
        Assert.Equal("7.2.24", VirtualBoxComMetadata.VirtualBoxVersion);
        Assert.Equal(Guid.Parse("d7569351-1750-46f0-936e-bd127d5bc264"), VirtualBoxComMetadata.TypeLibraryId);
        Assert.Equal(1, VirtualBoxComMetadata.TypeLibraryMajorVersion);
        Assert.Equal(3, VirtualBoxComMetadata.TypeLibraryMinorVersion);
    }

    [Fact]
    public void VirtualBoxInterfaceHasTheOfficialIidAndDualInterfaceMetadata()
    {
        Assert.Equal(Guid.Parse("2ce10519-3c09-45d8-a12d-e887786146b7"), typeof(IVirtualBox).GUID);
        Assert.True(typeof(IVirtualBox).IsImport);
        var interfaceType = typeof(IVirtualBox).GetCustomAttribute<InterfaceTypeAttribute>();
        Assert.NotNull(interfaceType);
        Assert.Equal(ComInterfaceType.InterfaceIsDual, interfaceType!.Value);
    }

    [Fact]
    public void AllPinnedReleasesExposeTheirExpectedVirtualBoxIid()
    {
        Assert.Equal(Guid.Parse("d0a0163f-e254-4e5b-a1f2-011cf991c38d"), typeof(VBox614.IVirtualBox).GUID);
        Assert.Equal(Guid.Parse("7682d5eb-f00e-44f1-8ca2-99d08b1cd607"), typeof(VBox706.IVirtualBox).GUID);
        Assert.Equal(Guid.Parse("d644ad1e-c501-4fc7-9ab6-aa6d763bc540"), typeof(VBox718.IVirtualBox).GUID);
        Assert.Equal(Guid.Parse("2ce10519-3c09-45d8-a12d-e887786146b7"), typeof(VBox724.IVirtualBox).GUID);
        Assert.Equal(Guid.Parse("2ce10519-3c09-45d8-a12d-e887786146b7"), typeof(IVirtualBox).GUID);
    }

    [Fact]
    public void SessionAndProgressIidsAreStableAcrossAllPinnedReleases()
    {
        var sessionId = typeof(VBox614.ISession).GUID;
        var progressId = typeof(VBox614.IProgress).GUID;
        Assert.Equal(sessionId, typeof(VBox706.ISession).GUID);
        Assert.Equal(sessionId, typeof(VBox718.ISession).GUID);
        Assert.Equal(sessionId, typeof(VBox724.ISession).GUID);
        Assert.Equal(sessionId, typeof(VirtualBox.Interop.V7_2_24.ISession).GUID);
        Assert.Equal(progressId, typeof(VBox706.IProgress).GUID);
        Assert.Equal(progressId, typeof(VBox718.IProgress).GUID);
        Assert.Equal(progressId, typeof(VBox724.IProgress).GUID);
        Assert.Equal(progressId, typeof(VirtualBox.Interop.V7_2_24.IProgress).GUID);
    }

    [Fact]
    public void MachineHostConsoleAndSystemPropertiesIidsAreStableFromSevenOneOnward()
    {
        Assert.Equal(typeof(VBox718.IMachine).GUID, typeof(VBox724.IMachine).GUID);
        Assert.Equal(typeof(VBox718.IMachine).GUID, typeof(IVirtualBox).Assembly.GetType("VirtualBox.Interop.V7_2_24.IMachine")!.GUID);
        Assert.Equal(typeof(VBox718.IConsole).GUID, typeof(VBox724.IConsole).GUID);
        Assert.Equal(typeof(VBox718.IConsole).GUID, typeof(VirtualBox.Interop.V7_2_24.IConsole).GUID);
        Assert.Equal(typeof(VBox718.IHost).GUID, typeof(VBox724.IHost).GUID);
        Assert.Equal(typeof(VBox718.IHost).GUID, typeof(VirtualBox.Interop.V7_2_24.IHost).GUID);
        Assert.Equal(typeof(VBox718.ISystemProperties).GUID, typeof(VBox724.ISystemProperties).GUID);
        Assert.Equal(typeof(VBox718.ISystemProperties).GUID, typeof(VirtualBox.Interop.V7_2_24.ISystemProperties).GUID);
    }

    [Fact]
    public void AutomationVariantUsesTheExpectedSixteenByteLayout()
    {
        Assert.Equal(16, Marshal.SizeOf<ComVariant>());
    }

    [Fact]
    public void FactoryExposesOnlyPublicRegisteredVirtualBoxCoclasses()
    {
        var methods = typeof(VirtualBoxComFactory).GetMethods(BindingFlags.Public | BindingFlags.Static);
        Assert.Contains(methods, method => method.Name == "CreateVirtualBox" && method.ReturnType == typeof(IVirtualBox));
        Assert.Contains(methods, method => method.Name == "CreateSession" && method.ReturnType == typeof(ISession));
        Assert.Contains(methods, method => method.Name == "CreateVirtualBoxClient" && method.ReturnType == typeof(IVirtualBoxClient));
        Assert.DoesNotContain(methods, method => method.Name == "CreateVirtualBoxSDS");
    }
}
