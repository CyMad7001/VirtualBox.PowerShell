# Resumable SDK Implementation Roadmap

This is the durable, rolling checkpoint for implementation work on `feature/v0.1`. Update the **Current checkpoint** section after each meaningful slice so work can resume after a conversation or execution context is lost. The engineering playbook, coverage ledger and completion checklist remain the normative engineering rules; this file records current execution state and ordered next work.

## Non-negotiable operating constraints

- Repository: `CyMad7001/VirtualBox.PowerShell`.
- Work exclusively on `feature/v0.1`. Never write to, reset, merge into, or target `main`.
- Use the connected GitHub/ComposIO workflow. Re-read branch HEAD before each commit and verify the resulting commit and CI run afterward.
- Do not claim local builds or tests: the hosted workbench does not provide `dotnet` or a local Git checkout. Use repository CI for executable verification.
- Make small, coherent commits. Add tests and documentation with behavior changes. Never weaken tests or hide unknown failures behind broad skips/catches.
- Preserve release-aware ABI boundaries for VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24; installed-runtime CI currently exercises 6.1.50, 7.0.20, 7.1.8 and 7.2.24.
- Preserve .NET Standard 2.0/.NET 8 and Windows PowerShell 5.1/PowerShell 7+ compatibility.
- **PowerShell export invariant:** manifest `FunctionsToExport`, root-module `Export-ModuleMember -Function`, command implementations and export-contract tests must be consistent and unique. Audit exact set equality and duplicate names before every module commit. Never weaken export-contract tests to resolve a mismatch.

## Current checkpoint (verified 2026-12-31 UTC)

- Branch: `feature/v0.1`.
- Current branch head before the CPU-profile query implementation commit: `16d14b5d62225818ee00147e1f8537f6c9fabbcb` (`docs: record verified storage query coverage`). Re-read `feature/v0.1` before resuming.
- Latest workflow: storage docs checkpoint [run 52878746174](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52878746174) passed for `16d14b5`. Latest implementation validation [run 52877980966](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52877980966) passed for exact source commit `4eb817c4d71bf16583bd98592645a271965c10a4`: Ubuntu and Windows build/test, Windows PowerShell 5.1 smoke, XIDL validation, official multi-version SDK/TLB reconciliation and installed VirtualBox live runtime integration all passed. The separate real COM type-library integration step was skipped. Previous network/USB run [52876379391](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52876379391) passed for `1b17751a667d2ba7ec0ea46ed25a9d923cfdc514`; MediumFormats run [52873831016](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52873831016) and earlier docs checkpoints [52877132194](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52877132194) / [52874706261](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52874706261) also passed.
- Latest PowerShell export audit: 263 unique manifest exports and 263 unique root-module exports, exact set equality. The update-agent event lifecycle commands are each declared, implemented and exported exactly once; no export contract was weakened.
- The host audio property slice remains verified by CI run 52714515457 on `91617de`; its initial generic-constraint compile failure was corrected before verification.
- `ISystemProperties.SupportedPlatformArchitectures` is now exposed as a nullable immutable string list for 7.1.8/7.2.24 only; 6.1.4/7.0.6 explicitly report null. Official XIDL and generated interop confirm a SAFEARRAY enum getter and stable `PlatformArchitecture` values (None=0, x86=1, ARM=2). ABI/model tests, a live 7.2 runtime assertion and docs passed CI run 52851253597 on exact HEAD `263d1ab067269fdb72ea6182c2cce0b36ea42ff5`.
- Host update-agent metadata is implemented in `VirtualBoxHostUpdateAgentExtensions` for VirtualBox 7.0, 7.1 and 7.2, with an explicit unsupported result on 6.1. The three update-agent getters use matching generated `IHost`/`IUpdateAgent` interfaces, deterministic COM/BSTR/SAFEARRAY ownership, immutable `DependsOn` and `SupportedChannels` collections, and release-neutral state/channel enums. PowerShell `Get-VBoxHostUpdateAgentInfo -Kind Host|ExtensionPack|GuestAdditions` exposes the read-only snapshot. ABI/model and command/export tests are included; implementation CI run 52766309514 passed all jobs. Test follow-up commit `94beb2e` added enum parity and live COM metadata reads. Its live test found `IHost.UpdateExtPack` returns `E_NOTIMPL` on the pinned 7.2.24 runtime; corrective commit `e8b25e8` maps that individual agent to `NotSupportedException` and has queued CI run 52768117902.
- Recent completed vertical slices: guest-process event subscriptions and PowerShell cmdlets; guest-directory event subscriptions and cmdlets; guest process enumeration and guest session file/directory collection snapshots; guest file/directory handles, process streams/status/creation flags/environment; guest-to-guest copy/move; host-only network lifecycle/configuration. See `docs/Engineering/COVERAGE-LEDGER.md` and Git history for evidence.
- Completed slice: typed guest-process event payloads are committed in `5a0aa7e` and compiler-fixed in `d98685e`. All four release bridges expose immutable PID/registration/state/input/output payloads; the corrected CI run passed all three jobs, including live runtime integration. Active correction/slice: official XIDL tags v6.1.4, v7.0.6, v7.1.8 and v7.2.24 confirm process/directory state-change `Error` is an `IVirtualBoxErrorInfo` interface, not BSTR. The 7.1.8/7.2.24 `IGuestDirectoryReadEvent.Groups` member is a single `wstring`, not a SAFEARRAY (upstream XIDL has a TODO for future array support); `IGuestProcessInputNotifyEvent` is declared but marked not implemented. Process, directory and guest-session event payloads are committed and CI-verified through `0ce6163`; the next workstream is the remaining Main API coverage audit, starting with the explicit gaps below.
- Host update-agent events are CI-verified: commit `ecfae58` introduced typed event payloads and deterministic subscriptions; `dddb2b1` fixed adapter closure syntax and generated member casing. [CI run 52842051734](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52842051734) passed the full build/test/package/PS 5.1/XIDL/TLB/live runtime matrix. The separate COM TLB integration job was skipped, while the official multi-version SDK/TLB reconciliation job passed.
- `VirtualBoxSystemProperties` now exposes `DefaultAudioDriver` and `ProxyMode` for all four release families, plus `DefaultCryptoExtPack` and `LanguageId` for 7.x only. Official XIDL/generated interop declarations and ABI/model tests are verified; [CI run 52845778781](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52845778781) passed on exact HEAD `0a058afa1b3370ecce1aa2a7af835d33de84270d`, including live runtime integration.
- Verified latest slice: `SupportedClipboardModes` and `SupportedDnDModes` are projected as read-only release-specific enum-name lists from owned SAFEARRAYs across 6.1.4, 7.0.6, 7.1.8 and 7.2.24. Four-release XIDL/interop signatures and stable enum values are checked; ABI/model tests and docs are updated. CI run 52847190198 passed on exact HEAD `84d86e2aaf8e3c58bf56e4bdbcfd88908192a979`, including Windows PowerShell 5.1 smoke, multi-version SDK/TLB reconciliation and live VirtualBox runtime integration.
- Verified in `706b29e`: the remaining screenshot, recording-mode, clone, autostop, VM-priority, port-mode and audio-driver enum lists are exposed with release-specific names and values. `MediumFormats` is now verified in `f9d84e1` with owned SAFEARRAY/RCW cleanup, four-release ABI/enum coverage, immutable snapshots and live runtime validation.
- The global `COMPLETION-CHECKLIST.md` remains open: Main API member inventory, all-release disposition, package/release readiness and independent review are not yet complete. Do not mark the SDK complete based on these vertical slices.

