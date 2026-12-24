namespace VirtualBox.Runtime;

/// <summary>Immutable configuration snapshot for one machine network adapter slot.</summary>
public sealed class VirtualBoxNetworkAdapter
{
    internal VirtualBoxNetworkAdapter(string adapterType, uint slot, bool enabled, string macAddress, string attachmentType, string bridgedInterface, string hostOnlyInterface, string internalNetwork, string natNetwork, string genericDriver, bool cableConnected, string promiscuousModePolicy, bool traceEnabled, string traceFile, uint bootPriority, string bandwidthGroup)
    {
        AdapterType = adapterType;
        Slot = slot;
        Enabled = enabled;
        MACAddress = macAddress;
        AttachmentType = attachmentType;
        BridgedInterface = bridgedInterface;
        HostOnlyInterface = hostOnlyInterface;
        InternalNetwork = internalNetwork;
        NATNetwork = natNetwork;
        GenericDriver = genericDriver;
        CableConnected = cableConnected;
        PromiscuousModePolicy = promiscuousModePolicy;
        TraceEnabled = traceEnabled;
        TraceFile = traceFile;
        BootPriority = bootPriority;
        BandwidthGroup = bandwidthGroup;
    }

    public string AdapterType { get; }
    public uint Slot { get; }
    public bool Enabled { get; }
    public string MACAddress { get; }
    public string AttachmentType { get; }
    public string BridgedInterface { get; }
    public string HostOnlyInterface { get; }
    public string InternalNetwork { get; }
    public string NATNetwork { get; }
    public string GenericDriver { get; }
    public bool CableConnected { get; }
    public string PromiscuousModePolicy { get; }
    public bool TraceEnabled { get; }
    public string TraceFile { get; }
    public uint BootPriority { get; }
    public string BandwidthGroup { get; }
    public string CloudNetwork { get; internal set; } = string.Empty;
    public string? HostOnlyNetwork { get; internal set; }
    public uint LineSpeed { get; internal set; }
}
