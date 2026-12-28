using System;
using System.Linq;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxNatNetworkSurfaceTests
{
    [Fact]
    public void ModelExposesImmutableNatNetworkMetadata()
    {
        var properties = typeof(VirtualBoxNatNetwork).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        Assert.Equal(new[] { "AdvertiseDefaultIPv6RouteEnabled", "Enabled", "Gateway", "IPv6Enabled", "IPv6Prefix", "Network", "NetworkName" },
            properties.Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.All(properties, property => Assert.False(property.CanWrite));
    }

    [Fact]
    public void ConnectionExposesNatNetworkInventory()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetNatNetworks));
        Assert.NotNull(method);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxNatNetwork>), method!.ReturnType);
        Assert.Empty(method.GetParameters());
    }

    [Fact]
    public void NatNetworkModelPreservesAllSuppliedValues()
    {
        var network = new VirtualBoxNatNetwork("NatNetwork", true, "10.0.2.0/24", "10.0.2.1", true, "fd17:625c:f037:2::/64", true);
        Assert.Equal("NatNetwork", network.NetworkName);
        Assert.True(network.Enabled);
        Assert.Equal("10.0.2.0/24", network.Network);
        Assert.Equal("10.0.2.1", network.Gateway);
        Assert.True(network.IPv6Enabled);
        Assert.Equal("fd17:625c:f037:2::/64", network.IPv6Prefix);
        Assert.True(network.AdvertiseDefaultIPv6RouteEnabled);
    }
    [Fact]
    public void AllSupportedReleaseContractsExposeNatNetworkInventory()
    {
        AssertNatSurface(typeof(VirtualBox.Interop.V6_1_4.IVirtualBox), typeof(VirtualBox.Interop.V6_1_4.INATNetwork));
        AssertNatSurface(typeof(VirtualBox.Interop.V7_0_6.IVirtualBox), typeof(VirtualBox.Interop.V7_0_6.INATNetwork));
        AssertNatSurface(typeof(VirtualBox.Interop.V7_1_8.IVirtualBox), typeof(VirtualBox.Interop.V7_1_8.INATNetwork));
        AssertNatSurface(typeof(VirtualBox.Interop.V7_2_24.IVirtualBox), typeof(VirtualBox.Interop.V7_2_24.INATNetwork));
    }

    private static void AssertNatSurface(Type virtualBoxType, Type natNetworkType)
    {
        AssertOutGetter(virtualBoxType, "NATNetworks", typeof(IntPtr));
        AssertOutGetter(natNetworkType, "NetworkName", typeof(IntPtr));
        AssertOutGetter(natNetworkType, "Enabled", typeof(int));
        AssertOutGetter(natNetworkType, "Network", typeof(IntPtr));
        AssertOutGetter(natNetworkType, "Gateway", typeof(IntPtr));
        AssertOutGetter(natNetworkType, "IPv6Enabled", typeof(int));
        AssertOutGetter(natNetworkType, "IPv6Prefix", typeof(IntPtr));
        AssertOutGetter(natNetworkType, "AdvertiseDefaultIPv6RouteEnabled", typeof(int));
    }

    private static void AssertOutGetter(Type declaringType, string methodName, Type valueType)
    {
        var method = declaringType.GetMethod(methodName, new[] { valueType.MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }


    [Fact]
    public void NatNetworkLifecycleMethodsExposeExpectedSignatures()
    {
        AssertMethod(nameof(VirtualBoxConnection.CreateNatNetwork), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.RemoveNatNetwork), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.StartNatNetwork), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.StopNatNetwork), typeof(string));
        var configure = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.SetNatNetworkConfiguration));
        Assert.NotNull(configure);
        Assert.Equal(7, configure!.GetParameters().Length);
        Assert.Equal(typeof(string), configure.GetParameters()[0].ParameterType);
        Assert.All(configure.GetParameters().Skip(1).Where((_, index) => index is 0 or 2 or 4 or 5),
            parameter => Assert.Equal(typeof(bool?), parameter.ParameterType));
    }

    [Fact]
    public void NatNetworkLifecycleRejectsBlankNameBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.CreateNatNetwork(" "));
        Assert.Throws<ArgumentException>(() => connection.RemoveNatNetwork(" "));
        Assert.Throws<ArgumentException>(() => connection.StartNatNetwork(" "));
        Assert.Throws<ArgumentException>(() => connection.StopNatNetwork(" "));
        Assert.Throws<ArgumentException>(() => connection.SetNatNetworkConfiguration(" ", enabled: true));
    }

    private static void AssertMethod(string name, params Type[] parameterTypes)
    {
        var method = typeof(VirtualBoxConnection).GetMethod(name);
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(parameterTypes, method.GetParameters().Select(parameter => parameter.ParameterType));
    }

    [Fact]
    public void NatPortForwardMethodsExposeExpectedSignaturesAndProtocolValues()
    {
        AssertMethod(nameof(VirtualBoxConnection.AddNatPortForwardRule), typeof(string), typeof(string), typeof(VirtualBoxNatProtocol), typeof(bool), typeof(string), typeof(ushort), typeof(string), typeof(ushort));
        AssertMethod(nameof(VirtualBoxConnection.RemoveNatPortForwardRule), typeof(string), typeof(string), typeof(bool));
        Assert.Equal(0, (int)VirtualBoxNatProtocol.Udp);
        Assert.Equal(1, (int)VirtualBoxNatProtocol.Tcp);
    }

    [Fact]
    public void NatPortForwardMethodsValidateRuleNameAndProtocolBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.AddNatPortForwardRule("NatNetwork", " ", VirtualBoxNatProtocol.Tcp, false, "", 8080, "10.0.2.15", 80));
        Assert.Throws<ArgumentOutOfRangeException>(() => connection.AddNatPortForwardRule("NatNetwork", "web", (VirtualBoxNatProtocol)99, false, "", 8080, "10.0.2.15", 80));
        Assert.Throws<ArgumentException>(() => connection.RemoveNatPortForwardRule("NatNetwork", " ", false));
    }

    [Fact]
    public void NatPortForwardInventoryExposesReleaseAwareArrayContracts()
    {
        var inventory = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetNatPortForwardRules));
        Assert.NotNull(inventory);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxNatPortForwardRule>), inventory!.ReturnType);
        Assert.Equal(new[] { typeof(string) }, inventory.GetParameters().Select(parameter => parameter.ParameterType));
        foreach (var type in new[] { typeof(VirtualBox.Interop.V6_1_4.INATNetwork), typeof(VirtualBox.Interop.V7_0_6.INATNetwork), typeof(VirtualBox.Interop.V7_1_8.INATNetwork), typeof(VirtualBox.Interop.V7_2_24.INATNetwork) })
        {
            AssertOutGetter(type, "PortForwardRules4", typeof(IntPtr));
            AssertOutGetter(type, "PortForwardRules6", typeof(IntPtr));
        }
    }

    [Fact]
    public void NatPortForwardRuleParserSupportsIpv4AndBracketedIpv6Addresses()
    {
        var ipv4 = VirtualBoxNatPortForwardRule.Parse("web:tcp:[]:8080:[192.168.15.5]:80", false);
        Assert.Equal("web", ipv4.Name);
        Assert.Equal(VirtualBoxNatProtocol.Tcp, ipv4.Protocol);
        Assert.False(ipv4.IPv6);
        Assert.Equal(string.Empty, ipv4.HostIP);
        Assert.Equal((ushort)8080, ipv4.HostPort);
        Assert.Equal("192.168.15.5", ipv4.GuestIP);
        Assert.Equal((ushort)80, ipv4.GuestPort);

        var ipv6 = VirtualBoxNatPortForwardRule.Parse("ssh:udp:[2001:db8::1]:2222:[2001:db8::15]:22", true);
        Assert.True(ipv6.IPv6);
        Assert.Equal("2001:db8::1", ipv6.HostIP);
        Assert.Equal("2001:db8::15", ipv6.GuestIP);
        Assert.Equal(VirtualBoxNatProtocol.Udp, ipv6.Protocol);
        Assert.Equal("ssh:udp:[2001:db8::1]:2222:[2001:db8::15]:22", ipv6.RawRule);
    }

    [Fact]
    public void NatPortForwardRuleParserRejectsMalformedRecords()
    {
        Assert.Throws<ArgumentNullException>(() => VirtualBoxNatPortForwardRule.Parse(null!, false));
        Assert.Throws<FormatException>(() => VirtualBoxNatPortForwardRule.Parse("web:icmp:[]:80:[]:80", false));
        Assert.Throws<FormatException>(() => VirtualBoxNatPortForwardRule.Parse("web:tcp:[]:notaport:[]:80", false));
        Assert.Throws<FormatException>(() => VirtualBoxNatPortForwardRule.Parse("web:tcp:[::1:80:[]:80", true));
    }

}
