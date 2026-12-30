using System.Collections.Generic;

namespace VirtualBox.Runtime;

/// <summary>A release-neutral snapshot of the VirtualBox host hardware and operating system.</summary>
public sealed class VirtualBoxHost
{
    internal VirtualBoxHost(uint processorCount, uint processorOnlineCount, uint processorCoreCount, uint processorOnlineCoreCount,
        uint memorySize, uint memoryAvailable, string operatingSystem, string osVersion, long utcTime,
        IReadOnlyList<VirtualBoxHostPhysicalDrive>? hostDrives,
        IReadOnlyList<VirtualBoxHostAudioDevice>? audioDevices,
        IReadOnlyList<VirtualBoxHostVideoInputDevice> videoInputDevices,
        IReadOnlyList<VirtualBoxHostDrive> dvdDrives, IReadOnlyList<VirtualBoxHostDrive> floppyDrives,
        IReadOnlyList<string> nameServers, string domainName, IReadOnlyList<string> searchStrings)
    {
        ProcessorCount = processorCount;
        ProcessorOnlineCount = processorOnlineCount;
        ProcessorCoreCount = processorCoreCount;
        ProcessorOnlineCoreCount = processorOnlineCoreCount;
        MemorySize = memorySize;
        MemoryAvailable = memoryAvailable;
        OperatingSystem = operatingSystem;
        OSVersion = osVersion;
        UTCTime = utcTime;
        HostDrives = hostDrives is null ? null : new List<VirtualBoxHostPhysicalDrive>(hostDrives).AsReadOnly();
        AudioDevices = audioDevices is null ? null : new List<VirtualBoxHostAudioDevice>(audioDevices).AsReadOnly();
        VideoInputDevices = new List<VirtualBoxHostVideoInputDevice>(videoInputDevices).AsReadOnly();
        DVDDrives = new List<VirtualBoxHostDrive>(dvdDrives).AsReadOnly();
        FloppyDrives = new List<VirtualBoxHostDrive>(floppyDrives).AsReadOnly();
        NameServers = new List<string>(nameServers).AsReadOnly();
        DomainName = domainName;
        SearchStrings = new List<string>(searchStrings).AsReadOnly();
    }

    public uint ProcessorCount { get; }
    public uint ProcessorOnlineCount { get; }
    public uint ProcessorCoreCount { get; }
    public uint ProcessorOnlineCoreCount { get; }
    /// <summary>Total host memory in megabytes, as reported by VirtualBox.</summary>
    public uint MemorySize { get; }
    /// <summary>Available host memory in megabytes, as reported by VirtualBox.</summary>
    public uint MemoryAvailable { get; }
    public string OperatingSystem { get; }
    public string OSVersion { get; }
    /// <summary>Host UTC time in the VirtualBox API's 64-bit timestamp representation.</summary>
    public long UTCTime { get; }
    /// <summary>Immutable snapshots of physical host drives; null when the connected API release does not expose this member (VirtualBox 6.1).</summary>
    public IReadOnlyList<VirtualBoxHostPhysicalDrive>? HostDrives { get; }
    /// <summary>Immutable snapshots of host audio devices; null when the connected API release does not expose this member (VirtualBox 6.1).</summary>
    public IReadOnlyList<VirtualBoxHostAudioDevice>? AudioDevices { get; }
    /// <summary>Immutable snapshots of host video-input devices.</summary>
    public IReadOnlyList<VirtualBoxHostVideoInputDevice> VideoInputDevices { get; }
    /// <summary>Immutable snapshots of host DVD drives.</summary>
    public IReadOnlyList<VirtualBoxHostDrive> DVDDrives { get; }
    /// <summary>Immutable snapshots of host floppy drives.</summary>
    public IReadOnlyList<VirtualBoxHostDrive> FloppyDrives { get; }
    /// <summary>Immutable snapshot of the host DNS servers configured in VirtualBox.</summary>
    public IReadOnlyList<string> NameServers { get; }
    /// <summary>Host DNS domain name reported by VirtualBox.</summary>
    public string DomainName { get; }
    /// <summary>Immutable snapshot of the host DNS search suffixes configured in VirtualBox.</summary>
    public IReadOnlyList<string> SearchStrings { get; }
}
