namespace VirtualBox.Runtime;

/// <summary>Immutable configuration snapshot for a VirtualBox parallel port slot.</summary>
public sealed class VirtualBoxMachineParallelPortConfiguration
{
    public VirtualBoxMachineParallelPortConfiguration(uint slot,bool enabled,uint ioBase,uint irq,string path)
    {Slot=slot;Enabled=enabled;IOBase=ioBase;IRQ=irq;Path=path??string.Empty;}
    public uint Slot { get; }
    public bool Enabled { get; }
    public uint IOBase { get; }
    public uint IRQ { get; }
    public string Path { get; }
}
