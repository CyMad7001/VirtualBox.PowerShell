namespace VirtualBox.Runtime;

/// <summary>A release-neutral snapshot of VirtualBox guest limits and default settings.</summary>
public sealed class VirtualBoxSystemProperties
{
    internal VirtualBoxSystemProperties(uint minGuestRam, uint maxGuestRam, uint minGuestVram, uint maxGuestVram,
        long infoVDSize, uint minGuestCpuCount, uint maxGuestCpuCount, uint maxGuestMonitors,
        string defaultMachineFolder, string defaultHardDiskFormat)
    {
        MinGuestRAM = minGuestRam;
        MaxGuestRAM = maxGuestRam;
        MinGuestVRAM = minGuestVram;
        MaxGuestVRAM = maxGuestVram;
        InfoVDSize = infoVDSize;
        MinGuestCPUCount = minGuestCpuCount;
        MaxGuestCPUCount = maxGuestCpuCount;
        MaxGuestMonitors = maxGuestMonitors;
        DefaultMachineFolder = defaultMachineFolder;
        DefaultHardDiskFormat = defaultHardDiskFormat;
    }

    /// <summary>Minimum guest memory in megabytes.</summary>
    public uint MinGuestRAM { get; }
    /// <summary>Maximum guest memory in megabytes.</summary>
    public uint MaxGuestRAM { get; }
    /// <summary>Minimum guest video memory in megabytes.</summary>
    public uint MinGuestVRAM { get; }
    /// <summary>Maximum guest video memory in megabytes.</summary>
    public uint MaxGuestVRAM { get; }
    /// <summary>Virtual disk information size reported by VirtualBox.</summary>
    public long InfoVDSize { get; }
    public uint MinGuestCPUCount { get; }
    public uint MaxGuestCPUCount { get; }
    public uint MaxGuestMonitors { get; }
    public string DefaultMachineFolder { get; }
    public string DefaultHardDiskFormat { get; }
}
