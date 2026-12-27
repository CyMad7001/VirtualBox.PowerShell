namespace VirtualBox.Runtime;

/// <summary>Immutable metadata for a VirtualBox host-only network.</summary>
public sealed class VirtualBoxHostOnlyNetwork
{
    public VirtualBoxHostOnlyNetwork(string networkName, bool enabled, string networkMask)
    {
        NetworkName = networkName ?? string.Empty;
        Enabled = enabled;
        NetworkMask = networkMask ?? string.Empty;
    }

    public string NetworkName { get; }
    public bool Enabled { get; }
    public string NetworkMask { get; }
}
