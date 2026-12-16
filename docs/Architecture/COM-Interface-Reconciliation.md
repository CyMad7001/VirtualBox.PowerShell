# XIDL and COM interface reconciliation

`ComInterfaceReconciler.Reconcile(xidl, com)` verifies interface identity and declared inheritance across the independent XIDL and COM type-library inventories. XIDL UUIDs and COM IIDs are parsed as GUIDs and compared directly; interface names are diagnostic context only and never substitute for identity.

For each XIDL interface, the reconciler requires a matching COM interface IID, validates that the COM type is a vtable interface or a dual dispatch interface, and compares the XIDL `extends` target IID with the COM implemented-interface reference. An omitted COM base reference is interpreted as the implicit `IUnknown` root only when XIDL explicitly extends `IUnknown`. A dual interface is checked against its captured `vtableInterface` view, not its dispatch metadata.

Diagnostics distinguish invalid/missing XIDL UUIDs, missing or duplicate COM IIDs, non-interface matches, missing dual views, base-IID mismatches, missing XIDL base declarations, and name-only differences. Name differences are warnings; identity and inheritance mismatches are errors.

This stage does not compare method ABI or attribute accessor signatures. Those remain the responsibility of `ApiMethodAbiResolver` and `ComAbiReconciler` and later member-level reconciliation.
