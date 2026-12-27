namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of configured virtual display resources.</summary>
public sealed class VirtualBoxMachineGraphicsConfiguration
{
    public VirtualBoxMachineGraphicsConfiguration(uint vramSize, uint monitorCount)
    {
        VRAMSize = vramSize;
        MonitorCount = monitorCount;
    }

    public uint VRAMSize { get; }
    public uint MonitorCount { get; }
}
