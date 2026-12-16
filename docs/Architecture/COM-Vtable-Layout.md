# COM vtable layout resolution

`ComTypeLibraryEvidenceReader.Read(path)` loads the JSON inventory emitted by `VirtualBox.ComInspector` and currently requires schema 1.3. It validates the library identity and required type collections rather than silently interpreting older inventories with missing interface metadata.

`ComVtableLayoutResolver.Resolve(evidence)` resolves interfaces by IID, follows direct implemented-interface references, carries base slots into derived interfaces, and adds declared virtual methods only at the exact `FUNCDESC.oVft`-derived slot supplied by the inspector.

## Slot model

Slots are zero-based and include inherited COM base methods. An implicit or explicit `IUnknown` root contributes slots 0–2 (`QueryInterface`, `AddRef`, `Release`). An `IDispatch` root contributes those three plus `GetTypeInfoCount`, `GetTypeInfo`, `GetIDsOfNames`, and `Invoke` (slots 3–6). Custom interfaces inherit the resolved base slot list. The resolver does not assign positions from alphabetical order, XIDL declaration order, or method IDs.

The evidence's type-library `SYSKIND` determines the pointer width used to validate `vtableOffsetBytes / pointerSizeBytes == vtableSlot`. Unknown platform kinds, missing offsets, unaligned offsets, collisions, missing base IIDs, multiple base references, and cycles make the affected layout incomplete and produce diagnostics. Existing base slots are never overwritten by a colliding declaration.

## Dispatch and dual interfaces

Dispatch-only (`TKIND_DISPATCH` without `TYPEFLAG_FDUAL`) interfaces are retained without a fabricated vtable. For dual interfaces, the inspector follows the special `GetRefTypeOfImplType(-1)` reference and captures its vtable view. The resolver uses that nested interface evidence, requiring its IID to match the dispatch IID. A missing or mismatched vtable view is an error, not a dispatch-only success. Coclasses and other non-interface types are not emitted as interface layouts. Repeated GUIDs are diagnosed and do not create duplicate output layouts.

## Current boundary

This is a conservative layout stage, not a callable COM declaration generator. It intentionally does not infer parameter marshaling, synthesize inherited methods absent from type-library evidence, resolve alias/SAFEARRAY element ABI, or reconcile XIDL UUIDs and `extends` declarations. Those remain subsequent validation stages before emitting interop declarations.
