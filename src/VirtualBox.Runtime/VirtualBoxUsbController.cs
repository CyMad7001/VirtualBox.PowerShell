namespace VirtualBox.Runtime;

/// <summary>Immutable metadata for a machine USB controller.</summary>
public sealed class VirtualBoxUsbController
{
    internal VirtualBoxUsbController(string name, string type, ushort usbStandard)
    {
        Name = name;
        Type = type;
        UsbStandard = usbStandard;
    }

    public string Name { get; }
    public string Type { get; }

    /// <summary>Gets the USB specification version as the numeric value exposed by VirtualBox (for example, 0x0200 for USB 2.0).</summary>
    public ushort UsbStandard { get; }
}
