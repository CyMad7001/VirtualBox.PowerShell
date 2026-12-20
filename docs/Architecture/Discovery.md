# XIDL discovery and semantic resolution

The discovery stage preserves the source XIDL syntax tree and projects known
declarations into a versioned API manifest. Unknown XML constructs and
unrecognized attributes remain available through the loss-minimizing
`ApiNode` tree. The version 1.2 manifest also projects typedef aliases into a
first-class `ApiTypedef` collection, so semantic validation and catalog generation
consume the same parsed declaration data instead of independently walking XML.

## Interface inheritance

`ApiInheritanceResolver` resolves the manifest's interface `extends` graph
without changing the source manifest.

For each interface it produces:

- The ordered transitive inheritance chain (base first).
- Effective attributes and methods.
- Derived declarations taking precedence over same-named inherited members.
- Diagnostics for inheritance cycles and unresolved base interfaces.

The resolver treats `IUnknown` and `IDispatch` as external COM root interfaces.
Other missing bases are reported as warnings. Cycles are errors and do not
prevent the resolver from returning the declarations available on each
interface.

This is a semantic model, not yet a COM ABI model. In particular, it does not
infer vtable slots, COM method ordering, HRESULT/retval transformation,
parameter marshaling, or generated interface declarations. Those require
separate verification against Oracle's generated MIDL/type-library metadata.
