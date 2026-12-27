namespace VirtualBox.Runtime;

/// <summary>Immutable release-neutral metadata for a VirtualBox NAT network.</summary>
public sealed class VirtualBoxNatNetwork
{
    public VirtualBoxNatNetwork(string networkName, bool enabled, string network, string gateway,
        bool ipv6Enabled, string ipv6Prefix, bool advertiseDefaultIPv6RouteEnabled)
    {
        NetworkName = networkName ?? string.Empty;
        Enabled = enabled;
        Network = network ?? string.Empty;
        Gateway = gateway ?? string.Empty;
        IPv6Enabled = ipv6Enabled;
        IPv6Prefix = ipv6Prefix ?? string.Empty;
        AdvertiseDefaultIPv6RouteEnabled = advertiseDefaultIPv6RouteEnabled;
    }

    public string NetworkName { get; }
    public bool Enabled { get; }
    public string Network { get; }
    public string Gateway { get; }
    public bool IPv6Enabled { get; }
    public string IPv6Prefix { get; }
    public bool AdvertiseDefaultIPv6RouteEnabled { get; }
}
