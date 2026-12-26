namespace VirtualBox.Runtime;

/// <summary>USB controller implementations supported by the VirtualBox Main API.</summary>
public enum VirtualBoxUsbControllerType
{
    OHCI = 1,
    EHCI = 2,
    XHCI = 3
}
