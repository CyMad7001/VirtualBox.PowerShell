using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxManagedHostSurfaceTests
{
    [Fact]
    public void ConnectionExposesReleaseNeutralHostNetworkInterfaces()
    {
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxHostNetworkInterface>),
            typeof(VirtualBoxConnection).GetMethod("GetHostNetworkInterfaces")!.ReturnType);
        Assert.Equal(new[] { "Name", "ShortName", "NetworkName", "DHCPEnabled", "IPAddress", "NetworkMask", "IPv6Supported", "IPv6Address", "IPv6NetworkMaskPrefixLength", "HardwareAddress", "MediumType", "Status", "Wireless" },
            typeof(VirtualBoxHostNetworkInterface).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(1, (int)VirtualBoxHostNetworkInterfaceMediumType.Ethernet);
        Assert.Equal(1, (int)VirtualBoxHostNetworkInterfaceStatus.Up);
    }
}