## Ordered implementation roadmap

### 1. Complete typed guest process and directory event payloads (verified)

1. Guest-process event payloads are implemented across all four releases: process PID, registration flag, raw status, structured `IVirtualBoxErrorInfo` chain, input-notify metadata and defensively copied output bytes. The upstream XIDL declares `OnGuestProcessInputNotify` but marks it not implemented, so the SDK does not claim VirtualBox currently emits it.
2. Guest-directory event payloads are implemented for SDK 7.1.8/7.2.24 only: registration flag, raw state status, structured `IVirtualBoxErrorInfo`, read path, owned `IFsObjInfo` metadata snapshot, owner and raw `Groups` string. The current XIDL defines `Groups` as a single `wstring`, not a SAFEARRAY; do not split or reinterpret it. SDK 6.1.4/7.0.6 remain explicitly unsupported.
3. Both payload implementations read event data before `IEventSource.EventProcessed`, attempt acknowledgement even if conversion fails, and release all owned event/error/filesystem COM references deterministically. Error-info chains are capped at 32 nodes.
4. ABI/model tests and runtime documentation cover the release-specific contracts. [CI run 52646060010](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52646060010) passed all three jobs, including live VirtualBox runtime integration.

### 2. Complete guest-session event payloads (verified)

1. The official 6.1.4/7.0.6/7.1.8/7.2.24 contracts expose `IGuestSession.EventSource` with exactly `OnGuestSessionStateChanged = 80` and `OnGuestSessionRegistered = 81`. The managed enum now contains only those two categories; process notifications remain on `IProcess.EventSource`.
2. Typed session event payload readers are implemented across all four releases: registered events read the session ID through the owned `IGuestSessionEvent.Session` interface and capture `Registered`; state changes capture the event ID, raw status and structured `IVirtualBoxErrorInfo`. No COM pointer is retained, and payload conversion precedes event acknowledgement.
3. ABI tests assert all three event interface IIDs, method signatures, status enum shape and the exact 80/81 event values for every release. Model tests cover registered/state payloads. [CI run 52647048331](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52647048331) passed all three jobs, including live VirtualBox runtime integration.
4. Next, audit remaining guest-session collection/lifecycle gaps and the wider Main API coverage matrix.

### 3. Host DNS/search configuration across all supported releases (verified)

