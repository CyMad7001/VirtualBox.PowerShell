namespace VirtualBox.Runtime;

/// <summary>Configuration for a machine-level USB device filter.</summary>
public sealed class VirtualBoxMachineUsbDeviceFilterOptions
{
    /// <summary>Gets or sets the required filter name.</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Gets or sets whether the filter is active. Defaults to true.</summary>
    public bool Active { get; set; } = true;
    /// <summary>Gets or sets the vendor-ID match expression.</summary>
    public string? VendorId { get; set; }
    /// <summary>Gets or sets the product-ID match expression.</summary>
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
            throw new System.ArgumentException("A non-empty machine USB-device filter name is required.", nameof(Name));
    }
}
