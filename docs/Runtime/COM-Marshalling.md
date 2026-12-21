# COM runtime ownership and marshalling

The runtime is deliberately explicit about COM memory and reference ownership. It targets `netstandard2.0` and `net8.0` and all native Automation operations require Windows.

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

## Current scope

The first runtime adapter is version-bound to VirtualBox 7.2.24. It wraps connection/version discovery, machine enumeration/lookup, launch, power-down, save-state and snapshot operations. The complete generated COM interface surface remains accessible via `Raw`; comprehensive high-level wrappers and additional VirtualBox release bindings are planned work.
