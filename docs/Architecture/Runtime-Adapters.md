# Runtime adapters

## Release-specific COM interfaces

VirtualBox Main API COM interfaces are not interchangeable across release families. Interface identifiers, vtable layouts and some enum contracts differ between releases. The runtime therefore keeps a distinct generated interop namespace for each supported baseline and selects a matching adapter at connection time. It must not cast an interface pointer from one release family to another.

| Runtime family | Generated interop baseline | Real-runtime CI installation |
|---|---|---|
| 6.1 | `VirtualBox.Interop.V6_1_4` | 6.1.50 |
| 7.0 | `VirtualBox.Interop.V7_0_6` | 7.0.20 |
| 7.1 | `VirtualBox.Interop.V7_1_8` | 7.1.8 |
| 7.2 | `VirtualBox.Interop.V7_2_24` | 7.2.24 |

`VirtualBoxConnection.Connect(apiVersion)` validates the requested version and chooses the corresponding adapter. Public connection and machine wrappers remain release-neutral; the adapter owns the strongly typed calls into the generated COM interface for that family.

## Session and progress lifetime

VirtualBox operations that inspect or control a running VM use a shared machine lock. The runtime creates an `ISession`, locks the machine, obtains the session's `IConsole` when needed, performs the operation, unlocks the caller session and releases COM references in a defined order. Session cleanup is part of the operation contract, not optional housekeeping.

Asynchronous operations return a progress wrapper that owns the COM `IProgress` reference and the associated session resources. Callers should wait for completion and dispose the wrapper. The launch caller-session lock is distinct from the VM process session; unlocking the caller session must not be confused with waiting for the VM process itself to stop.

For headless launch tests, the harness waits until the `VBoxHeadless` frontend has entered its event loop before issuing `SaveState`. This ensures the frontend is processing state-change events and can exit after the VM reaches the saved state. The real-runtime test also waits for the event loop after relaunch before continuing with online snapshot operations.

## Current managed runtime surface

The version-neutral runtime currently covers:

- VirtualBox connection/version discovery, machine enumeration and lookup, host information and system properties.
- Machine identity, description, OS type, state, CPU count and memory size, plus settings save.
- Headless/GUI process launch, power-down, pause, resume, reset, guest ACPI power/sleep button events, guest ACPI/power-button status queries, VM session-state/process diagnostics and save-state.
- Snapshot creation/deletion and progress completion.

When a VM is running, `VirtualBoxMachine.GuestEnteredAcpiMode` and `VirtualBoxMachine.PowerButtonHandled` query the corresponding `IConsole` status values. These properties require a live console session. `VirtualBoxMachine.SessionState` and `SessionProcessId` expose `IMachine.SessionState` and `IMachine.SessionPID` without acquiring a console session; a stopped VM reports no controlling process (PID 0).

The XIDL discovery/catalog pipeline describes a much wider portion of the Main API, but that inventory is not itself a complete managed wrapper. Storage controllers, media, network adapters, guest properties, shared folders, USB, audio and many other interfaces still need higher-level runtime projections.

## Validation

CI builds and runs the unit suite on Windows and Linux. The Windows manual runtime workflow installs the pinned VirtualBox release selected by `-ReleaseFamily` and exercises connection, machine lookup, launch, console controls, save-state/resume, snapshot operations and shutdown. The currently validated installations are listed in the table above.

Example:

```powershell
./tools/Test-RealVirtualBoxRuntime.ps1 -ReleaseFamily '7.2'
```

COM activation and real VM automation require Windows and an installed/registered VirtualBox build. The generator, catalog and non-COM validation components remain usable cross-platform.
