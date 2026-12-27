namespace VirtualBox.Runtime;

/// <summary>A release-neutral snapshot of VirtualBox system limits and default settings.</summary>
public sealed class VirtualBoxSystemProperties
{
    internal VirtualBoxSystemProperties(uint minGuestRam, uint maxGuestRam, uint minGuestVram, uint maxGuestVram,
        long infoVDSize, long? freeDiskSpaceWarning, uint? freeDiskSpacePercentWarning, long? freeDiskSpaceError,
        uint? freeDiskSpacePercentError, uint logHistoryCount, uint minGuestCpuCount, uint maxGuestCpuCount,
        uint maxGuestMonitors, string defaultMachineFolder, string defaultHardDiskFormat, string loggingLevel,
        string vrdeAuthLibrary, string webServiceAuthLibrary, string defaultVrdeExtPack,
        string autostartDatabasePath, string defaultAdditionsIso, string defaultFrontend, string proxyUrl)
    {
        MinGuestRAM = minGuestRam;
        MaxGuestRAM = maxGuestRam;
        MinGuestVRAM = minGuestVram;
        MaxGuestVRAM = maxGuestVram;
        InfoVDSize = infoVDSize;
        FreeDiskSpaceWarning = freeDiskSpaceWarning;
        FreeDiskSpacePercentWarning = freeDiskSpacePercentWarning;
        FreeDiskSpaceError = freeDiskSpaceError;
        FreeDiskSpacePercentError = freeDiskSpacePercentError;
        LogHistoryCount = logHistoryCount;
        MinGuestCPUCount = minGuestCpuCount;
        MaxGuestCPUCount = maxGuestCpuCount;
        MaxGuestMonitors = maxGuestMonitors;
        DefaultMachineFolder = defaultMachineFolder;
        DefaultHardDiskFormat = defaultHardDiskFormat;
        LoggingLevel = loggingLevel;
        VRDEAuthLibrary = vrdeAuthLibrary;
        WebServiceAuthLibrary = webServiceAuthLibrary;
        DefaultVRDEExtPack = defaultVrdeExtPack;
        AutostartDatabasePath = autostartDatabasePath;
        DefaultAdditionsISO = defaultAdditionsIso;
        DefaultFrontend = defaultFrontend;
        ProxyURL = proxyUrl;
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
    /// <summary>Free disk-space warning threshold reported by VirtualBox, or null when the runtime returns E_NOTIMPL.</summary>
    public long? FreeDiskSpaceWarning { get; }
    /// <summary>Free disk-space warning percentage, or null when the runtime returns E_NOTIMPL.</summary>
    public uint? FreeDiskSpacePercentWarning { get; }
    /// <summary>Free disk-space error threshold reported by VirtualBox, or null when the runtime returns E_NOTIMPL.</summary>
    public long? FreeDiskSpaceError { get; }
    /// <summary>Free disk-space error percentage, or null when the runtime returns E_NOTIMPL.</summary>
    public uint? FreeDiskSpacePercentError { get; }
    public uint LogHistoryCount { get; }
    public uint MinGuestCPUCount { get; }
    public uint MaxGuestCPUCount { get; }
    public uint MaxGuestMonitors { get; }
    public string DefaultMachineFolder { get; }
    public string DefaultHardDiskFormat { get; }
    public string LoggingLevel { get; }
    public string VRDEAuthLibrary { get; }
    public string WebServiceAuthLibrary { get; }
    public string DefaultVRDEExtPack { get; }
    public string AutostartDatabasePath { get; }
    public string DefaultAdditionsISO { get; }
    public string DefaultFrontend { get; }
    public string ProxyURL { get; }
}
