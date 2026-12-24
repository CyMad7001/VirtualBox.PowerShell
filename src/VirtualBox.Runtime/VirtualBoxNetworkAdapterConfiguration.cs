namespace VirtualBox.Runtime;

/// <summary>Optional updates for a single VirtualBox network-adapter slot. Null values leave existing settings unchanged.</summary>
public sealed class VirtualBoxNetworkAdapterConfiguration
{
    public bool? Enabled { get; set; }
    public string? MACAddress { get; set; }
    public string? AttachmentType { get; set; }
    public bool? CableConnected { get; set; }
    public string? PromiscuousModePolicy { get; set; }
    public uint? BootPriority { get; set; }

    internal bool HasChanges =>
        Enabled.HasValue ||
        MACAddress is not null ||
        AttachmentType is not null ||
        CableConnected.HasValue ||
        PromiscuousModePolicy is not null ||
        BootPriority.HasValue;
}
