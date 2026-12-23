# Machine guest properties

`VirtualBoxMachine.GetGuestProperty(name)` reads a guest property and returns an immutable `VirtualBoxGuestProperty` containing its name, value, timestamp and flags. `GetGuestProperties(patterns)` enumerates matching properties and preserves the parallel values, timestamps and flags returned by VirtualBox. A property that has not been set is returned with an empty value and flags; callers should not interpret an empty value as an error.

`SetGuestProperty(name, value)` uses VirtualBox's default guest-property flags. When explicit flags are supplied, `SetGuestProperty(name, value, flags)` uses the flag-aware API (for example, `RDONLYGUEST` allows the host to update a value while preventing the guest from changing it). Transient flags such as `TRANSIENT` and `TRANSRESET` require a running VM and should not be used for offline machine configuration. `DeleteGuestProperty(name)` removes a property. These mutations follow VirtualBox's documented VBoxManage flow: open a shared machine session, operate on the session's mutable machine, save settings, then unlock the session. The runtime always unlocks and releases the session and mutable machine, preserving the original operation error if cleanup also fails.

The PowerShell module exposes these operations as `Get-VBoxMachineGuestProperty`, `Get-VBoxMachineGuestProperties`, `Set-VBoxMachineGuestProperty` and `Remove-VBoxMachineGuestProperty`. The write commands support `-WhatIf` and `-Confirm`.

The runtime allocates all string arguments as BSTRs and disposes them deterministically. The enumeration path owns and releases all four SAFEARRAYs (names, values, timestamps and flags) before interpreting the HRESULT, then verifies that their element counts match.
