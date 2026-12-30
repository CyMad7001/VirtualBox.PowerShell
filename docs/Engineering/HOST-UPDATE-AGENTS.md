# Host update-agent metadata

VirtualBox 7.0, 7.1 and 7.2 expose three host update agents through `IHost.UpdateHost`, `IHost.UpdateExtPack` and `IHost.UpdateGuestAdditions`. VirtualBox 6.1 does not expose these members.

The managed `VirtualBoxConnection.GetHostUpdateAgentInfo(kind)` extension returns an immutable `VirtualBoxUpdateAgentInfo` snapshot for the selected agent. It reads the update-agent name, order/dependency, version and URLs, release notes, enabled/hidden flags, state, check frequency, channel, repository URL, last-check date, check count, check-needed flag and supported channels. Dependency names and supported channels are read from their COM SAFEARRAYs and copied into immutable managed collections. It copies BSTR values and releases the returned update-agent COM interface before returning; callers do not own or retain COM references.

The managed state and channel enums preserve the generated VirtualBox 7.x numeric values. The adapter dispatches using the negotiated connection version and matching generated COM namespace. A 6.1 connection, unknown version, invalid agent kind or unsupported release is rejected explicitly. Some 7.x builds may expose an agent getter but return `E_NOTIMPL` for that individual agent; this is surfaced as `NotSupportedException` for that kind, without disabling the other agents.

Example:

```powershell
Get-VBoxHostUpdateAgentInfo -Kind Host
Get-VBoxHostUpdateAgentInfo -Kind ExtensionPack
Get-VBoxHostUpdateAgentInfo -Kind GuestAdditions
```

This is the metadata-read slice only. Event-source subscriptions, mutable settings (`Enabled`, `CheckFrequency`, `Channel`, `RepositoryURL`) and update operations (`CheckFor`, `Download`, `Install`, `Rollback`) remain separate coverage work. In particular, no update is started by reading metadata. The PowerShell `Get-VBoxHostUpdateAgentInfo -Kind Host|ExtensionPack|GuestAdditions` command exposes the same read-only snapshot.


## Starting update-agent operations

`Invoke-VBoxHostUpdateAgentOperation` exposes `CheckFor`, `Download`, `Install` and `Rollback`. It supports `-WhatIf` and `-Confirm` through PowerShell `ShouldProcess`.

```powershell
$progress = Invoke-VBoxHostUpdateAgentOperation -Kind Host -Operation CheckFor
$progress.WaitForCompletion()

$progress = Invoke-VBoxHostUpdateAgentOperation -Kind Host -Operation Download
$progress.WaitForCompletion()

$progress = Invoke-VBoxHostUpdateAgentOperation -Kind Host -Operation Install
$progress.WaitForCompletion()

Invoke-VBoxHostUpdateAgentOperation -Kind Host -Operation Rollback
```

`CheckFor`, `Download` and `Install` return an owned `VirtualBoxProgress` wrapper. Callers can inspect `Percent`, `Description` and `IsCompleted`, wait with `WaitForCompletion()`, or call `Cancel()`; dispose the progress wrapper when finished. `Rollback` is synchronous and returns no progress object. The cmdlet does not automatically execute any operation during module import or metadata queries.


## Updating update-agent settings

`Set-VBoxHostUpdateAgent` changes one setting per invocation and supports `-WhatIf` and `-Confirm`.

```powershell
Set-VBoxHostUpdateAgent -Kind Host -Enabled $true
Set-VBoxHostUpdateAgent -Kind Host -CheckFrequency 604800
Set-VBoxHostUpdateAgent -Kind Host -Channel Stable
Set-VBoxHostUpdateAgent -Kind Host -RepositoryUrl 'https://download.virtualbox.org/virtualbox'

# Preview a setting change without calling COM:
Set-VBoxHostUpdateAgent -Kind Host -Enabled $false -WhatIf
```

`CheckFrequency` is expressed in seconds (for example, `604800` is seven days). Repository URLs must be absolute HTTPS URLs. `Channel` accepts the managed `VirtualBoxUpdateChannel` values (`Invalid`, `Stable`, `All`, `WithBetas` and `WithTesting`). The cmdlet sets only the selected property; it does not start a check, download or install operation.
