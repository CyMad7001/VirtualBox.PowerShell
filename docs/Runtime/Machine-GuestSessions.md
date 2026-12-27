# Authenticated guest sessions

`VirtualBoxMachineSession.CreateGuestSession(user, password, domain, name)` creates an authenticated `IGuestSession` for the live guest. Credentials are marshalled as temporary BSTR values; the password is not retained in the returned object. `VirtualBoxGuestSession.GetInformation()` exposes the session user, domain, name, timeout and status.

PowerShell uses `PSCredential` so callers do not need to pass a plaintext password literal:

```powershell
$machineSession = Open-VBoxMachineSession -Machine (Get-VBoxMachine -Name 'BuildAgent')
$credential = Get-Credential
$guestSession = New-VBoxGuestSession -MachineSession $machineSession -Credential $credential
try {
    Get-VBoxGuestSessionInformation -Session $guestSession
}
finally {
    Close-VBoxGuestSession -Session $guestSession
    Close-VBoxMachineSession -Session $machineSession
}
```

Guest sessions are registered as children of the machine session. Disposing the machine session closes every child guest session before unlocking the VM, then releases the console and guest COM references. Both child and parent disposal are idempotent. The `IGuest.CreateSession` and `IGuestSession` signatures are verified for VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24.
