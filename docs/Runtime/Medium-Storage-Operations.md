# Medium backing-storage operations

`VirtualBoxMedium` exposes release-aware storage operations for VirtualBox 6.1, 7.0, 7.1 and 7.2. The PowerShell commands below are typed projections of those managed methods; they preserve VirtualBox's asynchronous progress model.

| Command | Managed operation | Purpose |
|---|---|---|
| `New-VBoxMediumStorage` | `CreateBaseStorage` | Allocate the backing storage for a medium definition. |
| `Remove-VBoxMediumStorage` | `DeleteStorage` | Delete the medium's backing storage. |
| `Resize-VBoxMedium` | `Resize` | Change the logical capacity in bytes. |
| `Compact-VBoxMedium` | `Compact` | Ask the format backend to compact storage where supported. |
| `Move-VBoxMedium` | `MoveTo` | Move the backing file to a destination path or URI. |

All five commands accept a `VirtualBoxMedium` through `-Medium` and support `-WhatIf` and `-Confirm`. Mutating actions are guarded by `ShouldProcess`. Each successful call returns a `VirtualBoxProgress` handle; use `Wait-VBoxOperation` to wait for completion and surface the operation's HRESULT/result code.

```powershell
$medium = New-VBoxMedium -Format VDI -Location 'D:\VMs\Data.vdi'
$operation = New-VBoxMediumStorage -Medium $medium -LogicalSize 20GB -Variants @()
Wait-VBoxOperation $operation

$resize = Resize-VBoxMedium -Medium $medium -LogicalSize 40GB
Wait-VBoxOperation $resize

# The format may not support compaction for every medium.
$compact = Compact-VBoxMedium -Medium $medium
Wait-VBoxOperation $compact
```

`-LogicalSize` is measured in bytes and must be positive. `-Variants` is an optional array of format-specific variant names; an empty array requests the format default. VirtualBox enforces format-specific constraints for resizing, compaction and movement. The module returns asynchronous progress rather than assuming operations complete immediately.

`Remove-VBoxMediumStorage` deletes the backing storage and should only be used after verifying that the medium is no longer needed and is not attached or otherwise in use. `Close-VBoxMedium` is separate: it releases an opened COM handle and does not delete the backing file.
