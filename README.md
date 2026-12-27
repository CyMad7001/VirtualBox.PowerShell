# VirtualBox.PowerShell

A version-aware PowerShell SDK for Oracle VirtualBox. The project aims to expose the VirtualBox Main API comprehensively through Windows COM, with a PowerShell-native administration layer and an extensible transport boundary for future remote management.

> **Current v0.1 scope:** The repository includes XIDL discovery and catalog generation, COM type-library inspection and ABI reconciliation, version-specific callable COM interfaces, a version-neutral .NET runtime adapter for VirtualBox 6.1/7.0/7.1/7.2, and a PowerShell module for common administration tasks. The managed runtime and cmdlet surfaces are still a subset of the complete VirtualBox Main API; comprehensive coverage remains in progress. COM activation and VM automation require Windows with a compatible registered VirtualBox installation.

## Discover XIDL

Requires the .NET 8 SDK. Obtain `VirtualBox.xidl` from a pinned VirtualBox source release and record its tag/commit and SHA-256.

```powershell
dotnet run --project src/VirtualBox.Generator -- discover `
  --input C:\src\VirtualBox\src\VBox\Main\idl\VirtualBox.xidl `
  --output artifacts\xidl-manifest.json `
  --version 7.2.0
```

## Inspect the Windows COM type library

Run on Windows with a matching VirtualBox installation and registered Main API type library:

```powershell
dotnet run --project src/VirtualBox.ComInspector -- `
  --output artifacts\com-typelib.json --major 1 --minor 3
```

Confirm the registered type-library version for the installed VirtualBox release; the version flags are explicit inputs.

## Compare API coverage

```powershell
dotnet run --project src/VirtualBox.Generator -- coverage `
  --xidl artifacts\xidl-manifest.json `
  --com artifacts\com-typelib.json `
  --output artifacts\coverage.json
```

This first pass compares normalized interface and member names, including common COM property accessor prefixes. It is a gap-finding aid, not proof of ABI equivalence.

## Generate the typed API inventory

```powershell
dotnet run --project src/VirtualBox.Generator -- catalog `
  --xidl artifacts\xidl-manifest.json `
  --output src\VirtualBox.Interop\Generated\ApiCatalog.g.cs `
  --namespace VirtualBox.Interop.Generated
```

The generated catalog deterministically inventories interfaces, attributes, methods, parameters, enums and their values, structures and fields, typedef aliases, and constants. It retains XIDL metadata as typed key/value entries and carries descriptions through to the generated records. Generated source includes its own framework imports and does not depend on the consumer project's implicit-using setting. It is deliberately **not** a callable COM interface declaration. Callable interop generation remains gated on complete XIDL semantic resolution and verified COM ABI metadata: IIDs, inheritance, vtable order, invocation kind, parameter direction, HRESULT/retval semantics, pointer depth, SAFEARRAY types and marshaling attributes.


## Generate callable COM interop

After producing a compatible reconciliation report, generate a version-specific low-level COM interface surface:

```powershell
dotnet run --project src/VirtualBox.Generator -- interop `
  --xidl artifacts/xidl-manifest.json `
  --com artifacts/com-typelib.json `
  --reconciliation artifacts/reconciliation.json `
  --output src/VirtualBox.Interop/Generated/VirtualBox.ComInterfaces.7.2.24.g.cs `
  --namespace VirtualBox.Interop.V7_2_24
