namespace VirtualBox.Runtime;

/// <summary>Virtual hardware chipsets supported by the VirtualBox Main API.</summary>
public enum VirtualBoxChipsetType
{
    Null = 0,
    PIIX3 = 1,
    ICH9 = 2,
    /// <summary>Available from VirtualBox 7.1.8; not defined by the 6.1 or 7.0 contracts.</summary>
    ARMv8Virtual = 3
}

/// <summary>Network attachment modes accepted by VirtualBox system/platform capability queries.</summary>
public enum VirtualBoxNetworkAttachmentType
{
    Null = 0,
    NAT = 1,
    Bridged = 2,
    Internal = 3,
    HostOnly = 4,
    Generic = 5,
    NATNetwork = 6,
    Cloud = 7,
    /// <summary>Available from VirtualBox 7.0.6; not defined by the 6.1.4 contract.</summary>
    HostOnlyNetwork = 8
}
