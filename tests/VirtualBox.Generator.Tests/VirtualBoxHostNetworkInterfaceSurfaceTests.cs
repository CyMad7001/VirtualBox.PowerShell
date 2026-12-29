using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxHostNetworkInterfaceSurfaceTests
{
    [Fact]
    public void ManagedSnapshotExposesStableIdentityAndInterfaceType()
    {
        Assert.Equal(
            new[]
            {
                "Name", "ShortName", "Id", "NetworkName", "DHCPEnabled", "IPAddress", "NetworkMask",
                "IPv6Supported", "IPv6Address", "IPv6NetworkMaskPrefixLength", "HardwareAddress",
                "MediumType", "Status", "InterfaceType", "Wireless"
            },
            typeof(VirtualBoxHostNetworkInterface).GetProperties().Select(property => property.Name).ToArray());

        Assert.Equal(0, (int)VirtualBoxHostNetworkInterfaceType.Invalid);
        Assert.Equal(1, (int)VirtualBoxHostNetworkInterfaceType.Bridged);
        Assert.Equal(2, (int)VirtualBoxHostNetworkInterfaceType.HostOnly);
    }

    [Fact]
    public void ConnectionExposesStaticIpv4ConfigurationByStableInterfaceId()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.SetHostOnlyNetworkInterfaceIPv4));
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(new[] { typeof(string), typeof(string), typeof(string) },
            method.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
        AssertConnectionMethod(nameof(VirtualBoxConnection.SetHostOnlyNetworkInterfaceIPv6), typeof(string), typeof(string), typeof(uint));
        AssertConnectionMethod(nameof(VirtualBoxConnection.EnableHostOnlyNetworkInterfaceDHCP), typeof(string));
        AssertConnectionMethod(nameof(VirtualBoxConnection.RediscoverHostOnlyNetworkInterfaceDHCP), typeof(string));
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void ComContractExposesStableIdAndInterfaceType(string release)
    {
        var contract = GetContract(release);
        Assert.True(contract.IsInterface);
        Assert.NotEqual(Guid.Empty, contract.GUID);
        Assert.NotNull(contract.GetCustomAttribute<ComImportAttribute>());
        AssertOutParameter(contract, "Id", typeof(IntPtr));

        var interfaceType = release switch
        {
            "6.1.4" => typeof(VirtualBox.Interop.V6_1_4.HostNetworkInterfaceType),
            "7.0.6" => typeof(VirtualBox.Interop.V7_0_6.HostNetworkInterfaceType),
            "7.1.8" => typeof(VirtualBox.Interop.V7_1_8.HostNetworkInterfaceType),
            "7.2.24" => typeof(VirtualBox.Interop.V7_2_24.HostNetworkInterfaceType),
            _ => throw new ArgumentOutOfRangeException(nameof(release), release, null)
        };

        AssertOutParameter(contract, "InterfaceType", interfaceType);
        Assert.Equal(1, Convert.ToInt32(Enum.Parse(interfaceType, "Bridged")));
        Assert.Equal(2, Convert.ToInt32(Enum.Parse(interfaceType, "HostOnly")));
    }

    private static void AssertConnectionMethod(string name, params Type[] parameterTypes)
    {
        var method = typeof(VirtualBoxConnection).GetMethod(name);
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(parameterTypes, method.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
    }

    private static Type GetContract(string release) => release switch
    {
        "6.1.4" => typeof(VirtualBox.Interop.V6_1_4.IHostNetworkInterface),
        "7.0.6" => typeof(VirtualBox.Interop.V7_0_6.IHostNetworkInterface),
        "7.1.8" => typeof(VirtualBox.Interop.V7_1_8.IHostNetworkInterface),
        "7.2.24" => typeof(VirtualBox.Interop.V7_2_24.IHostNetworkInterface),
        _ => throw new ArgumentOutOfRangeException(nameof(release), release, null)
    };

    private static void AssertOutParameter(Type contract, string methodName, Type parameterType)
    {
        var method = contract.GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.Public,
            binder: null,
            types: new[] { parameterType.MakeByRefType() },
            modifiers: null);

        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
        var parameter = Assert.Single(method.GetParameters());
        Assert.True(parameter.IsOut);
        Assert.Equal(parameterType.MakeByRefType(), parameter.ParameterType);
    }
}
