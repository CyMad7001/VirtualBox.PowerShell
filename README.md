# VirtualBox.PowerShell

A version-aware PowerShell SDK for Oracle VirtualBox. The project aims to expose the VirtualBox Main API comprehensively through Windows COM, with a PowerShell-native administration layer and an extensible transport boundary for future remote management.

> **Early development:** v0.1 focuses on API discovery, COM type-library inspection and reproducible interop generation. Runtime API coverage and generated bindings are not complete yet.

## Goals

- Discover the API declared by Oracle's `VirtualBox.xidl` across multiple VirtualBox releases.
- Inspect the installed Windows COM type library and compare it with source declarations.
- Generate strongly typed .NET interop bindings from authoritative API definitions.
- Support Windows PowerShell 5.1 and PowerShell 7.
- Keep generated code separate from handwritten runtime code.
- Expose both low-level API access and idiomatic PowerShell cmdlets.

## Repository layout

- `src/VirtualBox.Generator/` — XIDL parsing, API manifest and coverage analysis.
- `src/VirtualBox.ComInspector/` — Windows-only COM type-library inspection.
- `api/schemas/` — versioned manifest schema.
- `tools/` — discovery and validation scripts.
- `docs/Architecture/` — architecture and implementation notes.
- `tests/` — parser, coverage and compatibility tests.

## Discover XIDL

Requires the .NET 8 SDK. Obtain `VirtualBox.xidl` from a pinned VirtualBox source release; record its tag/commit and verify the source archive before use.

```powershell
dotnet run --project src/VirtualBox.Generator -- discover `
  --input C:\src\VirtualBox\src\VBox\Main\idl\VirtualBox.xidl `
  --output artifacts\xidl-manifest.json `
  --version 7.2.0
```

## Inspect registered Windows COM type library

Run on Windows with a matching VirtualBox installation and registered Main API type library:

```powershell
dotnet run --project src/VirtualBox.ComInspector -- `
  --output artifacts\com-typelib.json `
  --major 1 --minor 3
```

The inspector is Windows-only. XIDL parsing and coverage comparison are cross-platform. Type-library version defaults are explicit inputs; do not assume every installed VirtualBox release registers the same version.

## Compare API coverage

```powershell
dotnet run --project src/VirtualBox.Generator -- coverage `
  --xidl artifacts\xidl-manifest.json `
  --com artifacts\com-typelib.json `
  --output artifacts\coverage.json
```

The first coverage pass compares interface names and member names, including property accessor normalization. It is a discovery aid, not proof of ABI equivalence: full validation must compare IIDs, inheritance, vtable order, invocation kind, parameter direction, HRESULT/retval behavior, pointer depth, SAFEARRAY element types and marshaling metadata.

## Build and test

```powershell
dotnet build VirtualBox.PowerShell.sln --configuration Release
dotnet test VirtualBox.PowerShell.sln --configuration Release --no-build
```

The COM inspector can be compiled using Windows targeting from supported CI agents, but execution requires Windows and an installed VirtualBox runtime.

## Licensing

The repository's MIT license applies to original project code only. It does not grant rights to Oracle VirtualBox source, XIDL, XSLT, SDK binaries or generated artifacts derived from them. Review the upstream license and redistribution requirements for each input and generated output; see [LICENSE-NOTICE.md](LICENSE-NOTICE.md).
