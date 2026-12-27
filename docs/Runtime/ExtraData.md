# Global and machine extra data

VirtualBox exposes key/value extra data on the global `IVirtualBox` object and on each `IMachine`. The runtime snapshots these values into read-only dictionaries and supports setting/removing keys for all four supported releases.

```powershell
Get-VBoxGlobalExtraData
Set-VBoxGlobalExtraData -Key 'MyCompany/Policy' -Value 'Managed' -WhatIf
Get-VBoxMachineExtraData -Machine 'my-vm'
Set-VBoxMachineExtraData -Machine 'my-vm' -Key 'MyCompany/Role' -Value 'BuildAgent' -WhatIf
```

The machine parameter accepts a machine name or UUID. Both mutating cmdlets support `-WhatIf` and `-Confirm`. Passing an empty string as `-Value` removes the corresponding key, matching the VirtualBox Main API contract.

The implementation enumerates `GetExtraDataKeys`, reads each BSTR value, and disposes the SAFEARRAY and BSTR allocations after copying into managed dictionaries. `FindMachine` and all extra-data method signatures are verified against 6.1.4, 7.0.6, 7.1.8, and 7.2.24.
