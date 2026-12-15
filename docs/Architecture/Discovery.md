# API discovery and manifest architecture

## Authoritative inputs

The discovery pipeline uses two independent sources:

1. A pinned VirtualBox source release containing `src/VBox/Main/idl/VirtualBox.xidl`.
2. The registered Windows COM type library from the installed VirtualBox runtime.

Oracle's 7.2 documentation describes the Main API as the public API exposing the virtualization engine's feature set. On Windows it is made available through COM; the SDK contains programming and reference documentation, headers, interface files and samples. The Main API is also the same public API used by VirtualBox's own front ends. See [Oracle's programming interfaces overview](https://docs.oracle.com/en/virtualization/virtualbox/7.2/user/customizing-vbox.html) and [troubleshooting architecture notes](https://docs.oracle.com/en/virtualization/virtualbox/7.2/user/Troubleshooting.html).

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

The `VirtualBox.ComInspector` Windows-targeted console project loads the registered VirtualBox type library using a configurable LIBID/version request, enumerates type information, and captures member names, DISPIDs, invocation kinds, function flags, parameter names/flags and formatted `TYPEDESC` graphs for scalar types, pointers, SAFEARRAYs, C arrays and referenced user-defined types. It releases type descriptors and COM references in `finally` blocks. It has not yet been executed against a Windows VirtualBox installation. COM aliases, all nested referenced-type metadata, ABI layout, vtable slot reconciliation and exact marshaling semantics remain to be implemented and validated.

Run on Windows with the .NET 8 SDK:

```powershell
dotnet run --project src/VirtualBox.ComInspector -- --output artifacts/com-typelib.json --major 1 --minor 3
```

The type-library version is an explicit input. Confirm the LIBID and registered major/minor version against the installed VirtualBox release rather than assuming the default applies to every installation.

## Coverage comparison

The generator's `coverage` command compares normalized interface names and declared member names. It accounts for common COM property accessor prefixes (`get_`, `set_`, `put_`) when matching XIDL attributes. This is a first-pass name comparison only. A member-name match does not establish identical IIDs, vtable order, parameter ABI, HRESULT/retval conversion or marshaling behavior. Treat the report as a gap-finding aid, not a certification of full compatibility.

## Interop generation direction

Oracle's own XIDL transformation pipeline is the primary candidate for producing Windows IDL from the XIDL input. Evaluate its toolchain and licensing requirements before integrating it. Compare generated declarations with the registered type library. Generated bindings must preserve IIDs, vtable order, DISPIDs, invocation kinds, parameter direction, HRESULT/retval semantics, pointer depth, SAFEARRAY element types, marshaling attributes and inheritance.

## CI

The GitHub Actions workflow builds and tests the solution on Windows and Linux. This checks cross-platform parsing and compile-time Windows-targeted COM code. It does not run the COM inspector against a real registered VirtualBox installation; that requires a dedicated Windows integration runner with VirtualBox installed and a known type-library version.

## Licensing

The upstream VirtualBox repository identifies its source as GPL-3.0-only, with additional license files in the source tree. The MIT notice for original project code does not relicense upstream XIDL, XSLT, generated files or SDK artifacts. Keep upstream source out of this repository unless redistribution and derivative-work implications have been reviewed for the selected files and use case. Prefer fetching pinned upstream inputs during a controlled build and recording their hashes.

## Security

XML parsing disables external resolution, ignores DTD processing and caps document size. Do not execute arbitrary build scripts from untrusted source archives. Pin upstream tags and verify downloaded source archives before processing.