1. `IHost.NameServers` and `IHost.SearchStrings` are `SAFEARRAY(BSTR)` attributes; `IHost.DomainName` is a BSTR attribute. Official upstream XIDL confirms all three read-only attributes are present in 6.1.4, 7.0.6, 7.1.8 and 7.2.24.
2. `IHost` IIDs differ between release families, so each adapter calls the matching generated interface. The 7.2.4 and 7.2.24 `IHost` IIDs and ordered member lists are identical; the release profile maps 7.2.4 to the 7.2.24 interop namespace and a dedicated profile test covers it.
3. Commit `e78f614` adds non-null host snapshot properties, immutable copied string lists, and release-specific SAFEARRAY(BSTR)/BSTR readers in all four adapters. Contract/model tests and the live COM assertion passed in [CI run 52650417595](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52650417595), including all three jobs.

### 4. Host DVD/floppy drive inventories (verified)

1. `IHost.DVDDrives` and `IHost.FloppyDrives` are SAFEARRAY(IMedium) attributes in all four supported releases. Commit `c3faa7c` adds immutable `VirtualBoxHostDrive` snapshots to `VirtualBoxHost` and uses `ComSafeArrayMarshaller.ReadInterfaceArray<object>` to acquire each COM element.
2. Each element is wrapped in `VirtualBoxMedium` with `closeOnDispose: false`; metadata is copied and the borrowed COM reference is released. Never call `IMedium.Close` while enumerating host devices. Empty arrays are valid.
3. Contract/model tests, live COM assertions and docs passed [CI run 52652495854](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52652495854), including all three jobs.

### 5. Host video-input device inventory (verified)

1. `IHost.VideoInputDevices` is a read-only SAFEARRAY(IHostVideoInputDevice) attribute in all four supported releases. `IHostVideoInputDevice` has the same IID (`e8c25d4d-ac97-4c16-b3e2-81bd8a57cc27`) and three read-only BSTR attributes (`Name`, `Path`, `Alias`) in 6.1.4, 7.0.6, 7.1.8 and 7.2.24.
2. Commit `e0fc5fa` adds immutable `VirtualBoxHostVideoInputDevice` snapshots and release-specific SAFEARRAY readers. Each interface element is read through its matching release interface, its BSTR values are copied, and its RCW is released; no COM pointers are retained.
3. ABI/IID, immutable model and live COM tests passed [CI run 52653874334](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52653874334): Ubuntu build/test, Windows build/test (including PowerShell 5.1 smoke and multi-version TLB reconciliation), and live VirtualBox runtime integration all succeeded.

### 6. Host audio and physical drive inventories; USB source management (verified)

1. `IHost.AudioDevices` is absent from 6.1.4 and exposed in 7.0.6/7.1.8/7.2.24 as SAFEARRAY(IHostAudioDevice), IID `cfde1265-3140-4048-a81f-a1e280dfbd75`. Immutable snapshots preserve all common audio fields and the official `BuiltLin` enum spelling. `E_NOTIMPL` from a server is mapped to unavailable (`null`) only for that optional inventory; other HRESULTs propagate.
2. `IHost.HostDrives` and `IHostDrive`/`IHostDrivePartition` snapshots are implemented for 7.x only, including all drive/partition fields and 152 `PartitionType` values. Interface references and nested SAFEARRAY values are deterministically released.
3. USB source add/remove uses `IHost.addUSBDeviceSource`/`removeUSBDeviceSource` in all four supported releases. The property-name/value SAFEARRAY(BSTR) arguments are marshalled and disposed, and PowerShell commands use `ShouldProcess`. The XIDL has no `IHostUSBDeviceSource` interface or source enumeration property.
4. [CI run 52710023552](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52710023552) passed all three jobs on `5ffc3d292b4334b6a233f59a70ee4a0aef1aa605`, including Windows multi-version TLB reconciliation and live VirtualBox runtime integration.

### 7. Host audio device backend property query (verified)

1. The generated 7.0.6, 7.1.8 and 7.2.24 `IHostAudioDevice` interfaces share IID `cfde1265-3140-4048-a81f-a1e280dfbd75` and expose `GetProperty(BSTR key, BSTR* value)`; 6.1.4 has no `IHostAudioDevice` interface.
2. The current slice adds `VirtualBoxConnection.GetHostAudioDeviceProperty(deviceId, key)`, resolves the live device by UUID, passes backend-specific keys unchanged, copies the returned BSTR and releases every COM interface, BSTR and SAFEARRAY deterministically. Missing IDs and invalid inputs have explicit behavior; 6.1 fails explicitly as unsupported.
3. `Get-VBoxHostAudioDeviceProperty` exposes the read-only operation. ABI, managed-signature, validation and PowerShell export-contract tests and runtime documentation are committed in `c9b019d`; the generic reader constraint was corrected in `91617de`.
4. [CI run 52714515457](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52714515457) passed all three jobs on exact HEAD `91617de2933dc625b0af8e55c8da22e1c7d7df4e`, including Windows PowerShell 5.1 smoke, official multi-release TLB reconciliation and live VirtualBox runtime integration.

### 8. Host DVD and floppy drive finders (verified)

