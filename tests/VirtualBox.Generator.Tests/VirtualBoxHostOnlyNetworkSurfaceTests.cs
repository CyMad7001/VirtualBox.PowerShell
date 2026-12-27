using System;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxHostOnlyNetworkSurfaceTests
{
    [Fact]
    public void ModelExposesImmutableHostOnlyNetworkMetadata()
    {
        var properties = typeof(VirtualBoxHostOnlyNetwork).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        Assert.Equal(3, properties.Length);
        Assert.All(properties, property => Assert.False(property.CanWrite));
    }

    [Fact]
    public void ConnectionExposesHostOnlyNetworkInventoryAndMutationMethods()
    {
        var inventory = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetHostOnlyNetworks));
        Assert.NotNull(inventory);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxHostOnlyNetwork>), inventory!.ReturnType);
        Assert.Empty(inventory.GetParameters());
        AssertMethod(nameof(VirtualBoxConnection.CreateHostOnlyNetwork), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.RemoveHostOnlyNetwork), typeof(string));
        var configure = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.SetHostOnlyNetworkConfiguration));
        Assert.NotNull(configure);
        Assert.Equal(new[] { typeof(string), typeof(bool?), typeof(string) }, System.Linq.Enumerable.Select(configure!.GetParameters(), parameter => parameter.ParameterType));
    }

    [Fact]
    public void VirtualBox7ReleaseContractsExposeHostOnlyNetworkSurface()
    {
        AssertSurface(typeof(VirtualBox.Interop.V7_0_6.IVirtualBox), typeof(VirtualBox.Interop.V7_0_6.IHostOnlyNetwork));
        AssertSurface(typeof(VirtualBox.Interop.V7_1_8.IVirtualBox), typeof(VirtualBox.Interop.V7_1_8.IHostOnlyNetwork));
        AssertSurface(typeof(VirtualBox.Interop.V7_2_24.IVirtualBox), typeof(VirtualBox.Interop.V7_2_24.IHostOnlyNetwork));
        Assert.Null(typeof(VirtualBox.Interop.V6_1_4.IVirtualBox).GetMethod("HostOnlyNetworks"));
    }

    [Fact]
    public void HostOnlyConfigurationRejectsMissingSettingsBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.SetHostOnlyNetworkConfiguration("hostonly"));
        Assert.Throws<ArgumentException>(() => connection.CreateHostOnlyNetwork(" "));
        Assert.Throws<ArgumentException>(() => connection.RemoveHostOnlyNetwork(" "));
    }

    private static void AssertSurface(Type root, Type network)
    {
        AssertOut(root, "HostOnlyNetworks", typeof(IntPtr));
        AssertMethod(root, "CreateHostOnlyNetwork", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertMethod(root, "FindHostOnlyNetworkByName", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertMethod(root, "RemoveHostOnlyNetwork", typeof(IntPtr));
        AssertOut(network, "NetworkName", typeof(IntPtr));
        AssertMethod(network, "NetworkName", typeof(IntPtr));
        AssertOut(network, "Enabled", typeof(int));
        AssertMethod(network, "Enabled", typeof(int));
        AssertOut(network, "NetworkMask", typeof(IntPtr));
        AssertMethod(network, "NetworkMask", typeof(IntPtr));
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
