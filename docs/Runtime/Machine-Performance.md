# Machine performance configuration

`VirtualBoxMachine.GetPerformanceConfiguration()` returns an immutable snapshot of CPU hot-plug, CPU execution cap, memory balloon size, page fusion, and virtual disk I/O cache settings. The snapshot is read through the active release-specific `IMachine` interface.

The following setters use the machine write-lock lifecycle and persist configuration through the existing machine settings workflow:

- `SetCPUHotPlugEnabled(bool)`
- `SetCPUExecutionCap(uint)` — accepts 1–100 percent
- `SetMemoryBalloonSize(uint)` — megabytes
- `SetPageFusionEnabled(bool)`
- `SetIOCacheEnabled(bool)`
- `SetIOCacheSize(uint)` — megabytes

PowerShell provides `Get-VBoxMachinePerformanceConfiguration` and `Set-VBoxMachinePerformanceConfiguration`. The setter supports `-WhatIf` and `-Confirm`; only explicitly bound settings are changed.

```powershell
$machine = Get-VBoxMachine -Name 'BuildAgent'
Get-VBoxMachinePerformanceConfiguration -Machine $machine
Set-VBoxMachinePerformanceConfiguration -Machine $machine -CPUExecutionCap 80 -IOCacheEnabled $true -WhatIf
```

The COM getter and setter signatures for all six settings were verified against generated `IMachine` contracts for VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24.
