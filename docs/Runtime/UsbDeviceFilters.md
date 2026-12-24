# USB device filters

`VirtualBoxConnection.GetHostUsbDeviceFilters()` and `VirtualBoxMachine.GetUsbDeviceFilters()` return immutable snapshots of the configured host and per-machine USB filters. A snapshot includes the filter name and active state, vendor/product/revision match patterns, manufacturer/product/serial/port/remote patterns and the masked-interface bit field. Pattern fields are preserved as returned by VirtualBox; they are not parsed or normalized.

PowerShell exposes these inventories through `Get-VBoxHostUsbDeviceFilter` and `Get-VBoxMachineUsbDeviceFilter`. Both are read-only and do not create, remove, reorder or change filter settings.

The implementation owns each returned SAFEARRAY, releases every `IUSBDeviceFilter` COM reference and releases the host object after host filter enumeration.
