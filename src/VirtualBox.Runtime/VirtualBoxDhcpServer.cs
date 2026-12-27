namespace VirtualBox.Runtime;

/// <summary>Immutable release-neutral metadata for a VirtualBox DHCP server.</summary>
public sealed class VirtualBoxDhcpServer
{
    internal VirtualBoxDhcpServer(string networkName, bool enabled, string ipAddress, string networkMask, string lowerIP, string upperIP)
    {
        NetworkName = networkName; Enabled = enabled; IPAddress = ipAddress;
        NetworkMask = networkMask; LowerIP = lowerIP; UpperIP = upperIP;
    }
    public string NetworkName { get; }
    public bool Enabled { get; }
    public string IPAddress { get; }
    public string NetworkMask { get; }
    public string LowerIP { get; }
    public string UpperIP { get; }
}
