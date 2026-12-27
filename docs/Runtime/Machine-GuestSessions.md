# Live guest information and machine sessions

`VirtualBoxMachine.OpenSession()` acquires a shared lock on a running VM through the VirtualBoxClient session API, then obtains the console and guest interfaces. The returned `VirtualBoxMachineSession` owns the COM leases and unlocks the machine before releasing them when disposed.

`VirtualBoxMachineSession.GetGuestInformation()` returns an immutable snapshot containing the guest OS type, Guest Additions version/revision and Additions run level. This is live console data, distinct from the persistent guest properties stored on a machine.

PowerShell exposes `Open-VBoxMachineSession`, `Get-VBoxGuestInformation` and `Close-VBoxMachineSession`:

```powershell
$machineSession = Open-VBoxMachineSession -Machine (Get-VBoxMachine -Name 'BuildAgent')
try {
    Get-VBoxGuestInformation -Session $machineSession
}
finally {
    Close-VBoxMachineSession -Session $machineSession
}
```

VirtualBox 6.1, 7.0, 7.1 and 7.2 use the same client/session/console/guest method signatures. The runtime activates `VirtualBox.VirtualBoxClient`, locks the machine with `LockType.Shared`, and uses the release-matched `IVirtualBoxClient`, `ISession`, `IConsole` and `IGuest` interfaces. Session disposal is idempotent and releases all owned COM leases even if unlocking fails.
