namespace VirtualBox.Runtime;

/// <summary>Release-neutral host network interface medium type.</summary>
public enum VirtualBoxHostNetworkInterfaceMediumType
{
    Unknown = 0,
    Ethernet = 1,
    PPP = 2,
    SLIP = 3
}

/// <summary>Release-neutral host network interface status.</summary>
public enum VirtualBoxHostNetworkInterfaceStatus
{
    Unknown = 0,
    Up = 1,
    Down = 2
}

/// <summary>Release-neutral host network interface type.</summary>
public enum VirtualBoxHostNetworkInterfaceType
{
    Invalid = 0,
    Bridged = 1,
    HostOnly = 2
}

/// <summary>Immutable metadata for a host network interface reported by VirtualBox.</summary>
public sealed class VirtualBoxHostNetworkInterface
{
    internal VirtualBoxHostNetworkInterface(
        string name, string shortName, string id, string networkName, bool dhcpEnabled, string ipAddress, string networkMask,
        bool ipv6Supported, string ipv6Address, uint ipv6NetworkMaskPrefixLength, string hardwareAddress,
        VirtualBoxHostNetworkInterfaceMediumType mediumType, VirtualBoxHostNetworkInterfaceStatus status,
        VirtualBoxHostNetworkInterfaceType interfaceType, bool wireless)
    {
        Name = name;
        ShortName = shortName;
        Id = id;
        NetworkName = networkName;
        DHCPEnabled = dhcpEnabled;
        IPAddress = ipAddress;
        NetworkMask = networkMask;
        IPv6Supported = ipv6Supported;
        IPv6Address = ipv6Address;
        IPv6NetworkMaskPrefixLength = ipv6NetworkMaskPrefixLength;
        HardwareAddress = hardwareAddress;
        MediumType = mediumType;
        Status = status;
        InterfaceType = interfaceType;
        Wireless = wireless;
    }

    public string Name { get; }
    public string ShortName { get; }
    /// <summary>Stable VirtualBox identifier for this host network interface.</summary>
    public string Id { get; }
    public string NetworkName { get; }
    public bool DHCPEnabled { get; }
    public string IPAddress { get; }
    public string NetworkMask { get; }
    public bool IPv6Supported { get; }
    public string IPv6Address { get; }
    public uint IPv6NetworkMaskPrefixLength { get; }
    public string HardwareAddress { get; }
    public VirtualBoxHostNetworkInterfaceMediumType MediumType { get; }
    public VirtualBoxHostNetworkInterfaceStatus Status { get; }
    public VirtualBoxHostNetworkInterfaceType InterfaceType { get; }
    public bool Wireless { get; }
}
