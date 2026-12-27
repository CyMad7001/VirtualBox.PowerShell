# Machine graphics configuration

`VirtualBoxMachine.GetGraphicsConfiguration()` returns an immutable snapshot containing the configured video memory size (VRAM, in MB) and virtual monitor count. `VRAMSize` and `SetVRAMSize(uint)` remain available directly on the machine wrapper. `MonitorCount` and `SetMonitorCount(uint)` add monitor configuration using the release-specific `IGraphicsAdapter` COM interface.

PowerShell exposes `Get-VBoxMachineGraphicsConfiguration` and `Set-VBoxMachineGraphicsConfiguration`. The setter supports `-WhatIf` and `-Confirm` and updates only explicitly bound settings.

```powershell
$machine = Get-VBoxMachine -Name 'BuildAgent'
Get-VBoxMachineGraphicsConfiguration -Machine $machine
Set-VBoxMachineGraphicsConfiguration -Machine $machine -MonitorCount 2 -VRAMSize 128 -WhatIf
```

The `IGraphicsAdapter.MonitorCount` getter and setter signatures were verified in VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24. COM interface pointers are adopted into disposable leases, and changes use the existing machine write-lock lifecycle when the VM is registered.