1. `IHost.FindHostDVDDrive(BSTR)` and `FindHostFloppyDrive(BSTR)` are present in all four supported generated COM interfaces (6.1.4, 7.0.6, 7.1.8 and 7.2.24), returning `IMedium` interfaces.
2. `VirtualBoxConnection.FindHostDVDDrive` and `FindHostFloppyDrive` preserve the COM HRESULT, reject blank names before COM access and wrap the returned interface in a release-matched `VirtualBoxMedium` with `closeOnDispose:false`. Disposing the wrapper releases the interface but never closes the host-owned device.
3. PowerShell exposes `Find-VBoxHostDVDDrive` and `Find-VBoxHostFloppyDrive`. ABI, managed-signature, validation, export-contract and conditional live-runtime tests plus docs are committed in `252c90e`.
4. [CI run 52716487211](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52716487211) passed all three jobs on exact HEAD `252c90ef142c6234458905dd33d999a2eb0a5749`, including Windows PowerShell 5.1 smoke, official multi-release TLB reconciliation and live VirtualBox runtime integration.

### 9. Host network-interface and USB-device finder methods (verified)

1. `IHost.FindHostNetworkInterfaceByName(BSTR)`, `FindHostNetworkInterfaceById(BSTR)`, `FindHostNetworkInterfacesOfType(HostNetworkInterfaceType)`, `FindUSBDeviceById(BSTR)` and `FindUSBDeviceByAddress(BSTR)` are exposed in all four supported releases.
2. The connection calls the exact release-specific COM finder, reads stable IDs/addresses from returned interfaces, maps to existing immutable snapshots, and releases all returned COM interfaces, SAFEARRAYs and BSTRs deterministically. If a device disappears between COM lookup and snapshot read, single-item methods return null.
3. PowerShell commands, ABI/enum/signature/validation/export tests, conditional live integration coverage and docs are committed in `22ec914` with the enum compatibility correction in `d3cffec`.
4. [CI run 52719039251](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52719039251) passed all jobs on exact HEAD `d3cffec`, including live VirtualBox runtime integration. The 257-export manifest/module exact-match audit passed.

### 10. Host update-agent metadata and progress operations (implemented; CI verified)

1. `IHost.UpdateHost`, `UpdateExtPack` and `UpdateGuestAdditions` exist in the 7.0.6, 7.1.8 and 7.2.24 contracts; they are absent from 6.1.4. The managed query rejects 6.1 and unsupported release families explicitly.
2. `VirtualBoxUpdateAgentInfo` is an immutable snapshot. BSTR members are copied, `DependsOn` is marshalled as SAFEARRAY(BSTR), and `SupportedChannels` as SAFEARRAY(UpdateChannel/VT_I4); both collections are copied into read-only managed collections. Returned agent interfaces are released before returning.
3. `Get-VBoxHostUpdateAgentInfo` exposes the three agent kinds. Manifest/module export sets contain 259 unique entries with exact equality; command uniqueness and delegation are tested.
4. Initial snapshot commit `707be19` passed all jobs in CI run 52765064645. SAFEARRAY marshalling and PowerShell exposure commit `7a22f6e` passed all jobs in CI run 52766309514.
5. Test commit `94beb2e` added generated enum parity and live COM reads; run 52767205774 exposed `E_NOTIMPL` (0x80004001) from `IHost.UpdateExtPack` on VirtualBox 7.2.24. Corrective commit `e8b25e8` maps this per-agent HRESULT to `NotSupportedException` and passed all jobs, including live COM integration, in run 52768117902.
6. Commit `890d2a0` adds `CheckFor`, `Download`, `Install` (owned `VirtualBoxProgress`) and synchronous `Rollback`, plus `Invoke-VBoxHostUpdateAgentOperation` with `ShouldProcess`; CI run 52772186737 passed after the offline-snapshot live-test correction. Commit `7ba1841` adds `Enabled`, `CheckFrequency`, `Channel` and `RepositoryURL` setters plus `Set-VBoxHostUpdateAgent` with four parameter sets and `ShouldProcess`. Commit `8b997ee` validates RepositoryURL as an absolute HTTPS URL before COM and corrects CheckFrequency documentation to seconds. CI run 52774543309 passed all jobs including live runtime integration. `IUpdateAgent.EventSource` is implemented for 7.0.6, 7.1.8 and 7.2.24. Typed subscriptions cover event IDs 112–115 (available/error/settings/state), with category-specific payload readers, acknowledgement on decode failure, deterministic unregister/release and explicit 6.1.4 unsupported behavior. `Register-VBoxHostUpdateAgentEvent`, `Wait-VBoxHostUpdateAgentEvent` and `Unregister-VBoxHostUpdateAgentEvent` expose the lifecycle. Official XIDL event IIDs and IDs were compared across all three 7.x releases; tests assert the stable interface GUIDs. PowerShell manifest/module export sets were checked at 263 unique entries each with exact equality. CI validation for this implementation is pending.

### 10a. Update-agent event source contract (verified)

