# Runtime release compatibility

The runtime connection factory uses `VirtualBoxReleaseProfile` and
`VirtualBoxComActivation` so COM activation is selected from an explicit API
version profile rather than silently using a generated interface from an
unrelated release.

The managed connection, machine, progress and snapshot wrappers currently
target the VirtualBox 7.2 COM interface family (generated from 7.2.24). Both
7.2.4 and 7.2.24 resolve to that family because their Main API interface
identities are compatible with the checked-in 7.2.24 declarations.

`VirtualBoxConnection.Connect()` retains the 7.2.24 default.
`VirtualBoxConnection.Connect(string interopVersion)` allows callers to pin
the API profile explicitly. Requests for 6.1, 7.0 or 7.1 are rejected before
COM activation until their strongly typed runtime adapters are implemented.
This is deliberate: the generated `IVirtualBox`, `IMachine`, `IHost` and
`ISystemProperties` IIDs differ between those release families, and casting a
raw COM object to the 7.2 declarations would be unsafe.

The version-specific generated interop declarations and release-profile
activation factories remain available for discovery and inspection. They do
not, by themselves, imply that every release is supported by the managed
runtime wrappers.

## Current implementation boundary

- Supported managed runtime family: VirtualBox 7.2.x.
- Default activation profile: 7.2.24.
- Explicitly recognized 7.2 profiles: 7.2.4 and 7.2.24 (including revision suffixes).
- Runtime adapters still required: 6.1.x, 7.0.x and 7.1.x.
