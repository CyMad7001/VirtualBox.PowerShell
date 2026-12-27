# Cloud profiles

`VirtualBoxConnection.GetCloudProfiles(providerId)` returns the profiles registered for a cloud provider. Each immutable `VirtualBoxCloudProfile` includes its profile name and provider ID. The PowerShell projection is `Get-VBoxCloudProfile -ProviderId <id>`.

```powershell
Get-VBoxCloudProfile -ProviderId 'OCI'
Get-VBoxCloudProfile -ProviderId 'AWS'
```

The implementation reads `ICloudProvider.Profiles` and `ICloudProfile.Name`/`ProviderId`, releasing every SAFEARRAY and COM interface after taking managed snapshots. The generated signatures are verified across VirtualBox 6.1.4, 7.0.6, 7.1.8, and 7.2.24.


## Profile lifecycle and configuration

The runtime also provides `CreateCloudProfile`, `SetCloudProfileProperties`, and
`RemoveCloudProfile`. Property names and values are supplied as parallel lists;
SAFEARRAY(BSTR) values are built with the shared COM Automation marshaller. Each
successful mutation calls `ICloudProvider.SaveProfiles()` so changes are persisted.

PowerShell cmdlets `New-VBoxCloudProfile`, `Set-VBoxCloudProfile`, and
`Remove-VBoxCloudProfile` accept a hashtable for `-Properties` and support
`-WhatIf`/`-Confirm`.

```powershell
New-VBoxCloudProfile -ProviderId 'OCI' -Name 'PRODUCTION' -Properties @{ region = 'uk-london-1'; compartment = 'ocid1.compartment...' } -WhatIf
Set-VBoxCloudProfile -ProviderId 'OCI' -Name 'PRODUCTION' -Properties @{ region = 'uk-cardiff-1' } -WhatIf
Remove-VBoxCloudProfile -ProviderId 'OCI' -Name 'PRODUCTION' -WhatIf
```

The create, lookup, property update, remove, and save method signatures are
verified against all four supported release contracts.


## Reading profile properties

`GetCloudProfileProperties(providerId, profileName)` reads the provider's supported
property names and retrieves the profile's corresponding values with
`ICloudProfile.GetProperties`. It returns a read-only dictionary. PowerShell
`Get-VBoxCloudProfileProperty -ProviderId <id> -ProfileName <name>` emits one
object per property.

```powershell
Get-VBoxCloudProfileProperty -ProviderId 'OCI' -ProfileName 'PRODUCTION'
```

The input and output SAFEARRAY(BSTR) values are disposed after the dictionary is
created; the four-release `GetProperties` ABI is covered by tests.
