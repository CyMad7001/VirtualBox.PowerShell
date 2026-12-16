# COM ABI reconciliation

The generator now has a conservative reconciliation boundary between XIDL's
semantic method model and normalized evidence extracted from a Windows COM type
library.

The reconciler checks the interface GUID, vtable slot range, method name,
HRESULT projection, parameter count, parameter directions, and an explicitly
identified retval parameter. It emits diagnostics for mismatches and does not
generate interop declarations itself.

This separation is intentional. XIDL is the API contract, while ITypeInfo /
ITypeLib describes the registered COM ABI for a specific VirtualBox installation.
Only declarations supported by both sources should be emitted as callable COM
bindings. Type identity, pointer depth, SAFEARRAY element layout, optional
parameters, and inherited vtable offsets remain additional reconciliation work.
