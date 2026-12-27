namespace VirtualBox.Runtime;

/// <summary>Immutable configuration snapshot for a VirtualBox serial port slot.</summary>
public sealed class VirtualBoxMachineSerialPortConfiguration
{
    public VirtualBoxMachineSerialPortConfiguration(uint slot,bool enabled,uint ioAddress,uint irq,string hostMode,bool server,string path,string uartType)
    { Slot=slot;Enabled=enabled;IOAddress=ioAddress;IRQ=irq;HostMode=hostMode??string.Empty;Server=server;Path=path??string.Empty;UartType=uartType??string.Empty; }
    public uint Slot { get; }
    public bool Enabled { get; }
    public uint IOAddress { get; }
    public uint IRQ { get; }
    public string HostMode { get; }
    public bool Server { get; }
    public string Path { get; }
    public string UartType { get; }
}
