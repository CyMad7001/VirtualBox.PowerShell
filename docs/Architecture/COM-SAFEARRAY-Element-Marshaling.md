# SAFEARRAY element marshaling analysis

The COM reconciliation report includes a `safeArrayMarshaling` section. The analyzer examines structured TYPEDESC evidence from every captured type variable, function return, function parameter, and vtable function signature.

The report preserves the source location, classification, native SAFEARRAY subtype where directly evidenced, and referenced user-defined type GUID. It does not invent CLR types or emit `[MarshalAs]` declarations.

Known scalar VARTYPEs, BSTR, VARIANT, IDispatch, IUnknown, nested SAFEARRAYs, and GUID-resolved enum/record/interface descriptors receive explicit classifications. Pointer-valued, incomplete, and unsupported descriptors produce error diagnostics. Those diagnostics participate in the overall compatibility gate.

A classification is an analysis result, not proof that a particular CLR interop declaration is ABI-correct. User-defined enum/record/interface marshaling still depends on generated types, verified layouts, ownership policy, and target-runtime tests. Nested SAFEARRAY behavior also requires target-runtime validation.
