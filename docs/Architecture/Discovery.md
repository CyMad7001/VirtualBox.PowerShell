# API discovery and manifest architecture

## Authoritative inputs

The discovery pipeline uses two independent sources:

1. A pinned VirtualBox source release containing `src/VBox/Main/idl/VirtualBox.xidl`.
2. The registered Windows COM type library from the installed VirtualBox runtime.

Oracle's XIDL is the master declaration for the VirtualBox Main API. Oracle's source documentation describes XSLT transformations from XIDL to Windows COM IDL (`midl.xsl`), XPCOM IDL, Doxygen input and other generated artifacts. The VirtualBox Main API exposes the feature set of the virtualization engine; on Windows it is made available through COM. See the Oracle VirtualBox programming interfaces documentation.

The XIDL parser is cross-platform. COM inspection is Windows-only. The source tree is retained loss-minimizing: the manifest stores element names, attributes, text and child nodes, including constructs the typed projection does not yet understand.

## Manifest provenance

Every manifest records the source filename, SHA-256 hash, selected VirtualBox version and generation timestamp. Release automation must additionally record the upstream Git tag and commit SHA. Never use a moving upstream branch as provenance for a release manifest.

## Discovery stages

- Parse the complete XIDL document into a syntax tree.
- Project known interface, attribute, method, parameter, enum, struct and constant declarations into typed records.
- Inspect the local COM type library and record its LIBID, version and type/member signatures.
- Compare normalized declarations with the installed type library.
- Generate a coverage report distinguishing declared, exposed and runtime-available members.

## Current implementation boundary

The parser retains unknown XIDL constructs and XML attributes, while projecting common declaration forms into typed records. This is a foundation, not proof of complete semantic interpretation: XIDL has conditional and platform-specific metadata, type modifiers, inheritance, array and ownership semantics, and generator annotations that must be modelled before code generation.

The `VirtualBox.ComInspector` Windows-targeted console project loads the registered VirtualBox type library using its documented LIBID and version, enumerates type information, captures member names, DISPIDs, invocation kinds, function flags, parameter names/flags and top-level VARTYPEs, and releases type descriptors and COM references. It is an inventory increment, not yet a full marshaling-signature exporter: nested `TYPEDESC` graphs, aliases, pointer depth, SAFEARRAY element types and referenced interface resolution remain to be implemented. It has not yet been executed against a Windows VirtualBox installation.

Run it on Windows with the .NET 8 SDK:

```powershell
dotnet run --project src/VirtualBox.ComInspector -- --output artifacts/com-typelib.json
```

The default type-library version is 1.3, matching the current upstream XIDL declaration. Use `--major`, `--minor` and `--lcid` to inspect another registered version.

## Interop generation direction

Oracle's own `midl.xsl` is a primary candidate for generating Windows IDL from the XIDL input. Evaluate its toolchain and licensing requirements. Then compare generated declarations with the registered type library. Importing a type library alone is not proof of complete coverage. Generated bindings must preserve IIDs, vtable order, DISPIDs, invocation kinds, parameter direction, HRESULT/retval semantics, pointer depth, SAFEARRAY element types, marshaling attributes and inheritance.

## Licensing

The upstream VirtualBox repository identifies its source as GPL-3.0-only, with additional license files in the source tree. The MIT notice for original project code does not relicense upstream XIDL, XSLT, generated files or SDK artifacts. Keep upstream source out of this repository unless the redistribution and derivative-work implications have been reviewed for the selected files and use case. Prefer fetching pinned upstream inputs during a controlled build and recording their hashes.

## Security

XML parsing disables external resolution, ignores DTD processing and caps document size. Do not execute arbitrary build scripts from untrusted source archives. Pin upstream tags and verify downloaded source archives before processing.
