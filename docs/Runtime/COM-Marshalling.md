# COM runtime ownership and marshalling

The runtime is deliberately explicit about COM memory and reference ownership. It targets `netstandard2.0` and `net8.0`; native Automation operations require Windows.

## HRESULTs

Every generated raw method returns the native HRESULT because the interop declarations use `PreserveSig`. Check every call with `HResult.ThrowIfFailed`. A failing call becomes `VirtualBoxComException`, which retains the operation name and original HRESULT.

## BSTR

Use `BStrHandle.Allocate` for an input BSTR and `BStrHandle.FromOwned` for a BSTR returned by COM. Disposing the handle calls `Marshal.FreeBSTR`. Do not use `Marshal.FreeHGlobal` for BSTR values.

## SAFEARRAY

`ComSafeArrayMarshaller.CreateBstrArray` creates an owned one-dimensional `SAFEARRAY(VT_BSTR)`. `ReadBstrArray` reads and frees each BSTR copy returned by `SafeArrayGetElement`. `ReadInterfaceArray<T>` accepts `VT_UNKNOWN` or `VT_DISPATCH`, converts each owned interface pointer to an RCW, and releases the temporary pointer. `ComSafeArrayHandle` destroys the owned SAFEARRAY on disposal.

Only one-dimensional BSTR and interface arrays are projected by the initial helpers. Other Automation element types, multidimensional arrays and unusual alias layouts must be handled explicitly rather than guessed.

## VARIANT

`ComVariantHandle.FromObject` uses the Windows Automation marshaler to create a native VARIANT. `ToManagedObject` reads it back. Disposal calls `VariantClear` before freeing the native buffer so nested BSTRs, SAFEARRAYs and interface references are released.

## COM interface pointers

`ComObjectMarshaller.GetInterfacePointer<T>` obtains the requested interface IID, not merely an IUnknown pointer; use it when passing a typed COM interface parameter such as `ISession*`. `FromIUnknown<T>` converts a returned interface pointer to an RCW and releases the temporary native reference. `Release` decrements one RCW reference; it deliberately does not call `FinalReleaseComObject`, which could invalidate other managed references to the same COM identity.

## Progress and session ownership

`VirtualBoxProgress` owns its progress RCW. When it also owns a session, waiting for completion releases the session after any required unlock action. Disposing an incomplete session-owned progress waits for completion before unlocking; callers can call `Cancel` first if cancellation is supported by that operation. Dispose progress objects promptly.

## Generated API and runtime scope

The generator emits a release-specific, low-level COM vtable contract from reconciled XIDL and official type-library evidence. The checked-in generated contracts cover VirtualBox 6.1.4, 7.0.6, 7.1.8, 7.2.4 and 7.2.24. Runtime activation/adapters are supported for the 6.1, 7.0, 7.1 and 7.2 release families.

The generated interfaces preserve HRESULTs and represent pointer-like Automation values as `IntPtr`. They are ABI declarations, not a fully marshalled object model: callers must use the ownership and marshalling helpers correctly for each method signature. Do not assume that every pointer is a BSTR, interface pointer, SAFEARRAY or VARIANT without consulting its reconciled ABI metadata.

`VirtualBoxConnection.Raw` and `VirtualBoxMachine.Raw` provide typed 7.2 interfaces. For other supported release families, `RawObject` exposes the release-specific RCW; cast it only to the matching generated interface from `VirtualBox.Interop.V6_1_4`, `VirtualBox.Interop.V7_0_6` or `VirtualBox.Interop.V7_1_8`. The same rule applies to machine objects. Never cast an RCW to an interface generated for a different release family.

The high-level runtime facade currently wraps the commonly used connection, host/system-property access, machine inventory, session lifecycle, power operations, progress and snapshot operations. It does **not** yet provide a complete high-level wrapper for every VirtualBox Main API interface and member. The generated raw surface is available for advanced use, but this distinction is important: generated ABI coverage must not be described as complete, safely marshalled high-level API coverage.

## Extending the runtime safely

Before adding a high-level projection:

1. Verify the member's XIDL declaration against the matching release type library and generated vtable slot.
2. Determine the exact Automation type, pointer depth, direction, ownership and array shape from reconciled metadata.
3. Use a narrowly typed marshalling helper that documents who owns each returned pointer or allocation.
4. Preserve the HRESULT and operation name in failures.
5. Add unit tests for success, failure and cleanup paths, plus real COM integration coverage where the operation can be exercised safely.
6. Validate the projection against every supported release family; do not assume that matching names imply ABI compatibility.
