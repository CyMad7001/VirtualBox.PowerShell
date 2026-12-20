# VirtualBox.PowerShell

A version-aware PowerShell SDK for Oracle VirtualBox. The project aims to expose the VirtualBox Main API comprehensively through Windows COM, with a PowerShell-native administration layer and an extensible transport boundary for future remote management.

> **Early development:** v0.1 currently provides XIDL discovery, Windows COM type-library inventory, first-pass API coverage comparison and deterministic C# API-catalog generation. It does not yet generate callable COM interop or ship PowerShell cmdlets.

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

## Build and test

```powershell
dotnet build VirtualBox.PowerShell.sln --configuration Release
dotnet test VirtualBox.PowerShell.sln --configuration Release --no-build
```

CI builds and tests on Windows and Linux. Actual COM inspection requires a Windows integration runner with a known VirtualBox installation.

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

The report compares XIDL UUIDs with COM IIDs, verifies declared base-interface relationships (including dual-interface vtable views), resolves inherited vtable slots from type-library offsets, matches methods and property accessors, and checks HRESULT/retval projection, parameter directions/types, pointer depth, SAFEARRAY markers and optional flags. Exit code `0` means the checked interfaces/layouts/members are compatible; `2` means reconciliation found errors. The command does not generate callable COM declarations. See [COM method ABI reconciliation](docs/Architecture/COM-Method-ABI-Reconciliation.md) for the checks and remaining limitations.