- Official upstream XIDL 7.0.6, 7.1.8 and 7.2.24 agree on `IUpdateAgent.EventSource`, four event IDs (112–115), and the six interface IIDs (`IUpdateAgent`, `IUpdateAgentEvent`, and the available/error/settings/state event interfaces). VirtualBox 6.1.4 has no `IUpdateAgent`.
- `VirtualBoxHostUpdateAgentEvent` preserves raw update channel/severity/state/error values and exposes event-specific payload fields. `VirtualBoxHostUpdateAgentEventSubscription` serializes waits, acknowledges each received event even if payload decoding fails, unregisters once and releases owned COM references deterministically.
- `SubscribeToHostUpdateAgentEvents` dispatches against exact 7.0.6/7.1.8/7.2.24 interop namespaces. PowerShell lifecycle commands are `Register-VBoxHostUpdateAgentEvent`, `Wait-VBoxHostUpdateAgentEvent` and `Unregister-VBoxHostUpdateAgentEvent`. Tests assert event IDs and stable interface GUIDs. Manifest/module export lists contain 263 unique names with exact equality.
- [CI run 52842051734](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52842051734) passed on exact HEAD `dddb2b14918efeb7c5c43e255d21b386a882c7e0`, including live VirtualBox runtime integration. The separate COM TLB integration job was skipped; official multi-version SDK/TLB reconciliation passed.

### 10b. Complete common system-properties defaults (verified)

- Official XIDL and generated interop confirm `DefaultAudioDriver` and `ProxyMode` exist in all four supported releases. `DefaultCryptoExtPack` and `LanguageId` exist in 7.0.6/7.1.8/7.2.24 and are absent from 6.1.4.
- The immutable `VirtualBoxSystemProperties` snapshot exposes raw release-specific enum names for audio driver and proxy mode. This avoids conflating changed `AudioDriverType` numeric assignments between 6.1 and 7.x. Crypto extension pack and language ID are nullable only because the attributes do not exist in 6.1.4.
- Generated interop signatures, release-specific getter delegates, ABI tests, model tests and `docs/Runtime/Host-SystemProperties.md` are updated. [CI run 52845778781](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52845778781) passed on exact HEAD `0a058afa1b3370ecce1aa2a7af835d33de84270d`, including live VirtualBox 7.2.24 integration.

### 10c. Supported clipboard and drag-and-drop modes (verified)

- `SupportedClipboardModes` and `SupportedDnDModes` are available in all four supported release families as SAFEARRAY enum getters. Generated interop signatures and XIDL definitions confirm the stable values `Disabled=0`, `HostToGuest=1`, `GuestToHost=2`, `Bidirectional=3`.
- The immutable system-properties snapshot exposes read-only string lists, preserving release enum names and unknown future numeric values. SAFEARRAY ownership is transferred to `ComSafeArrayHandle` and values are read through `ComSafeArrayMarshaller.ReadInt32Array`.
- Added four-release ABI assertions, model property tests and runtime documentation. [CI run 52847190198](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52847190198) passed on exact HEAD `84d86e2aaf8e3c58bf56e4bdbcfd88908192a979`, including live VirtualBox runtime integration and official multi-version SDK/TLB reconciliation. The separate COM type-library integration job was skipped.

### 10d. Supported platform architectures (verified)

- Official XIDL 7.1.8/7.2.24 and generated COM declarations expose `ISystemProperties.SupportedPlatformArchitectures` as `SAFEARRAY(PlatformArchitecture)`; 6.1.4 and 7.0.6 do not define the member. The enum values are `None=0`, `x86=1` and `ARM=2`.
- `VirtualBoxSystemProperties.SupportedPlatformArchitectures` is nullable for release absence and otherwise an immutable read-only string list. The release adapters use the matching generated enum type, own/release the SAFEARRAY deterministically and preserve unknown future numeric values.
- ABI tests assert the member's exact release availability and enum values; the live runtime test reads the property on 7.2.24. [CI run 52851253597](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52851253597) passed all build/test, PowerShell 5.1, XIDL, official SDK/TLB reconciliation and live runtime jobs on exact HEAD `263d1ab067269fdb72ea6182c2cce0b36ea42ff5`. The separate COM type-library integration job was skipped.

### 10e. Supported pointing and keyboard HID types (verified)

- Official XIDL and generated COM declarations expose `SupportedPointingHIDTypes` and `SupportedKeyboardHIDTypes` as SAFEARRAY enum getters in all four release families. `USBMultiTouchScreenPlusPad=7` is available from 7.0.6; the earlier 6.1.4 enum ends at `USBMultiTouch=6`. Keyboard HID values are stable across all four releases.
- The immutable system-properties snapshot exposes both as read-only string lists. Each release adapter uses its own generated enum type; the shared SAFEARRAY reader preserves unknown future numeric values and deterministic ownership.
- Four-release ABI/enum parity tests, a live runtime assertion and `docs/Runtime/Host-SystemProperties.md` are included. [CI run 52852370661](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52852370661) passed on exact HEAD `af735f6e856438fda3f53721a4ad19a49fee991e`, including Windows PowerShell 5.1 smoke, XIDL validation, official multi-version SDK/TLB reconciliation and live VirtualBox runtime integration. The separate COM type-library integration job was skipped.

### 10f. Supported virtual filesystem types (verified)

