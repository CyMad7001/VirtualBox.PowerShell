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

## Current checkpoint (verified 2026-12-29 UTC)

- Branch: `feature/v0.1`.
- HEAD before the next IHost device/USB source commit: `c3faa7c6e72ff947cf15f0a5762691b6fba496c7` (`feat(runtime): snapshot host DVD and floppy drives`).
- Latest CI: [run 52652495854](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52652495854), attempt 1, completed successfully for `c3faa7c6e72ff947cf15f0a5762691b6fba496c7`. Ubuntu and Windows build/test jobs, Windows PowerShell 5.1 smoke testing, upstream XIDL validation, official multi-version COM TLB reconciliation and the separate live VirtualBox runtime integration job all passed.
- Latest recorded PowerShell export audit: 247 unique manifest exports and 247 unique root-module exports, exact set equality. Repeat the audit after any command-surface change.
- Recent completed vertical slices: guest-process event subscriptions and PowerShell cmdlets; guest-directory event subscriptions and cmdlets; guest process enumeration and guest session file/directory collection snapshots; guest file/directory handles, process streams/status/creation flags/environment; guest-to-guest copy/move; host-only network lifecycle/configuration. See `docs/Engineering/COVERAGE-LEDGER.md` and Git history for evidence.
- Completed slice: typed guest-process event payloads are committed in `5a0aa7e` and compiler-fixed in `d98685e`. All four release bridges expose immutable PID/registration/state/input/output payloads; the corrected CI run passed all three jobs, including live runtime integration. Active correction/slice: official XIDL tags v6.1.4, v7.0.6, v7.1.8 and v7.2.24 confirm process/directory state-change `Error` is an `IVirtualBoxErrorInfo` interface, not BSTR. The 7.1.8/7.2.24 `IGuestDirectoryReadEvent.Groups` member is a single `wstring`, not a SAFEARRAY (upstream XIDL has a TODO for future array support); `IGuestProcessInputNotifyEvent` is declared but marked not implemented. Process, directory and guest-session event payloads are committed and CI-verified through `0ce6163`; the next workstream is the remaining Main API coverage audit, starting with the explicit gaps below.
- No dedicated rolling execution checkpoint existed before this file. Existing `COMPLETION-CHECKLIST.md`, `COVERAGE-LEDGER.md` and `PLAYBOOK.md` remain in place.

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

### 6. Next active slice: host audio device inventory

1. Official upstream XIDL v6.1.4 does not define `IHost.AudioDevices` or `IHostAudioDevice`; v7.0.6, v7.1.8 and v7.2.24 expose `IHost.AudioDevices` as SAFEARRAY(IHostAudioDevice). The device IID is `cfde1265-3140-4048-a81f-a1e280dfbd75` in all three releases.
2. The common device ABI contains BSTR UUID/name, `AudioDeviceType`, `AudioDirection`, three BOOL properties (`DefaultIn`, `DefaultOut`, `IsHotPlug`) and `AudioDeviceState`. All enum numeric values are identical across 7.x. The managed snapshot preserves the official `BuiltLin` spelling and raw values.
3. The implementation adds immutable `VirtualBoxHostAudioDevice` snapshots. `VirtualBoxHost.AudioDevices` is null on 6.1 (member absent) and a non-null immutable list on 7.x (possibly empty); each SAFEARRAY element is read with the exact release-specific interface and deterministically released. The per-device `getProperty` method remains a separate live-query gap.
4. ABI/IID/enum, model immutability/version-gating and live integration tests are prepared. The live 7.2.24 server returns `E_NOTIMPL` for `AudioDevices`; the first guard was mistakenly applied only to `HostDrives`, and the live test exposed it. The audio reader now has the same narrow E_NOTIMPL-to-null handling; all other COM failures still propagate. Verification is pending in the next CI run.
5. `IHost.HostDrives`/`IHostDrive`/`IHostDrivePartition` snapshots are implemented for 7.x only: all drive/partition members and all 152 `PartitionType` values are mapped to immutable snapshots. CI run 52709009306 passed both platform build/test jobs and multi-version TLB reconciliation, but its live integration exposed the missing audio guard; rerun with the corrected guard is pending.
6. The next API slice is USB source operations: `IHost.addUSBDeviceSource`/`removeUSBDeviceSource` are present in all four releases, with no `IHostUSBDeviceSource` interface. Connection methods, BSTR/SAFEARRAY marshalling, PowerShell `ShouldProcess` commands, ABI/export tests and docs are prepared locally; commit and CI verification are pending. Continue remaining `IHost`/`ISystemProperties` members and the wider Main API coverage matrix.

### 6. Systematically close remaining Main API coverage gaps

- Use the pinned XIDL and generated COM inventories as the member-level denominator, not the catalog alone.
- For each interface/member, record release applicability, ABI evidence, managed exposure, PowerShell exposure (where appropriate), tests and disposition.
- Prioritize remaining host/system properties, host USB/source operations, machine lifecycle/configuration, console/runtime operations, media-manager operations, shared folders, network/NAT, guest properties and other partial rows.
- For each vertical slice: contract -> release adapters -> ABI tests -> runtime/COM tests -> PowerShell surface -> docs -> ledger.
- Explicitly mark intentionally unsupported, upstream-unimplemented, release-absent and evidence-blocked members.

### 4. Harden generated interop and runtime ownership

- Continue adversarial review of vtable layouts, HRESULT signatures, BSTR/SAFEARRAY/VARIANT/native memory, borrowed versus owned interfaces, lock tokens, progress objects and failure cleanup.
- Keep generated declarations reproducible; change generator/evidence inputs rather than hand-editing generated output.
- Verify every release profile and avoid ambiguous RCW type matching.

### 5. Complete PowerShell, packaging and release acceptance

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
