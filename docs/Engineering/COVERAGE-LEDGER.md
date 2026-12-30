| Host/system properties, host network and USB | Partial | Host hardware/OS snapshots, host network interfaces and USB inventory/filter management; processor speed/description/features, MAC generation, UTC time, CPU architecture, CPUID and execution-engine support; 7.2.4+ host DNS `NameServers`, `DomainName` and `SearchStrings` are now implemented locally as immutable snapshots, pending CI. | Next audit: DVD/floppy/audio/video inventories, USB source operations and remaining IHost members. |

This ledger is the source of truth for claims about callable managed and PowerShell coverage. The generated XIDL catalog and generated COM inventory are metadata/discovery outputs, not proof that an operation is exposed by the managed SDK.

## Status definitions

- **Implemented** — public managed contract, all supported release adapters, validation, deterministic lifetime and tests exist.
- **Partial** — only some release families, parameters, states or public layers are implemented.
- **Discovered** — present in XIDL/catalog/COM inventory but not fully callable through the managed contract.
- **Not started** — no verified managed implementation.
- **Blocked** — required authoritative ABI/runtime evidence is unavailable.

## Baseline release corpus

| XIDL / generated interop baseline | XIDL interfaces | Runtime family |
|---|---:|---|
| 6.1.4 | 196 | 6.1 |
| 7.0.6 | 226 | 7.0 |
| 7.1.8 | 242 | 7.1 |
| 7.2.4 | 242 | 7.2 compatibility corpus |
| 7.2.24 | 242 | 7.2 |

Real installed-runtime CI targets: 6.1.50, 7.0.20, 7.1.8 and 7.2.24.

## Current managed surface (initial ledger)

