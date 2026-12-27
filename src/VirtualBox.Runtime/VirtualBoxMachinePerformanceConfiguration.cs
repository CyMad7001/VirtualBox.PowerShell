namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of VirtualBox machine CPU, memory ballooning, page fusion and I/O cache settings.</summary>
public sealed class VirtualBoxMachinePerformanceConfiguration
{
    public VirtualBoxMachinePerformanceConfiguration(bool cpuHotPlugEnabled, uint cpuExecutionCap,
        uint memoryBalloonSize, bool pageFusionEnabled, bool ioCacheEnabled, uint ioCacheSize)
    {
        CPUHotPlugEnabled = cpuHotPlugEnabled;
        CPUExecutionCap = cpuExecutionCap;
        MemoryBalloonSize = memoryBalloonSize;
        PageFusionEnabled = pageFusionEnabled;
        IOCacheEnabled = ioCacheEnabled;
        IOCacheSize = ioCacheSize;
    }

    public bool CPUHotPlugEnabled { get; }
    public uint CPUExecutionCap { get; }
    public uint MemoryBalloonSize { get; }
    public bool PageFusionEnabled { get; }
    public bool IOCacheEnabled { get; }
    public uint IOCacheSize { get; }
}
