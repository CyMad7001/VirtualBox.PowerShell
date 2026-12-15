# API discovery and manifest architecture

## Authoritative inputs

The discovery pipeline uses two independent sources:

1. A pinned VirtualBox source release containing `src/VBox/Main/idl/VirtualBox.xidl`.
2. The registered Windows COM type library from the installed VirtualBox runtime.

The XIDL parser is cross-platform. COM inspection is Windows-only. The source tree is retained loss-minimizing: the manifest stores all element names, attributes, text and child nodes, including constructs the typed projection does not yet understand. This avoids silently dropping newly introduced IDL metadata.

## Manifest provenance

Every manifest records the source filename, SHA-256 hash, selected VirtualBox version and generation timestamp. Release automation must additionally record the upstream Git tag and commit SHA. Never use a moving upstream branch as the provenance for a release manifest.

## Discovery stages

- Parse the complete XIDL document into a syntax tree.
- Project known interface, attribute, method, parameter, enum, struct and constant declarations into typed records.
- Inspect the local COM type library and record its LIBID, version and type/member signatures.
- Compare normalized declarations with the installed type library.
- Generate a coverage report distinguishing declared, exposed and runtime-available members.

## Current implementation boundary

The parser now retains unknown XIDL constructs and all XML attributes, while projecting common declaration forms into typed records. This is a foundation, not proof of complete semantic interpretation: XIDL has conditional and platform-specific metadata, type modifiers, inheritance, array and ownership semantics, and generator annotations that must be modelled before code generation.

The existing PowerShell COM script is an initial inventory prototype only. Its current approach to locating the registered type library is not yet reliable enough to be treated as a production inspector. Replace it with explicit registry resolution of the VirtualBox type-library LIBID/version and `LoadRegTypeLib`, followed by `ITypeLib`/`ITypeInfo` traversal. Capture `TYPEATTR`, `FUNCDESC`, `VARDESC`, `ELEMDESC`, `TYPEDESC`, parameter flags and referenced interface types; release every COM descriptor and RCW deterministically.

## Interop generation direction

Use Oracle's own XIDL-to-Windows-IDL transformation where licensing and build prerequisites permit, then compare generated declarations with the registered type library. Importing a type library alone is not sufficient proof of complete coverage. Generated bindings must preserve IIDs, vtable order, DISPIDs, invocation kinds, parameter direction, HRESULT/retval semantics, pointer depth, SAFEARRAY element types, marshaling attributes and inheritance.

## Security

XML parsing disables external resolution, ignores DTD processing and caps document size. Do not execute arbitrary build scripts from untrusted source archives. Pin upstream tags and verify downloaded source archives before processing.
