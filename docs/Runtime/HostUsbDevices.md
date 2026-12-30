# Host USB devices

`VirtualBoxConnection.GetHostUsbDevices()` returns immutable snapshots of USB devices currently visible to the VirtualBox host service. Each `VirtualBoxHostUsbDevice` includes the device identifier, vendor/product/revision IDs, manufacturer/product/serial strings, host address and port path, USB version and connection speed, remote status, backend/device information and current VirtualBox USB state.

The inventory is read-only: it does not capture, release, attach or detach USB devices. PowerShell exposes it through `Get-VBoxHostUsbDevice`, optionally accepting a `VirtualBoxConnection`; without one, it uses the module's default connection.

The implementation owns the `IHost.USBDevices` SAFEARRAY, releases each `IHostUSBDevice` reference and releases the `IHost` reference after copying metadata into managed snapshots.

## USB device sources

`VirtualBoxConnection.AddHostUSBDeviceSource(backend, id, address, propertyNames, propertyValues)` and `RemoveHostUSBDeviceSource(id)` map to `IHost.addUSBDeviceSource` and `IHost.removeUSBDeviceSource` in all four supported releases (6.1.4, 7.0.6, 7.1.8 and 7.2.24). The add operation marshals the three strings as BSTRs and the property name/value lists as owned SAFEARRAY(BSTR) values; the two lists must have equal lengths. All BSTR and SAFEARRAY handles are disposed after the synchronous COM call. The property arrays are retained for ABI completeness, although upstream XIDL currently documents them as unused.

The pinned XIDL does not define an `IHostUSBDeviceSource` interface or a source enumeration property, so these operations add/remove a source by its caller-supplied unique ID and do not expose a source inventory.

PowerShell exposes `Add-VBoxHostUsbDeviceSource` and `Remove-VBoxHostUsbDeviceSource`. Both support `-WhatIf` and `-Confirm` and use the current default connection when `-Connection` is omitted.

```powershell
Add-VBoxHostUsbDeviceSource -Backend 'usbip' -Id 'lab-host-01' -Address '192.0.2.20:3240'
Remove-VBoxHostUsbDeviceSource -Id 'lab-host-01'
```