- `ISystemProperties.SupportedVFSTypes` is present in all four pinned XIDL and generated interop release contracts as a `SAFEARRAY(VFSType)` getter. The stable enum values are `File=1`, `Cloud=2`, `S3=3` and `WebDav=4`.
- The immutable system-properties snapshot exposes a non-null read-only string list, using each release's generated enum type and deterministic SAFEARRAY ownership. Unknown future numeric values remain visible as numeric strings.
- Four-release ABI/enum assertions, a live VirtualBox runtime assertion and runtime documentation are included. [CI run 52853151309](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52853151309) passed on exact HEAD `00e2dbf40061ac4461d343d5e0bb19e2974e394d`, including Windows PowerShell 5.1 smoke, XIDL validation, official multi-version SDK/TLB reconciliation and live VirtualBox runtime integration. The separate COM type-library integration job was skipped.

### 10g. Supported import and export options (verified)

- `ISystemProperties.SupportedImportOptions` and `SupportedExportOptions` are SAFEARRAY enum getters in all four pinned releases. The common import values are `KeepAllMACs=1`, `KeepNATMACs=2`, `ImportToVDI=3`; 7.2.24 adds `KeepExtraData=4`. Export values are stable: `CreateManifest=1`, `ExportDVDImages=2`, `StripAllMACs=3`, `StripAllNonNATMACs=4`.
- The immutable snapshot exposes both lists as read-only strings, with each adapter using the matching generated release enum type and deterministic SAFEARRAY ownership. Unknown future numeric values remain visible.
- Four-release ABI/enum tests, live runtime assertions and runtime documentation are included. [CI run 52853830711](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52853830711) passed on exact HEAD `03963499115ecf082d13497b79e70efaf6bcf35e`, including Windows PowerShell 5.1 smoke, XIDL validation, official multi-version SDK/TLB reconciliation and live VirtualBox runtime integration. The separate COM type-library integration job was skipped.

### 10h. Supported recording audio and video codecs (verified)

- `ISystemProperties.SupportedRecordingAudioCodecs` and `SupportedRecordingVideoCodecs` are SAFEARRAY enum getters in all four pinned release families. Their values differ significantly between 6.1.4 and 7.x: 6.1.4 audio is `None/WavPCM/Opus` and video is `None/VP8/VP9/AV1`; 7.x adds the expanded audio codecs and `MJPEG/H262/H264/H265/H266` video codecs.
- The managed snapshot exposes non-null read-only string lists. Each adapter uses the exact generated release enum type, avoiding cross-release numeric assumptions and preserving unknown future values.
- Four-release ABI/enum tests, live runtime assertions and runtime documentation are included. [CI run 52854569045](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52854569045) passed on exact HEAD `a1fd4857c61a5c4b24f1f1694fb36c8b2d2de54a`, including Windows PowerShell 5.1 smoke, XIDL validation, official multi-version SDK/TLB reconciliation and live VirtualBox runtime integration. The separate COM type-library integration job was skipped.

### 10i. Supported recording and graphics features (verified)

- `SupportedRecordingFeatures` is present from 7.0.6; 6.1.4 does not define it. `SupportedGraphicsFeatures` is present from 7.1.8; 6.1.4/7.0.6 do not define it.
- Recording enum values are `None=0`, `Video=1`, `Audio=2`. Graphics features in 7.1.8 are `None=0`, `Acceleration2DVideo=1`, `Acceleration3D=2`; 7.2.24 removes `Acceleration2DVideo` while retaining `None` and `Acceleration3D`.
- Nullable immutable snapshot lists, release-gated adapters, four-release ABI/enum tests, live runtime assertions and docs are included. [CI run 52855422982](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52855422982) passed on exact HEAD `182846a3e3c1833c4e6aaf44ef35b3f49142a9f9`, including Windows PowerShell 5.1 smoke, XIDL validation, official multi-version SDK/TLB reconciliation and live VirtualBox runtime integration. The separate COM type-library integration job was skipped.

### 10j. Network and paravirtualization capabilities (verified)

- `SupportedNetworkAttachmentTypes` is a SAFEARRAY enum getter on `ISystemProperties` in all four pinned releases; `HostOnlyNetwork=8` is added from 7.0.6.
- `SupportedParavirtProviders` and `SupportedNetworkAdapterTypes` belong to `ISystemProperties` in 6.1.4/7.0.6. In 7.1.8/7.2.24 they belong to `IPlatformProperties`, not `ISystemProperties`; the system snapshot exposes null on those releases and the nested platform snapshot exposes the moved properties.
- Network adapter enum values differ between 6.1.4, 7.0.6 and 7.2.24. Tests assert actual interface ownership and release-specific enum names. [CI run 52857057295](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52857057295) passed on exact HEAD `4084b5b5c1f6221ca19bcb89f76cb47782d6e875`, including live runtime integration and official SDK/TLB reconciliation.

### 10k. IPlatformProperties snapshot (verified, including SupportedGuestOSTypes)

