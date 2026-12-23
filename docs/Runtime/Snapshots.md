# Snapshot metadata

The release-neutral runtime exposes the machine's current snapshot as an immutable `VirtualBoxSnapshot` value through `VirtualBoxMachine.GetCurrentSnapshotInfo()`. It returns `null` when the machine has no current snapshot. The value contains the snapshot ID, name, description, VirtualBox timestamp (milliseconds since the Unix epoch), and direct-child count.

The PowerShell module exposes the same read-only view with `Get-VBoxCurrentSnapshot -Machine $machine`. Its `TimeStamp` property is converted to a `DateTimeOffset`.

The implementation reads `IMachine.CurrentSnapshot` and the corresponding `ISnapshot` attributes from the generated release-specific COM contract. The returned COM interface is released after the metadata is copied; no raw snapshot RCW escapes the adapter. This metadata query does not lock the machine or mutate snapshot state.
