using System;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxCloudNetworkSurfaceTests
{
    [Fact]
    public void ModelExposesImmutableCloudNetworkMetadata()
    {
        var properties = typeof(VirtualBoxCloudNetwork).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        Assert.Equal(5, properties.Length);
        Assert.All(properties, property => Assert.False(property.CanWrite));
    }

    [Fact]
    public void ConnectionExposesCloudNetworkInventoryAndMutators()
    {
        var inventory = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetCloudNetworks));
        Assert.NotNull(inventory);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxCloudNetwork>), inventory!.ReturnType);
        Assert.Empty(inventory.GetParameters());
        AssertMethod(nameof(VirtualBoxConnection.CreateCloudNetwork), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.RemoveCloudNetwork), typeof(string));
        var configure = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.SetCloudNetworkConfiguration));
        Assert.NotNull(configure);
        Assert.Equal(new[] { typeof(string), typeof(bool?), typeof(string), typeof(string), typeof(string) }, System.Linq.Enumerable.Select(configure!.GetParameters(), parameter => parameter.ParameterType));
    }

    [Fact]
    public void VirtualBox7ReleaseContractsExposeCloudNetworkSurface()
    {
        AssertSurface(typeof(VirtualBox.Interop.V6_1_4.IVirtualBox), typeof(VirtualBox.Interop.V6_1_4.ICloudNetwork));
        AssertSurface(typeof(VirtualBox.Interop.V7_0_6.IVirtualBox), typeof(VirtualBox.Interop.V7_0_6.ICloudNetwork));
        AssertSurface(typeof(VirtualBox.Interop.V7_1_8.IVirtualBox), typeof(VirtualBox.Interop.V7_1_8.ICloudNetwork));
        AssertSurface(typeof(VirtualBox.Interop.V7_2_24.IVirtualBox), typeof(VirtualBox.Interop.V7_2_24.ICloudNetwork));
    }

    [Fact]
    public void CloudNetworkConfigurationRejectsMissingSettingsBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.SetCloudNetworkConfiguration("cloud"));
        Assert.Throws<ArgumentException>(() => connection.CreateCloudNetwork(" "));
        Assert.Throws<ArgumentException>(() => connection.RemoveCloudNetwork(" "));
    }

    private static void AssertSurface(Type root, Type network)
    {
        AssertOut(root, "CloudNetworks", typeof(IntPtr));
        AssertMethod(root, "CreateCloudNetwork", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertMethod(root, "FindCloudNetworkByName", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertMethod(root, "RemoveCloudNetwork", typeof(IntPtr));
        AssertOut(network, "NetworkName", typeof(IntPtr));
        AssertMethod(network, "NetworkName", typeof(IntPtr));
        AssertOut(network, "Enabled", typeof(int));
        AssertMethod(network, "Enabled", typeof(int));
        AssertOut(network, "Provider", typeof(IntPtr));
        AssertMethod(network, "Provider", typeof(IntPtr));
        AssertOut(network, "Profile", typeof(IntPtr));
        AssertMethod(network, "Profile", typeof(IntPtr));
        AssertOut(network, "NetworkId", typeof(IntPtr));
        AssertMethod(network, "NetworkId", typeof(IntPtr));
    }

    private static void AssertOut(Type declaringType, string name, Type valueType)
    {
        var method = declaringType.GetMethod(name, new[] { valueType.MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    private static void AssertMethod(Type declaringType, string name, params Type[] parameters)
    {
        var method = declaringType.GetMethod(name, parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    private static void AssertMethod(string name, params Type[] parameters)
    {
        var method = typeof(VirtualBoxConnection).GetMethod(name);
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(parameters, System.Linq.Enumerable.Select(method.GetParameters(), parameter => parameter.ParameterType));
    }
}
