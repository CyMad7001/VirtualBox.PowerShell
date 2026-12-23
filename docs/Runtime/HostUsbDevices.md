# Host USB devices

`VirtualBoxConnection.GetHostUsbDevices()` returns immutable snapshots of USB devices currently visible to the VirtualBox host service. Each `VirtualBoxHostUsbDevice` includes the device identifier, vendor/product/revision IDs, manufacturer/product/serial strings, host address and port path, USB version and connection speed, remote status, backend/device information and current VirtualBox USB state.

The inventory is read-only: it does not capture, release, attach or detach USB devices. PowerShell exposes it through `Get-VBoxHostUsbDevice`, optionally accepting a `VirtualBoxConnection`; without one, it uses the module's default connection.

The implementation owns the `IHost.USBDevices` SAFEARRAY, releases each `IHostUSBDevice` reference and releases the `IHost` reference after copying metadata into managed snapshots.