| Area | Current status | Evidence / notes | Next work |
|---|---|---|---|
| XIDL discovery, semantic model and catalog | Implemented | Release corpus tests and deterministic catalog generation | Expand semantic coverage only when upstream constructs require it |
| COM interface/type-library reconciliation and generation | Implemented for verified corpus | ABI, vtable, SAFEARRAY, coclass and type-resolution checks; generated files compile | Continue adversarial ABI/marshalling review |
| Connection, version detection, machine enumeration/lookup and media opening | Partial | Per-release adapters; release-family selection; GetMachines/FindMachine; OpenMedium returns a disposable medium wrapper; medium metadata, Close and COM ownership; Windows runtime validation on VirtualBox 6.1, 7.0, 7.1 and 7.2 | CreateMedium/New-VBoxMedium, GetMedia/FindMedium/Get-VBoxRegisteredMedium and IMedium CreateBaseStorage and CreateDiffStorage, DeleteStorage, Resize, Compact and MoveTo are exposed with release-aware dispatch; MediumVariant arrays use SAFEARRAY(VT_I4) rather than BSTR arrays, borrowed medium handles and owned progress handles; PowerShell storage-operation commands New-VBoxMediumStorage, New-VBoxDifferencingMediumStorage, Remove-VBoxMediumStorage, Resize-VBoxMedium, Compact-VBoxMedium and Move-VBoxMedium apply ShouldProcess and return asynchronous progress handles; LockRead/LockWrite return owned IToken-backed VirtualBoxMediumLock handles with explicit Abandon/retry and active-lock disposal protection; CloneTo and CloneToBase dispatch across 6.1–7.2; ResizeAndCloneTo is available on 7.0+ and fails explicitly on 6.1; PowerShell Copy-VBoxMedium, Copy-VBoxMediumBase, Resize-VBoxMediumClone and Lock-VBoxMediumRead/Lock-VBoxMediumWrite/Unlock-VBoxMedium commands expose these operations; medium dispatch and wrapper construction use the negotiated release profile rather than ambiguous RCW type matching; live lock-token lifecycle integration passes on VirtualBox 6.1, 7.0, 7.1 and 7.2; live MergeTo destructive source-wrapper invalidation passes on 7.0, 7.1 and 7.2; the 6.1 profile exposes SupportsMergeTo=false and fails fast with NotSupportedException because VirtualBox 6.1.50 crashes VBoxSVC's createMerge worker with both media in Created state (RPC 0x800706BE); clone/resize-clone fixture across all four installed release families |
| Machine identity/configuration/state and common lifecycle | Partial | Launch, save-state, power-down, pause/resume/reset, snapshots and session diagnostics; the release-aware IMachine.GraphicsAdapter / IGraphicsAdapter.VRAMSize getter/setter uses explicit owned-interface leases and registered write-lock dispatch; live read/write/restore integration passes on 6.1, 7.0, 7.1 and 7.2 | Expand remaining Main API lifecycle methods |
| Host/system properties, host network and USB | Partial | Managed host snapshots; system-properties snapshots expose MinGuestVRAM, MaxGuestVRAM and InfoVDSize through matching generated getters across 6.1–7.2; disk-space warning/error thresholds are nullable only for E_NOTIMPL; log-history count, logging level, VRDE/WebService auth libraries, default VRDE extension pack, autostart path, additions ISO, frontend and proxy URL; network-interface and USB-device enumeration; host USB filters support create/update/insert/remove/enumerate with release-aware settings. The host snapshot now includes 7.2.4+ NameServers/DomainName/SearchStrings using SAFEARRAY(BSTR)/BSTR readers; model/ABI/live tests and docs are prepared locally, pending commit/CI. | Continue audit of DVD/floppy/audio/video inventories, USB source operations and remaining host/system-properties members. |
| Guest properties, storage controllers, media attachments, network adapters, NAT engines, shared folders, USB controllers/filters | Partial | Guest properties read/list/set/delete; storage controllers add/remove/configure; media open/close/metadata and attach/detach; machine shared folders list/create/remove; machine USB filters now enumerate through the official IMachine.USBDeviceFilters → IUSBDeviceFilters collection and support create/update/remove through registered-machine write locks and exact release dispatch for 6.1–7.2; network adapter snapshot plus release-aware configuration of adapter type, enabled state, MAC, attachment, bridged/host-only/internal/NAT interfaces, generic driver, cable, promiscuous policy, tracing, boot priority, bandwidth group, CloudNetwork, HostOnlyNetwork (7.0+ API surface; nullable when the COM server returns E_NOTIMPL, explicit writes translate E_NOTIMPL to NotSupportedException), LineSpeed and generic GetProperty/SetProperty; NAT engine snapshot and partial configuration, network-buffer settings, release-gated LocalhostReachable/ForwardBroadcast/EnableTFTP/NatMRU/IPv6 properties, TCP/UDP redirect add/remove; registered changes use the machine write-lock path; unregistered-machine partials dispatch by the adapter's exact interop namespace rather than RCW type-pattern matching; typed machine interface leases reject mismatched release namespaces; explicit E_NOTIMPL reads are nullable and writes raise NotSupportedException; Exact-commit installed-runtime verification of the new NAT surface passed on VirtualBox 6.1.50, 7.0.20, 7.1.8 and 7.2.24 (workflow runs 52036859585, 52036859601, 52036859554 and 52036859616 on commit 032d3bb); the same matrix also validates machine USB filter lifecycle and release-specific port formatting | Complete exact-commit release-family NAT runtime verification; continue runtime console, shared folders, media-manager lookup/create/clone and remaining guest-property members |
| Machine creation/configuration/registration | Partial | Release-aware CreateMachine/RegisterMachine/OpenMachine; OpenMachine uses the 6.1 passwordless ABI and SecureString/BSTR password on 7.0+; encrypted CreateMachine accepts VM-level AES-128/AES-256 cipher, password ID and SecureString password through zero-freed BSTR; 6.1 encrypted creation is explicitly rejected and tested; 7.x encrypted creation is statically skipped only when the runner has no extension pack; setters for name, description, OS type, groups, CPU count, memory size, video-memory size (VRAMSize), CPU execution cap, snapshot folder and machine extra data; registered-machine setters use a write-locked mutable session proxy and save before unlock; unregistered creation objects use the direct IMachine.SaveSettings ABI before registration; managed Unregister/DeleteConfig; New-VBoxMachine, Open-VBoxMachine, Register-VBoxMachine, Set-VBoxMachine, Set-VBoxMachineExtraData and Remove-VBoxMachine cmdlets; Windows/Ubuntu builds and contract tests pass | Verify encrypted CreateMachine/OpenMachine round-trip on an extension-pack-equipped runner; audit per-release writable configuration members and implement remaining machine lifecycle/configuration methods |
| Session, console, progress and COM resource ownership | Partial | Explicit handles, progress and session disposal tests | Continue failure-path/real-runtime stress testing |
| PowerShell command surface | Partial | Module packaging and 5.1/7 smoke tests; network adapter get/set and property cmdlets; NAT engine get/set and TCP/UDP redirect add/remove cmdlets with WhatIf/Confirm; Set-VBoxMachine accepts -VRAMSize, Get-VBoxMachineSummary projects VRAMSizeMB, and PowerShell smoke tests assert both surfaces | Add commands for remaining completed managed vertical slices (medium backing-storage and destructive merge operations now exposed) |
| Complete Main API projection | Discovered | Catalog is broader than managed wrappers | Track every XIDL member and publish measured coverage only |

| Guest control sessions | High | Implemented | Session/process/directory event subscriptions; process events expose PID, registration, raw status, structured `IVirtualBoxErrorInfo`, stream handles/processed count and defensive output bytes across all four SDKs; directory events expose registration/state/read payloads, owned `IFsObjInfo` metadata, owner and raw `Groups` wstring on 7.1.8/7.2.24 only; session events expose session ID, registration, raw status and structured errors across all four SDKs. Upstream marks process input-notify unimplemented. Run 52647048331 passed all jobs. |

## Required evidence before changing a row to Implemented

- Public managed API and any intended PowerShell command exist.
- Every supported release family is implemented or explicitly version-gated.
- ABI evidence is recorded for each family.
- Tests cover validation, successful calls, HRESULT failures and ownership cleanup.
- Windows installed-runtime integration passes where a real VirtualBox host is required.
- Both supported PowerShell hosts pass when the module surface changes.
- Documentation and examples match the actual behavior.

Do not convert qualitative status into a percentage unless the member-level denominator, excluded members, version applicability and test evidence are generated and reviewable.

