# VirtualBox.PowerShell

A version-aware PowerShell SDK for Oracle VirtualBox. The project aims to expose the VirtualBox Main API comprehensively through Windows COM, with a PowerShell-native administration layer and an extensible transport boundary for future remote management.

> **Early development:** v0.1 is focused on API discovery and reproducible interop generation. No claim of complete runtime API coverage is made yet.

## Goals

- Discover the complete API described by Oracle's `VirtualBox.xidl` for multiple VirtualBox releases.
- Inspect the installed Windows COM type library and compare it with source metadata.
- Generate strongly typed .NET interop bindings from official API definitions.
- Support Windows PowerShell 5.1 and PowerShell 7.
- Keep generated code separate from handwritten runtime code.
- Provide direct low-level SDK access as well as idiomatic PowerShell cmdlets.

## Repository layout

- `src/VirtualBox.Generator` — XIDL parsing and API manifest generation.
- `tools` — discovery and validation scripts, including Windows COM inspection.
- `api` — manifest schema and generated release manifests.
- `docs` — architecture and implementation notes.
- `tests` — generator and compatibility tests.

## First discovery run

Requires .NET 8 SDK:

```powershell
dotnet run --project src/VirtualBox.Generator -- discover `
  --input C:\src\virtualbox\src\VBox\Main\idl\VirtualBox.xidl `
  --output api\manifests\local.json `
  --version 7.2-local
```

On a Windows machine with VirtualBox installed, inspect its registered COM type library:

```powershell
.\tools\Get-VBoxComTypeLibrary.ps1 -OutputPath .\artifacts\com-typelib.json
```

The COM inspector is Windows-only. XIDL parsing and manifest generation are cross-platform.

## Development

```powershell
dotnet build VirtualBox.PowerShell.sln
dotnet test VirtualBox.PowerShell.sln
```

See [docs/Architecture/Discovery.md](docs/Architecture/Discovery.md) for the discovery model and [CONTRIBUTING.md](CONTRIBUTING.md) for contribution guidance.

## Licensing

Project licensing and generated-artifact redistribution are being reviewed. The repository's MIT license applies to original project code; it does not grant rights to Oracle VirtualBox source, SDK binaries, or generated artifacts derived from them. See [LICENSE-NOTICE.md](LICENSE-NOTICE.md).