- `ISystemProperties.Platform` is present only in VirtualBox 7.1.8/7.2.24 and returns an owned `IPlatformProperties` interface reference. The adapter converts it with `FromOwnedIUnknown`, copies all supported scalar/enum values, and releases the COM interface exactly once.
- `VirtualBoxPlatformProperties` exposes `RawModeSupported`, `ExclusiveHwVirt`, serial/parallel port counts, maximum boot position and fourteen enum lists. `VirtualBoxSystemProperties.Platform` is null on 6.1.4/7.0.6 and non-null on 7.1.8/7.2.24.
- The initial snapshot passed [CI run 52858538461](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52858538461) on exact HEAD `53fff464370edea50d625f0f2a8be4dcb4ae596a`, including live VirtualBox integration and official SDK/TLB reconciliation. The separate real COM type-library integration job was skipped.
- `SupportedGuestOSTypes` is the remaining staged extension: it will capture the 40 7.1 guest-profile fields, represent the 7.2-removed `Recommended2DVideoAcceleration` as nullable, and release every returned interface reference after copying. The extension shipped in `706b29e` and passed CI run 52861079314, including a live 7.2 assertion.

### 10l. Legacy ISystemProperties platform-capability parity (verified)

- In 6.1.4/7.0.6, `ISystemProperties` exposes raw-mode/exclusive-HW-virt booleans, serial/parallel port counts, maximum boot position, firmware, UART, USB-controller, audio-controller, storage-bus, storage-controller and chipset arrays. The managed snapshot exposes nullable top-level fields for these values.
- `SupportedIommuTypes` and `SupportedTpmTypes` exist on 7.0.6 but not 6.1.4. In 7.1.8/7.2.24 these members are exposed through `IPlatformProperties`; the top-level legacy fields are null and the nested platform snapshot carries the values.
- [CI run 52860284209](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52860284209) passed on exact HEAD `3b02ff05e3e8b624177f26e57e177b6ececa2458`, including live 7.2 runtime and official SDK/TLB reconciliation.

### 10m. Remaining ISystemProperties enum lists (verified)

- Added screenshot formats, recording video-scaling modes, recording video rate-control modes, recording audio rate-control modes, graphics-controller types, clone options, autostop types, VM process priorities, port modes and audio-driver types as immutable enum-name lists.
- Normalized the 6.1 `SupportedRecordingVSMethods` and 7.x `SupportedRecordingVSModes` into `SupportedRecordingVideoScalingModes`; normalized the release-specific `SupportedRecordingVRCModes` enum into `SupportedRecordingVideoRateControlModes`. `SupportedRecordingAudioRateControlModes` is 7.0+ only.
- `SupportedGraphicsControllerTypes` is on ISystemProperties in 6.1/7.0 and moved to `IPlatformProperties.SupportedGfxControllerTypes` in 7.1/7.2. ABI, enum-value, model and live 7.2 tests are included. CI run 52861079314 passed on exact HEAD `706b29e`.

### 10n. Medium-format descriptors (verified in f9d84e1)

- `ISystemProperties.MediumFormats` is a SAFEARRAY of `IMediumFormat` interfaces in all four pinned releases. `IMediumFormat.Id`, `Name` and `Capabilities` are out-parameter getters; `Capabilities` is a SAFEARRAY of the release-specific `MediumFormatCapabilities` enum.
- The managed snapshot exposes `VirtualBoxSystemProperties.MediumFormats` as immutable `VirtualBoxMediumFormat` descriptors. The adapter owns/destroys the SAFEARRAY, consumes each interface pointer into an RCW, copies BSTR and capability values, and releases every RCW in a `finally` block.
- Four-release ABI/enum tests, defensive-copy model tests, an empty interface-SAFEARRAY regression test, a live VirtualBox runtime assertion and host-system-properties documentation are included. [CI run 52873831016](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52873831016) passed on the exact implementation commit, including official four-release SDK/TLB reconciliation and live VirtualBox runtime integration. The separate real COM type-library integration step was skipped.

### 10o. Network and USB capability query methods (verified in 1b17751)

- `GetMaxNetworkAdapters`, `GetMaxNetworkAdaptersOfType` and `GetMaxInstancesOfUSBControllerType` are on `ISystemProperties` in 6.1/7.0 and moved to `IPlatformProperties` in 7.1/7.2. The platform interface is obtained from `ISystemProperties.Platform` and must be independently leased/released.
- Release-neutral `VirtualBoxChipsetType` and `VirtualBoxNetworkAttachmentType` enums preserve the stable numeric ABI. `ARMv8Virtual` is 7.1+; `HostOnlyNetwork` is 7.0+. Unsupported values fail before COM access.
- `VirtualBoxConnection` wrappers, four-release ABI/enum tests, invalid-value/version-gating tests, live runtime assertions and host-system-properties documentation are included. [CI run 52876379391](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52876379391) passed, including the installed VirtualBox 7.2.24 live runtime integration. The separate real COM type-library integration step was skipped.

### 10p. Storage bus and controller capability queries (verified in 4eb817c)

