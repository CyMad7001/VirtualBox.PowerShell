namespace VirtualBox.Runtime;

/// <summary>Immutable firmware configuration snapshot; nullable fields indicate settings not exposed by the active release.</summary>
public sealed class VirtualBoxMachineFirmwareConfiguration
{
    public VirtualBoxMachineFirmwareConfiguration(string? firmwareType,string bootMenuMode,bool acpiEnabled,bool ioApicEnabled,
        string? apicMode,long? timeOffset,bool? pxeDebugEnabled)
    {FirmwareType=firmwareType;BootMenuMode=bootMenuMode??string.Empty;ACPIEnabled=acpiEnabled;IOAPICEnabled=ioApicEnabled;APICMode=apicMode;TimeOffset=timeOffset;PXEDebugEnabled=pxeDebugEnabled;}
    public string? FirmwareType { get; }
    public string BootMenuMode { get; }
    public bool ACPIEnabled { get; }
    public bool IOAPICEnabled { get; }
    public string? APICMode { get; }
    public long? TimeOffset { get; }
    public bool? PXEDebugEnabled { get; }
}
