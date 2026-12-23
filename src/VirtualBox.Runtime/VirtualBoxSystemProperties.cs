namespace VirtualBox.Runtime;

/// <summary>A release-neutral snapshot of VirtualBox guest limits and default settings.</summary>
public sealed class VirtualBoxSystemProperties
{
    internal VirtualBoxSystemProperties(uint minGuestRAM, uint maxGuestRAM, uint minGuestCPUCount,
        uint maxGuestCPUCount, uint maxGuestMonitors, string defaultMachineFolder, string defaultHardDiskFormat)
    {
        MinGuestRAM = minGuestRAM;
        MaxGuestRAM = maxGuestRAM;
        MinGuestCPUCount = minGuestCPUCount;
        MaxGuestCPUCount = maxGuestCPUCount;
        MaxGuestMonitors = maxGuestMonitors;
        DefaultMachineFolder = defaultMachineFolder;
        DefaultHardDiskFormat = defaultHardDiskFormat;
    }

    /// <summary>Minimum guest memory in megabytes.</summary>
    public uint MinGuestRAM { get; }
    /// <summary>Maximum guest memory in megabytes.</summary>
    public uint MaxGuestRAM { get; }
    public uint MinGuestCPUCount { get; }
    public uint MaxGuestCPUCount { get; }
    public uint MaxGuestMonitors { get; }
    public string DefaultMachineFolder { get; }
    public string DefaultHardDiskFormat { get; }
}
