# Machine shared-folder management

The managed API exposes machine-level shared-folder configuration through:

- VirtualBoxMachine.GetSharedFolders() to enumerate configured machine shares.
- VirtualBoxMachine.CreateSharedFolder(name, hostPath, writable, autoMount, autoMountPoint) to create or update a share.
- VirtualBoxMachine.RemoveSharedFolder(name) to remove a configured share.

The IMachine.CreateSharedFolder and IMachine.RemoveSharedFolder COM ABI is identical across the pinned 6.1.4, 7.0.6, 7.1.8 and 7.2.24 interop families. Both operations preserve HRESULTs and allocate/free BSTR arguments deterministically.

For registered machines, the SDK acquires an exclusive LockType.Write session, performs the mutation through the mutable ISession.Machine proxy, saves settings, and unlocks/releases the session. For unregistered machine objects, the method operates on the creation object; call SaveSettings as appropriate before registration.

These methods configure machine-level shares. They are not the runtime IConsole.CreateSharedFolder/RemoveSharedFolder operations used to change shares on a running VM. Runtime console share support is a separate API surface.

PowerShell examples:

    $machine | Add-VBoxMachineSharedFolder -Name 'BuildShare' -HostPath 'D:\BuildShare' -AutoMount -AutoMountPoint 'build-share'
    $machine | Remove-VBoxMachineSharedFolder -Name 'BuildShare'

Both mutation commands support -WhatIf and -Confirm. The host path must be accessible to the VirtualBox host process; VirtualBox reports invalid paths and duplicate-name conflicts through its HRESULT error surface.