- Storage bus limits, device-type lists and hotplug capability moved from `ISystemProperties` in 6.1/7.0 to `IPlatformProperties` in 7.1/7.2. `GetDefaultIoCacheSettingForStorageController` remains on `ISystemProperties` in all four releases.
- `GetStorageBusForStorageControllerType` and `GetStorageControllerTypesForStorageBus` are present only in 6.1/7.0; later releases must report explicit `NotSupportedException` rather than fabricate a mapping.
- `VirtualBoxConnection` exposes typed wrappers for all nine storage bus/controller queries, with owned enum SAFEARRAY cleanup, release-specific interface routing and explicit `NotSupportedException` for removed 7.1/7.2 mappings. Four-release ABI tests, argument validation tests and live 7.2 assertions are included. [CI run 52877980966](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52877980966) passed, including the installed VirtualBox runtime integration.

### 10q. CPU profile and execution-engine queries (implementation in progress)

- `GetCPUProfiles` is available from 7.0 and returns `ICPUProfile` descriptors (`Name`, `FullName`, `Architecture`). Its name filter uses simple `*` and `?` wildcard matching; 6.1 has no CPU-profile contract, and 7.0 does not define ARM CPU architectures.
- `GetExecutionEnginesForVmCpuArchitecture` is available from 7.1/7.2 and returns a SAFEARRAY of `VMExecutionEngine` values. Both APIs remain on `ISystemProperties` rather than moving to `IPlatformProperties`.
- `VirtualBoxConnection` now exposes `GetCpuProfiles` (7.0+) and `GetExecutionEnginesForVmCpuArchitecture` (7.1+), with wildcard BSTR input, immutable `VirtualBoxCpuProfile` snapshots, owned SAFEARRAY/RCW cleanup and explicit release gating. Four-release ABI tests, invalid-value/version-gating tests and live 7.2 assertions are prepared. CI is pending for the implementation commit.

### 11. Systematically close remaining Main API coverage gaps

- Use the pinned XIDL and generated COM inventories as the member-level denominator, not the catalog alone.
- For each interface/member, record release applicability, ABI evidence, managed exposure, PowerShell exposure (where appropriate), tests and disposition.
- Prioritize remaining host/system properties, host USB/source operations, machine lifecycle/configuration, console/runtime operations, media-manager operations, shared folders, network/NAT, guest properties and other partial rows.
- For each vertical slice: contract -> release adapters -> ABI tests -> runtime/COM tests -> PowerShell surface -> docs -> ledger.
- Explicitly mark intentionally unsupported, upstream-unimplemented, release-absent and evidence-blocked members.

### 12. Harden generated interop and runtime ownership

- Continue adversarial review of vtable layouts, HRESULT signatures, BSTR/SAFEARRAY/VARIANT/native memory, borrowed versus owned interfaces, lock tokens, progress objects and failure cleanup.
- Keep generated declarations reproducible; change generator/evidence inputs rather than hand-editing generated output.
- Verify every release profile and avoid ambiguous RCW type matching.

### 13. Complete PowerShell, packaging and release acceptance

- Keep public cmdlets aligned with managed capabilities and PowerShell 5.1/7 behavior. Mutations use `ShouldProcess`; parameter binding, validation, output types, help and examples are tested.
- Before each module commit, audit duplicate command declarations, manifest exports, module exports and test expectations for exact unique set equality.
- Verify clean package import, dependency inclusion, install/upgrade/rollback guidance and supported version documentation.
- Complete every item in `docs/Engineering/COMPLETION-CHECKLIST.md`; independent review must find no blocking/high-severity issues.
- Do not declare full SDK completion until the member-level release-by-release inventory has a verified disposition and all mandatory tests/evidence exist.

## Per-slice checkpoint update template

After each coherent slice, update this file with:

1. Date/time (UTC), branch and exact HEAD SHA.
2. Changed behavior and files/commits.
3. Release-specific ABI evidence and explicit unsupported cases.
4. Tests added and exact CI run URL; list every job conclusion.
5. Export audit result if PowerShell changed.
6. Known limitations, unresolved review findings and next single concrete task.

## Resume protocol

When continuing in a fresh or context-limited conversation:

1. Read this file, `docs/Engineering/PLAYBOOK.md`, `docs/Engineering/COVERAGE-LEDGER.md` and `docs/Engineering/COMPLETION-CHECKLIST.md` from `feature/v0.1`.
2. Confirm the branch still exists and compare its current HEAD with the checkpoint. If newer commits exist, inspect them and their CI before proceeding; never reset or overwrite them.
3. Inspect the latest workflow run for the exact current HEAD and every job. Treat queued/in-progress as pending, not success.
4. Resume the first incomplete item under **Ordered implementation roadmap**, or the explicitly named next task in the current checkpoint.
5. Follow the playbook's six-stage delivery loop. Update this file and the coverage ledger as evidence changes.

Suggested continuation prompt: `Resume the VirtualBox.PowerShell implementation from docs/Engineering/IMPLEMENTATION-ROADMAP.md. Re-read the playbook, coverage ledger and completion checklist; verify feature/v0.1 HEAD and CI; then continue the first incomplete roadmap item. Use ComposIO, preserve all invariants, commit only to feature/v0.1, and update the checkpoint after each verified slice. Do not stop for routine approval.`
