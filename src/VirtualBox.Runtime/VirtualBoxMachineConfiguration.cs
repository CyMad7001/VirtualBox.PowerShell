using System;

namespace VirtualBox.Runtime;

/// <summary>Release-neutral snapshot of common VirtualBox machine configuration and lifecycle metadata.</summary>
public sealed class VirtualBoxMachineConfiguration
{
    internal VirtualBoxMachineConfiguration(string hardwareVersion, string hardwareUuid, uint memoryBalloonSize, bool cpuHotPlugEnabled, bool pageFusionEnabled, uint cpuIdPortabilityLevel, uint snapshotCount, long lastStateChange, string stateFilePath, string logFolder)
    {
        HardwareVersion = hardwareVersion;
        HardwareUUID = hardwareUuid;
        MemoryBalloonSize = memoryBalloonSize;
        CPUHotPlugEnabled = cpuHotPlugEnabled;
        PageFusionEnabled = pageFusionEnabled;
        CPUIDPortabilityLevel = cpuIdPortabilityLevel;
        SnapshotCount = snapshotCount;
        LastStateChange = lastStateChange;
        StateFilePath = stateFilePath;
        LogFolder = logFolder;
    }

    /// <summary>Gets the virtual hardware compatibility version.</summary>
    public string HardwareVersion { get; }
    /// <summary>Gets the virtual hardware UUID.</summary>
    public string HardwareUUID { get; }
    /// <summary>Gets the guest memory balloon target, in megabytes.</summary>
    public uint MemoryBalloonSize { get; }
    /// <summary>Gets whether virtual CPU hot-plug is enabled.</summary>
    public bool CPUHotPlugEnabled { get; }
    /// <summary>Gets whether page fusion is enabled.</summary>
    public bool PageFusionEnabled { get; }
    /// <summary>Gets the CPUID portability level.</summary>
    public uint CPUIDPortabilityLevel { get; }
    /// <summary>Gets the number of snapshots in the machine's snapshot tree.</summary>
    public uint SnapshotCount { get; }
    /// <summary>Gets the UTC Unix timestamp of the last machine state change, in milliseconds.</summary>
    public long LastStateChange { get; }
    /// <summary>Gets the path to the saved-state file, if one exists.</summary>
    public string StateFilePath { get; }
    /// <summary>Gets the machine log directory.</summary>
    public string LogFolder { get; }
}
