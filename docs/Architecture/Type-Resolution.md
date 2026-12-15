# XIDL type resolution

`ApiTypeResolver` maps XIDL type names to a semantic kind, CLR type name and
COM marshaling descriptor. It reads typedef declarations from the preserved
`ApiNode` source tree, so typedefs are resolved without discarding unknown
source metadata.

Current mappings cover the scalar XIDL primitives, interface references,
enums, structs and typedef chains. Unknown names produce `XIDL201`; recursive
typedefs produce `XIDL202`. The resolver never silently treats an unknown
XIDL type as a string.

The resolver intentionally does not yet emit COM signatures. In particular,
array and pointer declarators, parameter direction, SAFEARRAY element
marshaling, interface IID binding, HRESULT/retval projection, and native
structure packing require dedicated ABI modelling and validation against
VirtualBox's IDL/type-library output before generated declarations can be
considered callable.
