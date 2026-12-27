# Machine parallel ports

`VirtualBoxMachine.GetParallelPortConfiguration(slot)` returns an immutable snapshot containing slot, enabled state, I/O base, IRQ and path. `SetParallelPortConfiguration` updates only the non-null settings.

PowerShell exposes `Get-VBoxMachineParallelPort` and `Set-VBoxMachineParallelPort`; the setter supports `-WhatIf` and `-Confirm`.

```powershell
$machine = Get-VBoxMachine -Name 'BuildAgent'
Get-VBoxMachineParallelPort -Machine $machine -Slot 0
Set-VBoxMachineParallelPort -Machine $machine -Slot 0 -Enabled $true -Path 'LPT1' -WhatIf
```

The `IMachine.GetParallelPort` and `IParallelPort` getter/setter signatures are identical in VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24. Owned BSTR paths and COM interface references are released after use.
