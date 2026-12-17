# SAFEARRAY element marshaling analysis

The discovery pipeline classifies SAFEARRAY element TYPEDESC evidence separately from array shape. The classification records the observed VARTYPE and, for user-defined elements, the referenced type GUID and TYPEKIND.

Known primitive, BSTR, VARIANT, IUnknown, and IDispatch subtypes are identified without inventing a managed element type. User-defined enums, records/unions, and interfaces retain their GUID identity and explicitly require the corresponding generated CLR type and verified layout/ownership policy. Pointer-valued and unknown descriptors are diagnosed as unsupported. Alias targets are followed recursively with a depth limit.

This is an analysis plan, not emitted `[MarshalAs(UnmanagedType.SafeArray)]` metadata. `SafeArrayUserDefinedSubType` can only be emitted after the generator has produced and validated the exact managed type. Nested SAFEARRAY and record/interface element behavior must be validated against the target CLR and VirtualBox type-library/MIDL declarations before code generation.
