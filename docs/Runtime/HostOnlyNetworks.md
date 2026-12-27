# Host-only networks

VirtualBox 7.0 and later expose host-only networks through `IVirtualBox.HostOnlyNetworks` and `IHostOnlyNetwork`. The runtime provides immutable inventory through `GetHostOnlyNetworks()` and `Get-VBoxHostOnlyNetwork`, plus create, remove, and configuration operations.

```powershell
Get-VBoxHostOnlyNetwork
New-VBoxHostOnlyNetwork -NetworkName 'HostOnlyNetwork' -WhatIf
Set-VBoxHostOnlyNetwork -NetworkName 'HostOnlyNetwork' -Enabled $true -NetworkMask '255.255.255.0' -WhatIf
Remove-VBoxHostOnlyNetwork -NetworkName 'HostOnlyNetwork' -WhatIf
```

The mutating cmdlets support `-WhatIf` and `-Confirm`. Configuration currently exposes enabled state and network mask. The 7.0.6, 7.1.8, and 7.2.24 generated COM signatures are verified by tests.

VirtualBox 6.1.4 does not expose this `IVirtualBox.HostOnlyNetworks` API. `GetHostOnlyNetworks()` therefore throws `NotSupportedException` on 6.1 rather than fabricating a mapping; use `Get-VBoxHostNetworkInterface` to inspect host-only adapters on that release.
