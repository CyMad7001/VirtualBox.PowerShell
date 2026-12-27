# Machine firmware configuration

`VirtualBoxMachine.GetFirmwareConfiguration()` returns an immutable snapshot of boot-menu mode, ACPI and IOAPIC settings, plus release-specific firmware properties. `SetFirmwareConfiguration` changes only supplied values and validates enum names against the selected release.

PowerShell exposes `Get-VBoxMachineFirmwareConfiguration` and `Set-VBoxMachineFirmwareConfiguration`; the setter supports `-WhatIf` and `-Confirm`.

```powershell
$machine = Get-VBoxMachine -Name 'BuildAgent'
Get-VBoxMachineFirmwareConfiguration -Machine $machine
Set-VBoxMachineFirmwareConfiguration -Machine $machine -ACPIEnabled $true -IOAPICEnabled $true -WhatIf
Set-VBoxMachineFirmwareConfiguration -Machine $machine -FirmwareType EFI -BootMenuMode MessageAndMenu -WhatIf
```

VirtualBox 6.1 and 7.0 expose legacy `IMachine.BIOSSettings` / `IBIOSSettings`, including APIC mode, time offset and PXE debug settings. VirtualBox 7.1 and 7.2 expose `IMachine.FirmwareSettings` / `IFirmwareSettings`, including firmware type and firmware boot-menu mode. Fields absent from a release are represented as null in the snapshot; setting an unsupported field throws `NotSupportedException` instead of silently ignoring it.
