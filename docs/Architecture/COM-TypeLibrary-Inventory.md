# COM type-library inventory schema 1.4

`VirtualBox.ComInspector` records the registered VirtualBox Main type library and every exposed `ITypeInfo`. Schema 1.4 adds the metadata required to reconstruct interface relationships and verify ABI layout without guessing from XIDL names.

## Type records

Each type also records `instanceSizeBytes` and `alignmentBytes` from `TYPEATTR.cbSizeInstance` and `TYPEATTR.cbAlignment`. Variable records retain their structured descriptor, `VARKIND`, and (for `VAR_PERINSTANCE`) `VARDESC.oInst` as `fieldOffsetBytes`. `VAR_CONST` values are captured as invariant-culture strings. This provides layout evidence for enums and records without assuming that display names encode their representation.

## Enum and record layout resolution

`ComUserDefinedTypeLayoutResolver` consumes the structured inventory without deriving field offsets from declaration order. For `TKIND_RECORD` and `TKIND_UNION`, it checks the captured per-instance offsets against `cbSizeInstance`, resolves known scalar/pointer/array storage widths using the typelib `SYSKIND`, validates record-field overlaps, and permits overlapping union members. Referenced interfaces are pointer-sized; referenced enum/record/union types use their own declared instance size and are linked by GUID. For `TKIND_ENUM`, it preserves captured constant names and values and requires the typelib-declared size/alignment.

The resolver intentionally does not infer compiler packing, synthesize offsets, or claim complete layouts when a field type cannot be sized. Unsupported aliases, unknown scalar types, missing referenced GUIDs, and unsupported pointer widths produce diagnostics rather than guessed sizes. Its results are evidence validation, not a substitute for comparison with the VirtualBox SDK's generated MIDL headers.

## Structured type descriptors

Every function return, parameter, and variable includes a recursive `typeDescriptor` alongside its display string. It identifies scalar `VARTYPE`s, pointer and SAFEARRAY element types, C-array element types and bounds, and referenced user-defined type name/GUID/`TYPEKIND`. Alias references include their recursively described alias target. A depth limit prevents malformed or cyclic metadata from causing unbounded recursion. The referenced GUID is the identity key; names remain descriptive.


Each type record includes its GUID, `TYPEKIND`, `TYPEFLAGS`, declared function/variable counts, and `implementedInterfaces`. Each implemented-interface record contains the referenced type name, IID/GUID, type kind, and `IMPLTYPEFLAGS`. These references are obtained through `GetRefTypeOfImplType`, `GetRefTypeInfo`, and `GetImplTypeFlags`; they are not inferred from names. They preserve coclass implementation relationships and interface base references.

## Function records

Each function retains its member ID, invocation kind, function kind, calling convention, return `TYPEDESC`, function flags, parameter flags/types, and optional-parameter count. For virtual and pure-virtual functions, `vtableOffsetBytes` records `FUNCDESC.oVft`. `vtableSlot` is derived only when the type library's `SYSKIND` identifies a supported Windows pointer width and the byte offset is aligned to that width. The width comes from the inspected type library, not the inspector process, so cross-bitness inspection does not silently produce incorrect slot numbers.

The type library's `SYSKIND` is retained in the library record. Unsupported target kinds still retain the raw byte offset while leaving the derived slot null. A null slot is therefore not evidence that the function is absent from the vtable.

## Inheritance and safety boundaries

The inspector records direct implemented-interface references and per-function offsets supplied by the type library. It does not synthesize inherited functions, assume `IUnknown` offsets for arbitrary interfaces, or emit callable declarations. A later layout resolver must validate each referenced base IID, detect cycles/missing references, reconcile inherited slot ownership, and report gaps or duplicate offsets before code generation. XIDL UUID/`extends` metadata remains an independent source to compare against this inventory.

Structured descriptors are still evidence, not a complete managed signature. `[out, retval]` transformations, marshaling attributes, interface ownership/lifetime, SAFEARRAY marshaling rules, and architecture-specific calling details still require explicit reconciliation.


## Dual interfaces

For a `TYPEFLAG_FDUAL` dispatch type, the inspector follows the special `GetRefTypeOfImplType(-1)` reference and records the associated vtable interface identity, type flags, implemented-interface references, and function descriptors as `vtableInterface`. This is distinct from the ordinary `cImplTypes` list. Consumers must not classify a dual `TKIND_DISPATCH` record as dispatch-only: its nested vtable view is the evidence for callable slot layout.
