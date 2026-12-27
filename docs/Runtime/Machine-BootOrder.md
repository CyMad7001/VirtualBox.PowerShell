# Machine boot order

`VirtualBoxMachine.GetBootOrderDevice(position)` reads the boot device configured at a one-based position. `SetBootOrderDevice(position, device)` validates the device name against the active release's `DeviceType` enum and updates the order using the existing machine write-lock lifecycle.

PowerShell exposes `Get-VBoxMachineBootOrder` and `Set-VBoxMachineBootOrder`; the setter supports `-WhatIf` and `-Confirm`.

```powershell
$machine = Get-VBoxMachine -Name 'BuildAgent'
Get-VBoxMachineBootOrder -Machine $machine -Position 1
Set-VBoxMachineBootOrder -Machine $machine -Position 1 -Device HardDisk -WhatIf
```

The `IMachine.GetBootOrder` and `IMachine.SetBootOrder` signatures were verified across VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24.
