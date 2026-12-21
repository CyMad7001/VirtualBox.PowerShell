using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using VirtualBox.Interop.V7_2_24;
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
    public void AutomationVariantUsesTheExpectedSixteenByteLayout()
    {
        Assert.Equal(16, Marshal.SizeOf<ComVariant>());
    }

    [Fact]
    public void FactoryExposesAllRegisteredVirtualBoxCoclasses()
    {
        var methods = typeof(VirtualBoxComFactory).GetMethods(BindingFlags.Public | BindingFlags.Static);
        Assert.Contains(methods, method => method.Name == "CreateVirtualBox" && method.ReturnType == typeof(IVirtualBox));
        Assert.Contains(methods, method => method.Name == "CreateSession" && method.ReturnType == typeof(ISession));
        Assert.Contains(methods, method => method.Name == "CreateVirtualBoxClient" && method.ReturnType == typeof(IVirtualBoxClient));
        Assert.Contains(methods, method => method.Name == "CreateVirtualBoxSDS" && method.ReturnType == typeof(IVirtualBoxSDS));
    }
}
