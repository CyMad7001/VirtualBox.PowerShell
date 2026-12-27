# Machine serial ports

`VirtualBoxMachine.GetSerialPortConfiguration(slot)` returns an immutable snapshot for the selected serial port slot: enabled state, I/O address, IRQ, host mode, server flag, path and UART type. `SetSerialPortConfiguration` updates only non-null values. Enum names are validated against the active release contract.

PowerShell exposes `Get-VBoxMachineSerialPort` and `Set-VBoxMachineSerialPort`; the setter supports `-WhatIf` and `-Confirm`.

```powershell
$machine = Get-VBoxMachine -Name 'BuildAgent'
Get-VBoxMachineSerialPort -Machine $machine -Slot 0
Set-VBoxMachineSerialPort -Machine $machine -Slot 0 -Enabled $true -HostMode HostPipe -Path '\\.\pipe\vbox' -WhatIf
```

The implementation uses `IMachine.GetSerialPort` and `ISerialPort` in all four supported releases. VirtualBox 6.1 exposes `IOBase`; VirtualBox 7.0, 7.1 and 7.2 expose the same I/O address setting as `IOAddress`. COM interface references and owned BSTR paths are released after use.
