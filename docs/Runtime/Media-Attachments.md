# Medium opening and device attachments

VirtualBoxConnection.OpenMedium opens an existing hard-disk, DVD or floppy image using the connected VirtualBox release. It returns a disposable VirtualBoxMedium wrapper exposing the medium ID, location, name, format, device type, medium type/state, logical size, file size and read-only state.

VirtualBoxMedium.Dispose calls IMedium.Close and releases the COM object. Detach the medium from every machine before disposing it. A disposed medium wrapper cannot be reused.

VirtualBoxMachine.AttachDevice attaches a medium to a named storage controller and port/device slot. Passing null attaches an empty device through IMachine.AttachDeviceWithoutMedium. DetachDevice removes the device association; it does not dispose the medium.

For registered machines, attach/detach operations use an exclusive LockType.Write session, mutate the ISession.Machine proxy, save settings while locked, then unlock and release the COM objects. For unregistered machines, operations target the creation object directly; call SaveSettings before registration.

Example:

    using var medium = connection.OpenMedium(
        @"D:\VirtualMachines\Data.vdi",
        VirtualBoxDeviceType.HardDisk,
        VirtualBoxAccessMode.ReadWrite);

    machine.AttachDevice(
        "SATA Controller",
        port: 0,
        device: 0,
        VirtualBoxDeviceType.HardDisk,
        medium);

    // After use, detach before disposing the medium.
    machine.DetachDevice("SATA Controller", port: 0, device: 0);

The runtime integration suite creates a disposable VDI with VBoxManage, opens it through the managed API, attaches and verifies the medium, detaches it, closes it, and removes the temporary machine/media. This path is exercised against VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24.


## PowerShell commands

The PowerShell module provides matching commands. Opened media are disposable; close them only after detaching from all machines.

    $medium = Open-VBoxMedium -Location 'D:\\VirtualMachines\\Data.vdi' -AccessMode ReadWrite
    $machine | Add-VBoxMediumAttachment -ControllerName 'SATA Controller' -Port 0 -Device 0 -DeviceType HardDisk -Medium $medium
    $machine | Remove-VBoxMediumAttachment -ControllerName 'SATA Controller' -Port 0 -Device 0
    $medium | Close-VBoxMedium

Mutating commands support WhatIf/Confirm. Get-VBoxMediumAttachment reads the current attachment inventory.
