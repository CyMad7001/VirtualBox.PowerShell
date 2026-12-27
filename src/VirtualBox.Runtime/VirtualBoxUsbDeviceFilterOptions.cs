namespace VirtualBox.Runtime;

/// <summary>Actions a host USB-device filter can take when a device matches.</summary>
public enum VirtualBoxUsbDeviceFilterAction
{
    Ignore = 1,
    Hold = 2
}

/// <summary>Configuration used to create and insert a host USB-device filter.</summary>
public sealed class VirtualBoxUsbDeviceFilterOptions
{
    /// <summary>Gets or sets the required filter name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Gets or sets whether the filter is active. Defaults to true.</summary>
    public bool Active { get; set; } = true;
    /// <summary>Gets or sets the action for a matching host USB device. Defaults to Hold.</summary>
    public VirtualBoxUsbDeviceFilterAction Action { get; set; } = VirtualBoxUsbDeviceFilterAction.Hold;
    /// <summary>Gets or sets the vendor-ID match expression; null leaves the VirtualBox default.</summary>
    public string? VendorId { get; set; }
    /// <summary>Gets or sets the product-ID match expression; null leaves the VirtualBox default.</summary>
    public string? ProductId { get; set; }
    /// <summary>Gets or sets the revision match expression.</summary>
    public string? Revision { get; set; }
    /// <summary>Gets or sets the manufacturer match expression.</summary>
    public string? Manufacturer { get; set; }
    /// <summary>Gets or sets the product match expression.</summary>
    public string? Product { get; set; }
    /// <summary>Gets or sets the serial-number match expression.</summary>
    public string? SerialNumber { get; set; }
    /// <summary>Gets or sets the USB port match expression.</summary>
    public string? Port { get; set; }
    /// <summary>Gets or sets the remote-device match expression.</summary>
    public string? Remote { get; set; }
    /// <summary>Gets or sets the masked USB-interface bit field.</summary>
    public uint MaskedInterfaces { get; set; }

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name))
            throw new System.ArgumentException("A non-empty host USB-device filter name is required.", nameof(Name));
        if (Action != VirtualBoxUsbDeviceFilterAction.Ignore && Action != VirtualBoxUsbDeviceFilterAction.Hold)
            throw new System.ArgumentOutOfRangeException(nameof(Action), Action, "A host USB filter action must be Ignore or Hold.");
    }
}
