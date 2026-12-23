namespace VirtualBox.Runtime;

/// <summary>Immutable metadata for a host USB device visible to VirtualBox.</summary>
public sealed class VirtualBoxHostUsbDevice
{
    internal VirtualBoxHostUsbDevice(string id, ushort vendorId, ushort productId, ushort revision, string manufacturer, string product, string serialNumber, string address, ushort port, string portPath, ushort version, string speed, bool remote, string deviceInfo, string backend, string state)
    {
        Id = id;
        VendorId = vendorId;
        ProductId = productId;
        Revision = revision;
        Manufacturer = manufacturer;
        Product = product;
        SerialNumber = serialNumber;
        Address = address;
        Port = port;
        PortPath = portPath;
        Version = version;
        Speed = speed;
        Remote = remote;
        DeviceInfo = deviceInfo;
        Backend = backend;
        State = state;
    }

    public string Id { get; }
    public ushort VendorId { get; }
    public ushort ProductId { get; }
    public ushort Revision { get; }
    public string Manufacturer { get; }
    public string Product { get; }
    public string SerialNumber { get; }
    public string Address { get; }
    public ushort Port { get; }
    public string PortPath { get; }
    public ushort Version { get; }
    public string Speed { get; }
    public bool Remote { get; }
    public string DeviceInfo { get; }
    public string Backend { get; }
    public string State { get; }
}
