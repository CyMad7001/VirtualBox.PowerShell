# Medium opening and device attachments

VirtualBoxConnection.OpenMedium opens an existing hard-disk, DVD or floppy image using the connected VirtualBox release. It returns a disposable VirtualBoxMedium wrapper exposing the medium ID, location, name, format, device type, medium type/state, logical size, file size and read-only state.

VirtualBoxMedium.Dispose calls IMedium.Close and releases the COM object. Detach the medium from every machine before disposing it. A disposed medium wrapper cannot be reused.

`VirtualBoxConnection.CreateMedium` creates a new medium definition using a format installed by VirtualBox. It dispatches to the matching 6.1, 7.0, 7.1 or 7.2 COM interface and returns an owned `VirtualBoxMedium` handle. Creation defines the medium; it does not allocate its storage. For a virtual disk, call the medium's storage-creation operation before attaching it to a machine. Dispose the handle when finished. Example:

```csharp
using var medium = connection.CreateMedium(
    "VDI",
    @"D:\VirtualMachines\Data.vdi",
    VirtualBoxAccessMode.ReadWrite,
    VirtualBoxDeviceType.HardDisk);
```

The installed VirtualBox build must support the requested format and device type. VirtualBox reports unsupported formats, invalid destinations and access errors through the preserved HRESULT exception path.

### Allocate, resize and delete storage

A created medium is only a registered definition until storage is allocated. The medium wrapper exposes asynchronous lifecycle operations and returns an owned `VirtualBoxProgress` for each one:

```csharp
using var medium = connection.CreateMedium("VDI", path);
using (var create = medium.CreateBaseStorage(16L * 1024 * 1024, new[] { "Standard" }))
    create.WaitForCompletion();
using (var resize = medium.Resize(32L * 1024 * 1024))
    resize.WaitForCompletion();
using (var delete = medium.DeleteStorage())
    delete.WaitForCompletion();
```

`CreateBaseStorage` accepts format-specific variant names (an empty list asks the format to choose its default). `Resize` changes logical capacity, `Compact` requests format-supported compaction, `MoveTo` relocates the backing file, and `DeleteStorage` removes the backing storage while leaving the medium definition open. Dispose each progress object after completion and dispose the medium when finished. VirtualBox enforces format- and state-specific restrictions and reports them as HRESULT exceptions.

## Enumerate and find registered media

`VirtualBoxConnection.GetMedia()` reads the registered `HardDisks`, `DVDImages` and `FloppyImages` collections using the generated release-matched COM interfaces and the SAFEARRAY interface marshaller. Pass a `VirtualBoxDeviceType` to filter one collection. `FindMedium(id)` resolves a UUID by enumerating those collections; the Main API does not expose a standalone `IVirtualBox.FindMedium` method.

The returned `VirtualBoxMedium` objects are borrowed handles: disposing them releases their COM references but does not call `IMedium.Close` or unregister the medium. This is deliberately different from the owned handle returned by `OpenMedium` or `CreateMedium`.

```csharp
foreach (var medium in connection.GetMedia(VirtualBoxDeviceType.HardDisk))
{
    try { Console.WriteLine($"{medium.Id}: {medium.Location}"); }
    finally { medium.Dispose(); }
}

using var found = connection.FindMedium(mediumId);
```

The PowerShell equivalent is `Get-VBoxRegisteredMedium -DeviceType HardDisk` to enumerate, or `Get-VBoxRegisteredMedium -Id $mediumId` to resolve a UUID. The existing `Get-VBoxMedium -Machine ...` command continues to retrieve a medium attached at a specific machine controller/port/device.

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
