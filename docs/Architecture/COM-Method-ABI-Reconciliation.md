# XIDL method and property ABI reconciliation

The `reconcile` command now includes method-level ABI checks in addition to interface IID/inheritance checks and vtable layout resolution. `ComTypeLibraryEvidenceReader` retains the inspector's `FUNCDESC` invocation kind, calling convention, return type, flags, parameter names/types/flags, optional count, status codes, and vtable slot. The COM inventory schema remains 1.3 because these are existing schema 1.3 fields; the reader's model now consumes them rather than discarding them.

## Method matching

Methods are matched within the already IID-matched interface by exact case-insensitive name and `INVOKE_FUNC`. A missing or duplicate match is an error; the reconciler does not guess between overloads or match by ordinal position. Dual interfaces use the nested vtable function view.

For a unique method match, the reconciler verifies:

- The COM function is virtual/pure-virtual and uses `INVOKE_FUNC`.
- The type-library return is explicitly `VT_HRESULT`/`HRESULT`, and the calling convention is `CC_STDCALL` as required by the Windows COM ABI.
- A non-void XIDL return projects to exactly one `[out, retval]` parameter; a void return projects to none.
- The retval is output, pointer-valued, and has a compatible underlying type.
- Explicit parameter count and directions agree after excluding retval.
- Known primitive VARTYPEs, user-defined type names, SAFEARRAY status, pointer depth (including the direction indirection), and optional flags agree.
- `FUNCDESC.cParamsOpt` agrees with the number of parameters carrying `PARAMFLAG_FOPT`.

The primitive comparison is intentionally explicit. Unknown or unsupported type shapes fail closed instead of being treated as compatible. `IUnknown`/interface, enum and struct marshaling still needs richer type-library identity and layout evidence before generation.

## Property accessors

XIDL `getter` and `setter` names are matched independently. Getters must be `INVOKE_PROPERTYGET`, have HRESULT return, and expose one retval matching the declared attribute type. Setters must be `INVOKE_PROPERTYPUT` or `INVOKE_PROPERTYPUTREF`, have HRESULT return, and expose a final value parameter matching the attribute type. Missing or ambiguous accessor matches are errors.

## Remaining boundary

This stage does not emit COM declarations. It does not yet validate complete user-defined record layouts, interface pointer identity/ownership, SAFEARRAY element ABI for all element kinds, default values for optional parameters, `PARAMDESCEX` defaults, LCID/retval special parameters, or every platform-specific ABI detail beyond the required stdcall convention. Such methods remain unfit for callable code generation until those checks are implemented and backed by real VirtualBox type-library fixtures.
