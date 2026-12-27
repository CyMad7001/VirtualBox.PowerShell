using System;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxCloudProviderSurfaceTests
{
    [Fact]
    public void ModelExposesImmutableProviderMetadataAndCapabilities()
    {
        var provider = new VirtualBoxCloudProvider("OCI", "Oracle Cloud Infrastructure", "oci",
            new[] { "DEFAULT", "PRODUCTION" }, new[] { "compartment", "region", "fingerprint" });
        Assert.Equal("OCI", provider.Id);
        Assert.Equal("Oracle Cloud Infrastructure", provider.Name);
        Assert.Equal("oci", provider.ShortName);
        Assert.Equal(new[] { "DEFAULT", "PRODUCTION" }, provider.ProfileNames);
        Assert.Equal(new[] { "compartment", "region", "fingerprint" }, provider.SupportedPropertyNames);
        Assert.IsAssignableFrom<System.Collections.Generic.IReadOnlyList<string>>(provider.ProfileNames);
        Assert.IsAssignableFrom<System.Collections.Generic.IReadOnlyList<string>>(provider.SupportedPropertyNames);
        Assert.Throws<NotSupportedException>(() => ((System.Collections.Generic.IList<string>)provider.ProfileNames)[0] = "changed");
    }

    [Fact]
    public void ConnectionExposesCloudProviderInventory()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetCloudProviders));
        Assert.NotNull(method);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxCloudProvider>), method!.ReturnType);
        Assert.Empty(method.GetParameters());
    }

    [Fact]
    public void VirtualBox7ReleaseContractsExposeCloudProviderInventory()
    {
        AssertSurface(typeof(VirtualBox.Interop.V6_1_4.IVirtualBox), typeof(VirtualBox.Interop.V6_1_4.ICloudProviderManager), typeof(VirtualBox.Interop.V6_1_4.ICloudProvider));
        AssertSurface(typeof(VirtualBox.Interop.V7_0_6.IVirtualBox), typeof(VirtualBox.Interop.V7_0_6.ICloudProviderManager), typeof(VirtualBox.Interop.V7_0_6.ICloudProvider));
        AssertSurface(typeof(VirtualBox.Interop.V7_1_8.IVirtualBox), typeof(VirtualBox.Interop.V7_1_8.ICloudProviderManager), typeof(VirtualBox.Interop.V7_1_8.ICloudProvider));
        AssertSurface(typeof(VirtualBox.Interop.V7_2_24.IVirtualBox), typeof(VirtualBox.Interop.V7_2_24.ICloudProviderManager), typeof(VirtualBox.Interop.V7_2_24.ICloudProvider));
    }

    private static void AssertSurface(Type root, Type manager, Type provider)
    {
        AssertOut(root, "CloudProviderManager", typeof(IntPtr));
        AssertOut(manager, "Providers", typeof(IntPtr));
        AssertOut(provider, "Name", typeof(IntPtr));
        AssertOut(provider, "ShortName", typeof(IntPtr));
        AssertOut(provider, "Id", typeof(IntPtr));
        AssertOut(provider, "ProfileNames", typeof(IntPtr));
        AssertOut(provider, "SupportedPropertyNames", typeof(IntPtr));
    }

    private static void AssertOut(Type declaringType, string name, Type valueType)
    {
        var method = declaringType.GetMethod(name, new[] { valueType.MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }
}
