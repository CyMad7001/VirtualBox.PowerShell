# Medium clone operations

`VirtualBoxMedium` carries the exact interop namespace selected by its connection or machine adapter. Medium operations dispatch from that negotiated release profile, not from `is` checks against the RCW: a newer COM object may expose compatibility interfaces from older releases. `CloneTo` and `CloneToBase` therefore dispatch to the correct `IMedium` ABI for VirtualBox 6.1, 7.0, 7.1 and 7.2. `ResizeAndCloneTo` dispatches for 7.0, 7.1 and 7.2 and throws `NotSupportedException` for 6.1, where the Main API interface does not expose that method.

The variant argument is marshalled as `SAFEARRAY(VT_I4)` using the generated `MediumVariant` enum values. Source, target and optional parent wrapper lifetime locks are acquired in a stable per-instance order to prevent cross-medium lock inversion. The target and optional parent are checked for release-family compatibility; each temporary owned interface pointer is released in a `finally` path. The returned `IProgress` is wrapped in `VirtualBoxProgress`.

Clone operations are asynchronous. Keep the source, target and optional parent medium handles open until the progress operation completes, and explicitly call `WaitForCompletion()` before disposing the progress handle. The current progress wrapper only waits automatically for operations associated with a session; medium clone operations have no session dependency.

`IMedium.MergeTo` is exposed for all four release families. It is destructive: VirtualBox deletes the source and intermediate differencing media. `VirtualBoxProgress` accepts a one-shot completion callback; the source wrapper is invalidated and its COM reference released only after `WaitForCompletion` reports success. Disposing a merge progress wrapper waits for completion before releasing the progress interface. If the asynchronous operation fails, the callback is not run and the source wrapper remains valid. `Merge-VBoxMedium` uses high-impact `ShouldProcess` confirmation and supports `-WhatIf`. Other wrappers held by callers for intermediate media cannot be discovered by the runtime and must be disposed by the caller.


The same release-profile rule applies to machine partial operations and connection-level root access. See [Release-profile COM dispatch](Release-Profile-Dispatch.md) for the repository-wide invariant.
