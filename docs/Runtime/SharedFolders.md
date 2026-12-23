# Machine shared folders

`VirtualBoxMachine.GetSharedFolders()` returns an immutable snapshot of the machine-level `ISharedFolder` collection. Each `VirtualBoxSharedFolder` includes its share name, host path, accessibility, writability, automount setting and mount point, and last access error. The method does not create, update or remove host or guest shares.

`SymlinkPolicy` is included when supported by the connected API (VirtualBox 7.1 and later); it is `null` for the 6.1 and 7.0 adapters, whose `ISharedFolder` contracts do not expose that property.

PowerShell exposes the inventory through `Get-VBoxMachineSharedFolder -Machine $machine` and accepts machines from the pipeline. The implementation owns the returned SAFEARRAY and releases every `ISharedFolder` COM reference after copying the metadata into managed objects.
