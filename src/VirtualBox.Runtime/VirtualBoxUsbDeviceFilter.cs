namespace VirtualBox.Runtime;

/// <summary>Immutable metadata for a VirtualBox host or machine USB-device filter.</summary>
public sealed class VirtualBoxUsbDeviceFilter
{
    internal VirtualBoxUsbDeviceFilter(string name, bool active, string vendorId, string productId, string revision, string manufacturer, string product, string serialNumber, string port, string remote, uint maskedInterfaces, VirtualBoxUsbDeviceFilterAction? action = null)
    {
        Name = name;
        Active = active;
        VendorId = vendorId;
        ProductId = productId;
        Revision = revision;
        Manufacturer = manufacturer;
        Product = product;
        SerialNumber = serialNumber;
        Port = port;
        Remote = remote;
        MaskedInterfaces = maskedInterfaces;
        Action = action;
    }

    public string Name { get; }
    public bool Active { get; }
    public string VendorId { get; }
    public string ProductId { get; }
    public string Revision { get; }
    public string Manufacturer { get; }
    public string Product { get; }
    public string SerialNumber { get; }
    public string Port { get; }
    public string Remote { get; }
    public uint MaskedInterfaces { get; }
    /// <summary>Host-only action applied when a device matches; null for machine USB filters.</summary>
    public VirtualBoxUsbDeviceFilterAction? Action { get; }
}
