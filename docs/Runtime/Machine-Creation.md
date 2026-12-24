# Machine creation and registration

The managed runtime exposes machine definition creation separately from registration:

```csharp
using var connection = VirtualBoxConnection.Connect();
var options = new VirtualBoxMachineCreateOptions("Build VM", "Ubuntu_64", groups: new[] { "/Development" });
using var machine = connection.CreateMachine(options);
connection.RegisterMachine(machine);
```

`CreateMachine` returns a machine definition that is not yet registered with the VirtualBox manager. Call `RegisterMachine` explicitly when the definition is ready. Registration accepts a machine created or opened through a compatible release-family adapter; passing a machine from another release family is rejected.

The implementation uses generated release-specific `IVirtualBox` declarations. VirtualBox 6.1 has the legacy signature; 7.0 adds encryption arguments; 7.1 and 7.2 additionally add `PlatformArchitecture`. Unencrypted creation passes empty encryption fields. Encrypted creation is supported on 7.0 and later using the generated cipher, password-ID and password parameters. The password is supplied as System.Security.SecureString, marshalled directly into a BSTR and zeroed when its safe handle is released; the SDK does not create a managed plaintext password string. VirtualBox 6.1 has no encryption parameters and rejects encrypted creation before invoking COM. `VirtualBoxPlatformArchitecture.Host` is an SDK sentinel, not the COM `PlatformArchitecture.None` value. On 7.1/7.2 it resolves through `IVirtualBox.Host` and `IHost.Architecture`, ensuring a valid architecture is sent to `CreateMachine`. The 6.1/7.0 signatures have no platform parameter: the `Host` default is accepted, while explicit `X86`/`ARM` choices are rejected.

The settings-file path may be omitted to let VirtualBox choose its default location. Group paths and create flags are passed through unchanged. Groups are marshalled as an owned one-dimensional `SAFEARRAY(BSTR)`; strings use scoped BSTR handles; returned machine pointers are converted through the COM object marshaller; registration acquires and releases a temporary typed interface pointer around the call.

PowerShell provides `New-VBoxMachine` and `Register-VBoxMachine`. Both support `-WhatIf`/`-Confirm`; creation returns the unregistered machine object, and registration returns the same object after success.


## Runtime verification

The opt-in Windows integration test exercises the full create/register/find lifecycle against an installed VirtualBox runtime. It uses the generated release-specific `IMachine.Unregister` and `DeleteConfig` calls to remove the disposable test machine and wait for cleanup progress. The opt-in Windows integration test exercises the public managed create/register/remove lifecycle and passes against all four supported runtime families: [6.1](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/51497842190), [7.0](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/51498259474), [7.1](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/51498779834) and [7.2](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/51497274683).


## Updating machine settings

The machine wrapper exposes release-neutral setters for Name, Description, OSTypeId, Groups, CPUCount and MemorySize. These update the COM machine object; call SaveSettings() once after batching the changes.

    machine.SetDescription("Build agent VM");
    machine.SetCPUCount(4);
    machine.SetMemorySize(8192);
    machine.SetGroups(new[] { "/BuildAgents" });
    machine.SaveSettings();

The PowerShell Set-VBoxMachine cmdlet batches any supplied parameters, saves once, supports pipeline input and provides -WhatIf/-Confirm:

    $machine | Set-VBoxMachine -Description 'Build agent VM' -CPUCount 4 -MemorySize 8192 -Groups '/BuildAgents' -PassThru

## Unregistering and removing a machine

`VirtualBoxMachine.UnregisterAndDeleteConfig` performs the Main API `IMachine.Unregister` followed by `IMachine.DeleteConfig` and returns a `VirtualBoxProgress` for the asynchronous cleanup. The default `UnregisterOnly` mode removes the registration/configuration while preserving media files. `DetachAllReturnNone` detaches all media but preserves their files; `DetachAllReturnHardDisksOnly` returns hard disks for deletion; `Full` returns all media for deletion. VirtualBox 7.0+ additionally supports `DetachAllReturnHardDisksAndVMRemovable`.

```powershell
$progress = $machine.UnregisterAndDeleteConfig()
$progress.WaitForCompletion()

# Destructive: this can delete attached virtual disks and removable media.
$progress = $machine.UnregisterAndDeleteConfig([VirtualBox.Runtime.VirtualBoxMachineCleanupMode]::Full)
$progress.WaitForCompletion()

# PowerShell cmdlet supports -WhatIf and -Confirm; default mode preserves media.
$progress = $machine | Remove-VBoxMachine
$progress = $machine | Remove-VBoxMachine -CleanupMode Full -Confirm
```

`Remove-VBoxMachine` uses `ShouldProcess` with high confirmation impact and returns progress rather than blocking. VirtualBox 6.1 supports cleanup modes 1–4; mode 5 is rejected by the 6.1 adapter before COM invocation.


## Machine extra data

