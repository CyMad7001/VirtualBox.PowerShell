namespace VirtualBox.Runtime;

/// <summary>An immutable snapshot of a host optical or floppy drive represented by a VirtualBox medium.</summary>
public sealed class VirtualBoxHostDrive
{
    internal VirtualBoxHostDrive(string id, string location, string name, string format,
        VirtualBoxDeviceType deviceType, VirtualBoxMediumType mediumType, VirtualBoxMediumState mediumState,
        long size, long logicalSize, bool isReadOnly)
    {
        Id = id;
        Location = location;
        Name = name;
        Format = format;
        DeviceType = deviceType;
        MediumType = mediumType;
        MediumState = mediumState;
        Size = size;
        LogicalSize = logicalSize;
        IsReadOnly = isReadOnly;
    }

    /// <summary>Gets the VirtualBox medium identifier.</summary>
    public string Id { get; }
    /// <summary>Gets the host device location reported by VirtualBox.</summary>
    public string Location { get; }
    /// <summary>Gets the host drive name.</summary>
    public string Name { get; }
    /// <summary>Gets the medium format.</summary>
    public string Format { get; }
    /// <summary>Gets the device type (DVD or floppy).</summary>
    public VirtualBoxDeviceType DeviceType { get; }
    /// <summary>Gets the VirtualBox medium type.</summary>
    public VirtualBoxMediumType MediumType { get; }
    /// <summary>Gets the current VirtualBox medium state.</summary>
    public VirtualBoxMediumState MediumState { get; }
    /// <summary>Gets the medium size in bytes.</summary>
    public long Size { get; }
    /// <summary>Gets the logical medium size in bytes.</summary>
    public long LogicalSize { get; }
    /// <summary>Gets whether the host medium is read-only.</summary>
    public bool IsReadOnly { get; }
}
