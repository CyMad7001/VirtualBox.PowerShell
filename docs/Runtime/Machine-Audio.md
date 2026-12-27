# Machine audio configuration

`VirtualBoxMachine.GetAudioConfiguration()` returns an immutable snapshot of audio enablement, input/output enablement, controller, codec and host audio driver. `SetAudioConfiguration` updates only supplied settings and validates enum names against the selected VirtualBox release before touching COM.

PowerShell exposes `Get-VBoxMachineAudioConfiguration` and `Set-VBoxMachineAudioConfiguration`; the setter supports `-WhatIf` and `-Confirm`.

```powershell
$machine = Get-VBoxMachine -Name 'BuildAgent'
Get-VBoxMachineAudioConfiguration -Machine $machine
Set-VBoxMachineAudioConfiguration -Machine $machine -Enabled $true -AudioController HDA -WhatIf
```

VirtualBox 6.1 exposes `IMachine.AudioAdapter`; VirtualBox 7.0, 7.1 and 7.2 expose `IMachine.AudioSettings.Adapter`. Both paths resolve to the matching release's `IAudioAdapter` interface. The COM interface and all used properties were checked in the four generated release contracts.
