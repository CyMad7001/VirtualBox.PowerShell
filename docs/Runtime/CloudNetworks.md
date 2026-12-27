# Cloud networks

VirtualBox 6.1 and later expose cloud networks through `IVirtualBox.CloudNetworks` and `ICloudNetwork`. The runtime provides immutable inventory through `GetCloudNetworks()` and `Get-VBoxCloudNetwork`, plus create, remove, and configuration operations.

```powershell
Get-VBoxCloudNetwork
New-VBoxCloudNetwork -NetworkName 'CloudNetwork' -WhatIf
Set-VBoxCloudNetwork -NetworkName 'CloudNetwork' -Enabled $true -Provider 'OCI' -Profile 'DEFAULT' -NetworkId 'ocid1.vcn...' -WhatIf
Remove-VBoxCloudNetwork -NetworkName 'CloudNetwork' -WhatIf
```

Mutating cmdlets support `-WhatIf` and `-Confirm`. Configuration exposes enabled state, provider, profile, and provider-specific network ID. The 6.1.4, 7.0.6, 7.1.8, and 7.2.24 COM signatures are verified by tests. VirtualBox 6.1.4 does not expose this API; calls throw `NotSupportedException` rather than returning an invented mapping.
