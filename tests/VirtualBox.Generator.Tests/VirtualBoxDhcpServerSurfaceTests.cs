using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxDhcpServerSurfaceTests
{
    [Fact]
    public void ManagedSnapshotExposesDhcpServerConfiguration() => Assert.Equal(
        new[] { "NetworkName", "Enabled", "IPAddress", "NetworkMask", "LowerIP", "UpperIP" },
        typeof(VirtualBoxDhcpServer).GetProperties().Select(property => property.Name).ToArray());

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void ComContractExposesDhcpServerInventory(string release)
    {
        var root = GetRootContract(release); var server = GetDhcpServerContract(release);
        AssertComInterface(root); AssertComInterface(server);
        AssertOutParameter(root, "DHCPServers", typeof(IntPtr));
        AssertOutParameter(server, "NetworkName", typeof(IntPtr));
        AssertOutParameter(server, "Enabled", typeof(int));
        AssertOutParameter(server, "IPAddress", typeof(IntPtr));
        AssertOutParameter(server, "NetworkMask", typeof(IntPtr));
        AssertOutParameter(server, "LowerIP", typeof(IntPtr));
        AssertOutParameter(server, "UpperIP", typeof(IntPtr));
    }

    private static Type GetRootContract(string release) => release switch
    {
        "6.1.4" => typeof(VirtualBox.Interop.V6_1_4.IVirtualBox),
        "7.0.6" => typeof(VirtualBox.Interop.V7_0_6.IVirtualBox),
        "7.1.8" => typeof(VirtualBox.Interop.V7_1_8.IVirtualBox),
        "7.2.24" => typeof(VirtualBox.Interop.V7_2_24.IVirtualBox),
        _ => throw new ArgumentOutOfRangeException(nameof(release), release, null)
    };
    private static Type GetDhcpServerContract(string release) => release switch
    {
        "6.1.4" => typeof(VirtualBox.Interop.V6_1_4.IDHCPServer),
        "7.0.6" => typeof(VirtualBox.Interop.V7_0_6.IDHCPServer),
        "7.1.8" => typeof(VirtualBox.Interop.V7_1_8.IDHCPServer),
        "7.2.24" => typeof(VirtualBox.Interop.V7_2_24.IDHCPServer),
        _ => throw new ArgumentOutOfRangeException(nameof(release), release, null)
    };
    private static void AssertComInterface(Type contract)
    {
        Assert.True(contract.IsInterface); Assert.NotEqual(Guid.Empty, contract.GUID);
        Assert.NotNull(contract.GetCustomAttribute<ComImportAttribute>());
    }
    private static void AssertOutParameter(Type contract, string methodName, Type parameterType)
    {
        var method = contract.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public, null,
            new[] { parameterType.MakeByRefType() }, null);
        Assert.NotNull(method); Assert.Equal(typeof(int), method!.ReturnType);
        var parameter = Assert.Single(method.GetParameters()); Assert.True(parameter.IsOut);
        Assert.Equal(parameterType.MakeByRefType(), parameter.ParameterType);
    }
}
