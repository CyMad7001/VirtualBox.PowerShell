# Method ABI intermediate representation

The discovery model now has a method-level ABI projection that resolves each
parameter's declared XIDL type and records its direction, nullable annotation,
array marker, pointer depth, and original metadata.

This is an intermediate representation, not a callable COM declaration.

## Important boundary

XIDL parameter metadata and the Windows COM type library are separate evidence
sources. The resolver preserves XIDL semantics; it does not invent vtable slots,
native pointer layouts, HRESULT signatures, or [out, retval] transformations.
Those are determined in a later reconciliation stage against the actual COM
type information for the targeted VirtualBox release.

Missing direction defaults to \`in\`. Unknown direction values are reported as
errors. Unknown type and nullable metadata diagnostics are retained rather than
silently coerced.

Array and pointer metadata are preserved only when explicitly present in the
source metadata. A missing annotation is not interpreted as proof that a
parameter is a scalar or non-pointer at the COM ABI level.
