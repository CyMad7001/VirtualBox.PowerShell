# Host USB-device filter management

The managed connection API supports host USB-device filter creation and removal on VirtualBox 6.1, 7.0, 7.1 and 7.2. Creation uses the generated release-matched `IHost` and `IHostUSBDeviceFilter` interfaces, configures the filter before insertion, and releases temporary COM references deterministically. The host collection owns the filter after successful insertion.

## Managed API

```csharp
using var connection = VirtualBoxConnection.Connect("7.2.24");
var filters = connection.GetHostUsbDeviceFilters();
var position = checked((uint)filters.Count);

connection.AddHostUsbDeviceFilter(new VirtualBoxUsbDeviceFilterOptions
{
    Name = "Capture development board",
    Active = true,
    Action = VirtualBoxUsbDeviceFilterAction.Hold,
    VendorId = "1234",
    ProductId = "5678",
    Manufacturer = "Example vendor",
    Product = "Development board",
    Remote = "no"
}, position);

// Remove by the current zero-based collection position.
connection.RemoveHostUsbDeviceFilter(position);
```

`Name` is required. `Active` defaults to true and `Action` defaults to `Hold`; `Ignore` is also supported. Vendor ID, product ID, revision, manufacturer, product, serial number, port and remote are VirtualBox match expressions. Null leaves the VirtualBox-created default unchanged. `MaskedInterfaces` is passed as the API's unsigned bit field. The insertion and removal positions are zero-based; enumerate the host filters again before removing by position if other actors may change the collection.

## PowerShell

```powershell
$connection = Connect-VirtualBox
$position = @(Get-VBoxHostUsbDeviceFilter -Connection $connection).Count

Add-VBoxHostUsbDeviceFilter -Connection $connection -Name 'Capture development board' `
    -Position $position -Action Hold -VendorId '1234' -ProductId '5678' `
    -Manufacturer 'Example vendor' -Product 'Development board' -Remote no

# Re-enumerate before removal to account for changes made by other processes.
$filters = @(Get-VBoxHostUsbDeviceFilter -Connection $connection)
$index = [array]::FindIndex($filters, [Predicate[object]]{ param($filter) $filter.Name -eq 'Capture development board' })
if ($index -ge 0) {
    Remove-VBoxHostUsbDeviceFilter -Connection $connection -Position ([uint32]$index)
}
```

Both mutation commands support `-WhatIf` and `-Confirm`. Removal has high confirmation impact because it changes host USB capture behavior. The PowerShell command returns the current filter snapshot after a successful change.

The current read-only snapshot reports the common `IUSBDeviceFilter` fields; exposing the host-specific `IHostUSBDeviceFilter.Action` value in that snapshot remains follow-up work. The action is nevertheless set explicitly during creation, and the managed options contract validates it.
