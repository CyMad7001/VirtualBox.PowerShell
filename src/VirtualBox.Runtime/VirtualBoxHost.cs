namespace VirtualBox.Runtime;

/// <summary>A release-neutral snapshot of the VirtualBox host hardware and operating system.</summary>
public sealed class VirtualBoxHost
{
    internal VirtualBoxHost(uint processorCount, uint processorOnlineCount, uint processorCoreCount, uint processorOnlineCoreCount,
        uint memorySize, uint memoryAvailable, string operatingSystem, string osVersion, long utcTime)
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
}
