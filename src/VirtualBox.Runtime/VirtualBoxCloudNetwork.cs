namespace VirtualBox.Runtime;

/// <summary>Immutable metadata for a VirtualBox cloud network.</summary>
public sealed class VirtualBoxCloudNetwork
{
    public VirtualBoxCloudNetwork(string networkName, bool enabled, string provider, string profile, string networkId)
    {
        NetworkName = networkName ?? string.Empty;
        Enabled = enabled;
        Provider = provider ?? string.Empty;
        Profile = profile ?? string.Empty;
        NetworkId = networkId ?? string.Empty;
    }

    public string NetworkName { get; }
    public bool Enabled { get; }
    public string Provider { get; }
    public string Profile { get; }
    public string NetworkId { get; }
}