```

The generator requires a compatible reconciliation report and complete vtable layouts. It emits COM-import interfaces in verified vtable order, interface GUIDs and kinds, `DispId` metadata for dual interfaces, HRESULT-preserving stdcall methods, XIDL enums, the standard `IErrorInfo` base interface and coclass activation helpers. Pointer-like Automation values (BSTR, SAFEARRAY, IUnknown/IDispatch and interface pointers) remain raw `IntPtr` values at this layer; callers must use the runtime marshalling helpers rather than assuming managed strings or arrays are automatically safe.

`tools/Test-RealVirtualBoxComInventory.ps1` uses the official VirtualBox 7.2.24 SDK type library to reconcile, generate and compile the complete 7.2.24 interop source on Windows. The checked-in generated interop surface includes release-specific interface namespaces for 6.1.4, 7.0.6, 7.1.8 and 7.2.24. The `VirtualBox.Interop` project builds for `netstandard2.0` (Windows PowerShell 5.1 compatibility) and `net8.0` (PowerShell 7.4+). CI regenerates the 7.2.24 source from the official SDK TLB and XIDL, compares it with the checked-in file, and compiles both target frameworks.

The runtime adapter factory selects the matching COM interface family for VirtualBox 6.1, 7.0, 7.1 or 7.2; it does not cast one release's interface pointer to another release's IID/vtable. The Windows real-runtime workflow validates against pinned installations of VirtualBox 6.1.50, 7.0.20, 7.1.8 and 7.2.24. The current version-neutral runtime surface includes connection and machine discovery, host and system-property inspection, machine configuration/state, launch, power-down, pause, resume, reset, guest ACPI power/sleep button events and guest ACPI/power-button status queries, VM session/process diagnostics, save-state, snapshots and progress/session lifetime handling. Network administration includes host interfaces, DHCP servers, NAT networks and port forwarding, plus VirtualBox 7+ host-only networks. Extension-pack inventory/install/removal, cloud network/provider/profile inventory and profile configuration, and global/machine extra-data access are also exposed. This is not yet a complete managed projection of every Main API member.


### Accessing the full release-specific COM surface

The managed runtime currently offers a convenient version-neutral subset. Advanced callers can reach additional interfaces implemented by the connected VirtualBox root object without waiting for a dedicated wrapper to be added. Use `GetRootInterface<TInterface>()` with an interface generated in the selected release namespace:

```csharp
using VirtualBox.Runtime;
using VirtualBox.Interop.V7_2_24;

using var connection = VirtualBoxConnection.Connect("7.2.24");
using var virtualBox = connection.GetRootInterface<IVirtualBox>();
Console.WriteLine(virtualBox.Value.Version);
```

The method performs an explicit COM `QueryInterface` using the generated interface GUID and returns a disposable lease over the typed runtime-callable wrapper. Dispose the lease when finished. For interfaces obtained from other Main API objects (for example, a machine, host or medium), use `ComInterfaceReference.FromObject(value).QueryInterface<TInterface>()`; do not cast interface pointers between VirtualBox release namespaces.

## Create and register a virtual machine

Machine definition creation and registration are separate operations. The managed API and PowerShell module expose both steps:

```powershell
$machine = New-VBoxMachine -Name 'Build VM' -OSTypeId 'Ubuntu_64' -Group '/Development'
Register-VBoxMachine -Machine $machine
```

`New-VBoxMachine` returns an unregistered machine definition, `Register-VBoxMachine` registers it, `Set-VBoxMachine` batches common configuration changes, and `Remove-VBoxMachine` unregisters/deletes configuration with an explicit media-cleanup policy. The create/register/remove path passes the opt-in Windows runtime matrix; the registered-machine configuration setter integration test passes across VirtualBox 6.1, 7.0, 7.1 and 7.2, including video-memory read/write/restore.

## Runtime library

`VirtualBox.Runtime` targets `netstandard2.0` and `net8.0`. The `netstandard2.0` build is suitable for Windows PowerShell 5.1 and older PowerShell 7 hosts; `net8.0` is available for PowerShell 7.4 and later. It provides explicit ownership helpers for BSTRs, VARIANTs, SAFEARRAYs and COM interface pointers, and translates failing HRESULTs into `VirtualBoxComException` with the operation name and original code.

`VirtualBoxMachine` exposes common identity/configuration/state properties, release-neutral setters for name, description, OS type, groups, CPU count, memory size and video-memory size (VRAMSize), and lifecycle operations including launch, power-down, pause, resume, reset, save-state, snapshots and managed unregister/delete-config. Call `SaveSettings()` after batching configuration changes.

```csharp
using VirtualBox.Runtime;

