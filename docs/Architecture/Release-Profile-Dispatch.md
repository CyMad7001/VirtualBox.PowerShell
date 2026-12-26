# Release-profile COM dispatch

## Invariant

Every release-specific Main API call must use the exact VirtualBox interop family selected when the connection or machine adapter is created. Do not select a generated COM interface by pattern-matching the runtime callable wrapper (RCW) with `is` or `switch` type cases. A newer VirtualBox COM object can expose compatibility interfaces from older releases, so the first matching type may not represent the ABI selected for the connection.

## Sources of release identity

- `VirtualBoxConnection` retains the `VirtualBoxReleaseProfile` used to create its runtime adapter. Root-level media enumeration, opening and creation dispatch through that profile.
- `VirtualBoxMachine` derives its namespace from the generic release-specific machine adapter. `GetDispatchContext` captures the adapter's raw object and namespace together for unregistered-machine operations.
- `VirtualBoxMedium` receives and retains the namespace from its connection or machine factory. All medium operations, related-medium calls and `Close` dispatch through that namespace. Source, target and parent medium wrappers must have the same namespace.

## Typed interface access

`GetRootInterface<TInterface>`, `GetHostInterface<TInterface>`, `GetSystemPropertiesInterface<TInterface>`, `VirtualBoxMachine.GetInterface<TInterface>` and `VirtualBoxMedium.GetInterface<TInterface>` reject interface types whose namespace does not match the owning wrapper's release family. This prevents a caller from accidentally requesting an interface generated for a different ABI.

## Adding a release family

When adding a new release adapter, update the release profile and each explicit namespace dispatch table. Propagate the namespace through every wrapper factory and add installed-server integration coverage for root operations, machine operations, medium operations and disposal. A new release must not be considered supported merely because an RCW can be cast to an older generated interface.