Machine extra data is a key/value store associated with a machine. VirtualBoxMachine.SetExtraData(key, value) writes or updates a key; passing an empty string as the value removes the key, matching the VirtualBox Main API contract. The method allocates both arguments as scoped BSTR handles, checks the returned HRESULT and dispatches through the generated interface for the connected release family.

PowerShell exposes the operation as Set-VBoxMachineExtraData, with pipeline input and -WhatIf/-Confirm support:

    $machine | Set-VBoxMachineExtraData -Key 'org.example.build' -Value 'agent-01'
    $machine | Set-VBoxMachineExtraData -Key 'org.example.build' -Value '' # removes the key


## CPU execution cap

The machine CPU execution cap limits the percentage of host CPU execution time available to the guest. VirtualBox accepts values from 1 through 100. The managed setter validates that range, then calls the release-specific generated IMachine.CPUExecutionCap setter and checks its HRESULT. VirtualBox remains authoritative for machine-state restrictions.

The existing Set-VBoxMachine cmdlet accepts -CPUExecutionCap and batches it with other supplied settings before one SaveSettings() call:

    $machine | Set-VBoxMachine -CPUExecutionCap 75 -PassThru

The parameter supports pipeline input through the machine object and -WhatIf/-Confirm like the other machine settings.


## Snapshot folder

The machine SnapshotFolder property controls where VirtualBox stores snapshots. The managed setter uses the generated BSTR property setter for the connected release family, checks the HRESULT, and accepts an empty string to restore VirtualBox's default snapshot-folder behavior. The path is applied as part of the machine configuration and should be saved with SaveSettings().

    $machine | Set-VBoxMachine -SnapshotFolder 'D:\VirtualBox\Snapshots' -PassThru

VirtualBox validates the path and machine-state constraints; the cmdlet exposes -WhatIf/-Confirm through the existing Set-VBoxMachine command.


## Registered machine configuration writes

VirtualBox only permits configuration changes on a registered machine through the mutable machine interface returned by an exclusive write-locked session. The SDK tracks whether a wrapper represents an unregistered machine created by CreateMachine or a registered machine returned by GetMachines/FindMachine or successfully passed to RegisterMachine.

For an unregistered machine, setters write to the creation object and the caller saves settings before registration. For a registered machine, setters acquire LockType.Write, mutate ISession.Machine, call SaveSettings while the lock is held, then unlock and release the COM objects in order. HRESULT failures are preserved; unlock failures do not mask an earlier operation failure.


## Encrypted machine creation

The 7.0 IVirtualBox.CreateMachine signature adds cipher, password ID and password BSTR arguments; 7.1 and 7.2 retain those arguments and add the platform architecture parameter. The SDK passes the supplied cipher and password ID as scoped BSTRs and uses SecureBStrHandle for the password. SecureBStrHandle uses Marshal.SecureStringToBSTR and Marshal.ZeroFreeBSTR; no immutable managed password string is created by the SDK. The caller owns the supplied SecureString and remains responsible for disposing it.

All three encryption inputs are required together. The cipher must be AES-128 or AES-256 (the VM-level cipher identifiers); AES-XTS128-PLAIN64 and AES-XTS256-PLAIN64 are disk-image encryption identifiers and are not valid for IVirtualBox.CreateMachine. The password ID must be non-empty and the SecureString must contain at least one character. VirtualBox 6.1 has no encrypted-create ABI and the SDK rejects the request before making a COM call. Encrypted creation also requires the installed VirtualBox release to provide its cryptographic support module; when that module is unavailable, VirtualBox reports HRESULT 0x80BB0001. The integration test skips only this explicit missing-prerequisite result and fails for all other COM errors.


## Opening an existing machine

OpenMachine loads an existing machine definition from its .vbox settings file and returns an unregistered machine object. Register it explicitly with RegisterMachine when required. VirtualBox 6.1 exposes the passwordless OpenMachine ABI and rejects a supplied password. VirtualBox 7.0, 7.1 and 7.2 accept an optional SecureString password; the SDK marshals it with SecureBStrHandle and zeroes the unmanaged BSTR when released.

C# usage:

    using var password = new System.Security.SecureString();
    // Populate password from a secure input source, then make it read-only.
    using var machine = connection.OpenMachine(@"D:\VMs\Encrypted\Encrypted.vbox", password);
    connection.RegisterMachine(machine);

PowerShell usage:

    $securePassword = Read-Host 'VM encryption password' -AsSecureString
    $machine = Open-VBoxMachine -SettingsFile 'D:\VMs\Encrypted\Encrypted.vbox' -Password $securePassword
    $machine | Register-VBoxMachine

The caller owns and must dispose the SecureString. Opening a machine does not register it automatically.


VirtualBox documents AES-128 and AES-256 as the VM-level CreateMachine cipher choices. The AES-XTS128-PLAIN64 and AES-XTS256-PLAIN64 identifiers belong to disk-image encryption and must not be passed to VM creation.
