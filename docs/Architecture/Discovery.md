# API discovery and manifest architecture

## Inputs

The discovery pipeline uses two independent sources:

1. A pinned VirtualBox source release containing `src/VBox/Main/idl/VirtualBox.xidl`.
2. The registered Windows COM type library from the installed VirtualBox runtime.

The XIDL parser is cross-platform. COM inspection is Windows-only.

## Manifest provenance

Every manifest records the source filename, SHA-256 hash, selected VirtualBox version and generation timestamp. Release automation should additionally record the upstream Git tag and commit SHA. Never use a moving upstream branch as the provenance for a release manifest.

## Discovery stages

- Parse XIDL declarations into a normalized model.
- Inspect the local COM type library and record its LIBID, version and type inventory.
- Compare normalized declarations with the installed type library.
- Generate a coverage report that distinguishes declared, exposed and runtime-available members.

## Current v0.1 scope

The initial parser extracts interface declarations, direct attributes and methods, method parameters, enums, structs and constants. XIDL is a structured IDL with constructs and metadata that evolve; the parser must be validated against pinned upstream releases and expanded before its output is treated as exhaustive. The current COM script inventories type information but does not yet enumerate every member signature.

## Interop generation direction

Use Oracle's own XIDL-to-Windows-IDL transformation where licensing and build prerequisites permit, then compare generated declarations with the registered type library. Importing a type library alone is not sufficient proof of complete coverage. Generated bindings must preserve IIDs, vtable order, parameter direction, HRESULT/retval semantics, marshaling attributes and inheritance.

## Security

XML parsing disables external resolution and ignores DTD processing. Do not execute arbitrary build scripts from untrusted source archives. Pin upstream tags and verify downloaded source archives before processing.
