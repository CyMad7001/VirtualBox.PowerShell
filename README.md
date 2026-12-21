# VirtualBox.PowerShell

A version-aware PowerShell SDK for Oracle VirtualBox. The project aims to expose the VirtualBox Main API comprehensively through Windows COM, with a PowerShell-native administration layer and an extensible transport boundary for future remote management.

> **Early development:** v0.1 provides XIDL discovery, Windows COM type-library inventory, ABI reconciliation, deterministic C# API-catalog generation, low-level callable COM interfaces and an initial .NET runtime for core machine lifecycle operations. The PowerShell module and comprehensive high-level cmdlets are still under development.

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

`tools/Test-RealVirtualBoxComInventory.ps1` uses the official VirtualBox 7.2.24 SDK type library to reconcile, generate and compile the complete interop source on Windows. The generated VirtualBox 7.2.24 source is checked into `src/VirtualBox.Interop/Generated` and built by the `VirtualBox.Interop` project for `netstandard2.0` (Windows PowerShell 5.1 compatibility) and `net8.0` (PowerShell 7.4+). CI regenerates the source from the official SDK TLB and XIDL, compares it with the checked-in file, and compiles both target frameworks. The `VirtualBox.Runtime` library adds BSTR, VARIANT, SAFEARRAY and COM object-lifetime helpers, plus initial connection, machine, progress, launch, power-down, save-state and snapshot wrappers. Its current runtime adapter targets VirtualBox 7.2.24; additional version-specific bindings and comprehensive wrappers across the full API are still in development.


## Runtime library

`VirtualBox.Runtime` targets `netstandard2.0` and `net8.0`. The `netstandard2.0` build is suitable for Windows PowerShell 5.1 and older PowerShell 7 hosts; `net8.0` is available for PowerShell 7.4 and later. It provides explicit ownership helpers for BSTRs, VARIANTs, SAFEARRAYs and COM interface pointers, and translates failing HRESULTs into `VirtualBoxComException` with the operation name and original code.

The initial `VirtualBoxConnection` and `VirtualBoxMachine` wrappers cover connection/version discovery, machine enumeration and lookup, machine state and basic configuration, launch, power-down, save-state and snapshot operations. Progress objects own the COM progress reference and, where required, retain and unlock the session safely. Dispose connection, machine, progress and snapshot-operation objects when finished.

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

The runtime currently binds to the generated `VirtualBox.Interop.V7_2_24` interfaces. It is an initial runtime surface, not yet a complete managed projection of every Main API method. Raw COM interfaces remain available through each wrapper's `Raw` property. SAFEARRAY helpers currently support one-dimensional BSTR and interface arrays; other array shapes and element types remain explicit low-level work.

## Build and test

```powershell
dotnet build VirtualBox.PowerShell.sln --configuration Release
dotnet test VirtualBox.PowerShell.sln --configuration Release --no-build
```

CI builds and tests on Windows and Linux. The real type-library integration check runs on Windows against the official VirtualBox SDK TLB; runtime activation and end-to-end automation still require a registered VirtualBox installation.

## Architecture and licensing

See [Discovery architecture](docs/Architecture/Discovery.md) and [Versioning](docs/Architecture/Versioning.md). The MIT license applies to original project code only; it does not relicense Oracle's upstream source, XIDL, XSLT or generated artifacts. Review upstream licensing before redistributing derived outputs.

## Reconcile XIDL and COM interface metadata

After producing the XIDL manifest and the schema 1.4 COM type-library inventory, run the cross-source identity and vtable checks:

```powershell
dotnet run --project src/VirtualBox.Generator -- reconcile `
  --xidl artifacts\xidl-manifest.json `
  --com artifacts\com-typelib.json `
  --output artifacts\reconciliation.json
```

The report compares XIDL UUIDs with COM IIDs, verifies declared base-interface relationships (including dual-interface vtable views), resolves inherited vtable slots from type-library offsets, matches methods and property accessors, and checks HRESULT/retval projection, parameter directions/types, pointer depth, SAFEARRAY markers and optional flags. Exit code `0` means the checked interfaces/layouts/members are compatible; `2` means reconciliation found errors. The `reconcile` command validates the XIDL and type-library evidence; a compatible report is a prerequisite for callable interop generation. See [COM method ABI reconciliation](docs/Architecture/COM-Method-ABI-Reconciliation.md) for the checks and remaining limitations.
