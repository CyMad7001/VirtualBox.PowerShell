using System.Collections.Generic;

namespace VirtualBox.Runtime;

/// <summary>Optional updates for a single VirtualBox network-adapter slot. Null values leave existing settings unchanged.</summary>
/// <remarks>String interface names may be set to an empty string to clear them. Enum-valued properties are accepted by name and validated against the connected release.</remarks>
public sealed class VirtualBoxNetworkAdapterConfiguration
{
    public string? AdapterType { get; set; }
    public bool? Enabled { get; set; }
    public string? MACAddress { get; set; }
    public string? AttachmentType { get; set; }
    public string? BridgedInterface { get; set; }
    public string? HostOnlyInterface { get; set; }
    public string? InternalNetwork { get; set; }
    public string? NATNetwork { get; set; }
    public string? GenericDriver { get; set; }
    public bool? CableConnected { get; set; }
    public string? PromiscuousModePolicy { get; set; }
    public bool? TraceEnabled { get; set; }
    public string? TraceFile { get; set; }
    public uint? BootPriority { get; set; }
    public string? BandwidthGroup { get; set; }
    public string? CloudNetwork { get; set; }
    public string? HostOnlyNetwork { get; set; }
    public uint? LineSpeed { get; set; }
    public IReadOnlyDictionary<string, string>? Properties { get; set; }

    internal bool HasChanges =>
        AdapterType is not null ||
        Enabled.HasValue ||
        MACAddress is not null ||
        AttachmentType is not null ||
        BridgedInterface is not null ||
        HostOnlyInterface is not null ||
        InternalNetwork is not null ||
        NATNetwork is not null ||
        GenericDriver is not null ||
        CableConnected.HasValue ||
        PromiscuousModePolicy is not null ||
        TraceEnabled.HasValue ||
        TraceFile is not null ||
        BootPriority.HasValue ||
        BandwidthGroup is not null ||
        CloudNetwork is not null ||
        HostOnlyNetwork is not null ||
        LineSpeed.HasValue ||
        (Properties is not null && Properties.Count > 0);
}
