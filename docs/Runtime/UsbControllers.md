# Machine USB controllers

`VirtualBoxMachine.GetUsbControllers()` returns immutable snapshots of the machine's configured USB controllers. Each `VirtualBoxUsbController` contains the controller name, controller type and numeric USB standard value exposed by the VirtualBox Main API (for example, `0x0200` for USB 2.0).

PowerShell exposes the inventory through `Get-VBoxMachineUsbController -Machine $machine`, including pipeline support. This is a read-only operation. The runtime owns the returned SAFEARRAY and releases each `IUSBController` COM reference after copying the metadata.