using var virtualBox = VirtualBoxConnection.Connect();
Console.WriteLine($"VirtualBox {virtualBox.Version}");

foreach (var machine in virtualBox.GetMachines())
{
    using (machine)
        Console.WriteLine($"{machine.Name}: {machine.State}");
}

using var target = virtualBox.FindMachine("my-vm");
using (var start = target.Launch("headless"))
    start.WaitForCompletion();
```

The runtime uses separate strongly typed adapters for the generated `VirtualBox.Interop.V6_1_4`, `V7_0_6`, `V7_1_8` and `V7_2_24` interface sets, while keeping the public machine/connection contracts version-neutral. Raw COM access remains available through the wrapper raw-object members for advanced scenarios. SAFEARRAY helpers currently support one-dimensional BSTR and interface arrays; other array shapes and element types remain explicit low-level work. The generated API catalog describes the wider Main API, but catalog entries are not automatically callable managed wrappers.

## Runtime feature guides

The version-neutral managed runtime and PowerShell cmdlets have focused guides:

- [DHCP servers](docs/Runtime/DhcpServers.md)
- [NAT networks and port forwarding](docs/Runtime/NatNetworks.md)
- [Host networking](docs/Runtime/HostNetworking.md) and [host-only networks](docs/Runtime/HostOnlyNetworks.md)
- [Extension packs](docs/Runtime/ExtensionPacks.md)
- [Global and machine extra data](docs/Runtime/ExtraData.md)
- [Cloud networks](docs/Runtime/CloudNetworks.md), [cloud providers](docs/Runtime/CloudProviders.md), and [cloud profiles](docs/Runtime/CloudProfiles.md)
- [All runtime guides](docs/Runtime/README.md)

## PowerShell module

The module packages the `netstandard2.0` runtime and interop assemblies for Windows PowerShell 5.1 and PowerShell 7. See the [module guide](module/VirtualBox.PowerShell/README.md) for installation, supported commands and usage examples.

## Build and test

```powershell
dotnet build VirtualBox.PowerShell.sln --configuration Release
dotnet test VirtualBox.PowerShell.sln --configuration Release --no-build
```

CI builds and tests on Windows and Linux. Windows CI reconciles the official COM type-library corpus and runs real VM lifecycle integration against pinned VirtualBox 6.1.50, 7.0.20, 7.1.8 and 7.2.24 installations. Runtime activation and end-to-end automation require a registered VirtualBox installation.

## Architecture and licensing

See [Discovery architecture](docs/Architecture/Discovery.md), [Runtime adapters](docs/Architecture/Runtime-Adapters.md) and [Versioning](docs/Architecture/Versioning.md). The MIT license applies to original project code only; it does not relicense Oracle's upstream source, XIDL, XSLT or generated artifacts. Review upstream licensing before redistributing derived outputs.

## Reconcile XIDL and COM interface metadata

After producing the XIDL manifest and the schema 1.4 COM type-library inventory, run the cross-source identity and vtable checks:

```powershell
dotnet run --project src/VirtualBox.Generator -- reconcile `
  --xidl artifacts\xidl-manifest.json `
  --com artifacts\com-typelib.json `
  --output artifacts\reconciliation.json
```

The report compares XIDL UUIDs with COM IIDs, verifies declared base-interface relationships (including dual-interface vtable views), resolves inherited vtable slots from type-library offsets, matches methods and property accessors, and checks HRESULT/retval projection, parameter directions/types, pointer depth, SAFEARRAY markers and optional flags. Exit code `0` means the checked interfaces/layouts/members are compatible; `2` means reconciliation found errors. The `reconcile` command validates the XIDL and type-library evidence; a compatible report is a prerequisite for callable interop generation. See [COM method ABI reconciliation](docs/Architecture/COM-Method-ABI-Reconciliation.md) for the checks and remaining limitations.
