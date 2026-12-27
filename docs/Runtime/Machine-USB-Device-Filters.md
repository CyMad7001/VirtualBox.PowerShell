# Machine USB-device filter management

Machine USB filters are configured through the official `IMachine.USBDeviceFilters` → `IUSBDeviceFilters` collection contract. The collection owns create, insert, update-through-filter-properties, and remove operations; its `DeviceFilters` property returns the SAFEARRAY of `IUSBDeviceFilter` snapshots. This is distinct from host filters, which are managed directly through `IHost` and use `IHostUSBDeviceFilter.Action`.

The runtime implements machine filter create, enumerate, update-in-place and remove for VirtualBox 6.1, 7.0, 7.1 and 7.2. Registered machines use the existing write-locked session path and are saved automatically. For an unregistered machine, call `SaveSettings()` after applying changes.

## Managed API

```csharp
using var connection = VirtualBoxConnection.Connect("7.2.24");
using var machine = connection.GetMachine("{machine-id}");

var position = checked((uint)machine.GetUsbDeviceFilters().Count);
machine.AddUsbDeviceFilter(new VirtualBoxMachineUsbDeviceFilterOptions
{
    Name = "Capture development board",
    Active = true,
    VendorId = "1234",
    ProductId = "5678",
    Manufacturer = "Example vendor",
    Product = "Development board",
    Remote = "no"
}, position);

machine.UpdateUsbDeviceFilter(position, new VirtualBoxMachineUsbDeviceFilterOptions
{
    Name = "Capture development board",
    Active = false,
    Manufacturer = "Updated vendor name",
    MaskedInterfaces = 1
});

machine.RemoveUsbDeviceFilter(position);
```

Positions are zero-based. `Name` is required. `Active` defaults to true. Vendor ID, product ID, revision, manufacturer, product, serial number, port and remote are VirtualBox match expressions. Null optional match expressions leave their existing values unchanged during update; pass an empty string to clear a match. `MaskedInterfaces` is assigned on each update and defaults to zero. Machine filters have no host-only `Action` property.

## PowerShell

```powershell
$machine = Get-VBoxMachine -Name 'Development VM'
$filters = @(Get-VBoxMachineUsbDeviceFilter -Machine $machine)
$position = $filters.Count

Add-VBoxMachineUsbDeviceFilter -Machine $machine -Name 'Capture development board' `
    -Position $position -Active $true -VendorId '1234' -ProductId '5678' `
    -Manufacturer 'Example vendor' -Product 'Development board' -Remote no

Set-VBoxMachineUsbDeviceFilter -Machine $machine -Position $position `
    -Name 'Capture development board' -Active $false `
    -Manufacturer 'Updated vendor name' -MaskedInterfaces 1

Remove-VBoxMachineUsbDeviceFilter -Machine $machine -Position $position
```

`Add-VBoxMachineUsbDeviceFilter`, `Set-VBoxMachineUsbDeviceFilter` and `Remove-VBoxMachineUsbDeviceFilter` support `-WhatIf` and `-Confirm`. Removal has high confirmation impact. Each command returns the current machine filter snapshot after a successful change.
