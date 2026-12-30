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
- HEAD before the structured-error/XIDL-correction commit: `d98685efc62453b68430fd97d7d1563c4474f37a` (`fix(runtime): correct guest event interface readers`).
- Latest CI: [run 52643187478](https://github.com/CyMad7001/VirtualBox.PowerShell/actions/runs/52643187478), attempt 2, completed successfully for `d98685efc62453b68430fd97d7d1563c4474f37a`. Ubuntu and Windows build/test jobs passed; Windows PowerShell 5.1 smoke testing and multi-version COM release-corpus validation passed; live VirtualBox runtime integration passed. Attempt 1 hit the hosted VM `PowerDown().WaitForCompletion` `E_FAIL` at `VirtualBoxRuntimeIntegrationTests.cs:364`; rerunning only the failed job succeeded. No test was suppressed or weakened.
- Latest recorded PowerShell export audit: 247 unique manifest exports and 247 unique root-module exports, exact set equality. Repeat the audit after any command-surface change.
- Recent completed vertical slices: guest-process event subscriptions and PowerShell cmdlets; guest-directory event subscriptions and cmdlets; guest process enumeration and guest session file/directory collection snapshots; guest file/directory handles, process streams/status/creation flags/environment; guest-to-guest copy/move; host-only network lifecycle/configuration. See `docs/Engineering/COVERAGE-LEDGER.md` and Git history for evidence.
- Completed slice: typed guest-process event payloads are committed in `5a0aa7e` and compiler-fixed in `d98685e`. All four release bridges expose immutable PID/registration/state/input/output payloads; the corrected CI run passed all three jobs, including live runtime integration. Active correction/slice: official XIDL tags v6.1.4, v7.0.6, v7.1.8 and v7.2.24 confirm process/directory state-change `Error` is an `IVirtualBoxErrorInfo` interface, not BSTR. The 7.1.8/7.2.24 `IGuestDirectoryReadEvent.Groups` member is a single `wstring`, not a SAFEARRAY (upstream XIDL has a TODO for future array support); `IGuestProcessInputNotifyEvent` is declared but marked not implemented. A bounded, owned error-info-chain snapshot reader, corrected process/directory error marshalling and directory payload readers/tests/docs are prepared locally. The changes are not committed and are pending CI verification. Guest-session event-specific payloads remain pending.
- No dedicated rolling execution checkpoint existed before this file. Existing `COMPLETION-CHECKLIST.md`, `COVERAGE-LEDGER.md` and `PLAYBOOK.md` remain in place.

## Ordered implementation roadmap

### 1. Complete typed guest event payloads (active workstream)

1. Process event category payloads (PID, registration flag, raw status, input/output stream metadata and output bytes) were implemented and passed all CI jobs on `d98685e` (run 52643187478 attempt 2). The current follow-up corrects state-change `Error` marshalling to a structured `IVirtualBoxErrorInfo` snapshot across all four releases; commit is prepared; CI verification is pending.
2. Directory event payloads (registered flag, state/error, read path, `IFsObjInfo` metadata, owner and raw `Groups` string) are prepared for SDK 7.1.8/7.2.24 only. The current XIDL defines `Groups` as one `wstring`, not a SAFEARRAY; do not split or reinterpret it. Commit and CI verification are pending. Keep 6.1.4/7.0.6 explicitly unsupported.
3. Upstream XIDL declares `OnGuestProcessInputNotify` but marks it not implemented. Preserve its ABI reader for forward compatibility, but do not claim VirtualBox currently emits the event.
4. The shared `IVirtualBoxErrorInfo` reader snapshots result code/detail, interface ID, component, text and the `Next` chain; it caps the chain at 32 nodes and owns/releases each COM interface deterministically.
5. Validate null pointers, HRESULT failures, event-type/interface mismatches, BSTR/SAFEARRAY marshalling, COM reference ownership and cleanup on exceptions. Event payloads must be read before `IEventSource.EventProcessed`; acknowledgement must still be attempted if conversion fails.
6. Add release-by-release ABI tests, payload model tests, malformed/null/failure tests, subscription lifecycle tests and docs. Run CI and inspect every job/log before marking this workstream complete.
7. After process and directory event payloads are verified, audit `IGuestSession` event-source interfaces and their event-specific payloads across all four releases.

### 2. Finish guest-session event and collection coverage

- Audit `IGuestSession` event-source interfaces and event-specific payloads across all four release profiles.
- Complete documented guest session/process/directory/file operations and real-runtime validation; preserve the distinction between remote snapshots and locally owned handles.
- Track unsupported upstream `E_NOTIMPL` methods explicitly; do not fabricate support for them.

### 3. Systematically close Main API coverage gaps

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
