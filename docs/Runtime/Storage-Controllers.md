# Storage controller configuration

The runtime exposes a release-neutral storage controller inventory through VirtualBoxMachine.GetStorageControllers and supports controller creation, removal and configuration across VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24.

Supported managed bus identifiers are IDE, SATA, SCSI, Floppy, SAS, USB, PCIe and VirtioSCSI. Supported controller types are LsiLogic, BusLogic, IntelAhci, PIIX3, PIIX4, ICH6, I82078, LsiLogicSas, USB, NVMe and VirtioSCSI. These values match the official generated COM enums across the supported release corpus.

Registered machines are changed through an exclusive LockType.Write session. The SDK obtains the mutable machine proxy, performs the controller operation, saves settings while still locked, then unlocks and releases the COM objects. Unregistered machines are modified directly; call SaveSettings after configuring them and before RegisterMachine.

Example:

    machine.AddStorageController("SATA Controller", VirtualBoxStorageBus.SATA);
    machine.SetStorageControllerType("SATA Controller", VirtualBoxStorageControllerType.IntelAhci);
    machine.SetStorageControllerPortCount("SATA Controller", 4);
    machine.SetStorageControllerUseHostIOCache("SATA Controller", true);
    machine.SetStorageControllerBootable("SATA Controller", true);

    var controllers = machine.GetStorageControllers();
    machine.RemoveStorageController("SATA Controller");

Removal is rejected by VirtualBox while devices remain attached to the controller. Device attachment and detachment are covered by the next storage API implementation slice.


## PowerShell commands

The module exports the storage controller operations as pipeline-friendly commands. Mutating commands support WhatIf/Confirm:

    $machine | Add-VBoxStorageController -Name 'SATA Controller' -Bus SATA
    $machine | Set-VBoxStorageControllerType -Name 'SATA Controller' -ControllerType IntelAhci
    $machine | Set-VBoxStorageControllerPortCount -Name 'SATA Controller' -PortCount 4
    $machine | Set-VBoxStorageControllerUseHostIOCache -Name 'SATA Controller' -Enabled $true
    $machine | Set-VBoxStorageControllerBootable -Name 'SATA Controller' -Bootable $true
    $machine | Remove-VBoxStorageController -Name 'SATA Controller'
