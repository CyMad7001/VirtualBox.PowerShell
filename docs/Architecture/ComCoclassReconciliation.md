# COM library and coclass reconciliation

The `reconcile` command now includes `ComCoclassReconciler` and emits its result as `CoclassReconciliation` in report schema 1.5. The reconciler validates COM activation identity independently of interface vtable and method ABI reconciliation.

## Evidence compared

- XIDL `library.uuid` and `library.version` against the COM type-library LIBID and major/minor version.
- Each XIDL `class.uuid` against a unique COM type entry with `TYPEKIND_COCLASS`.
- Each XIDL coclass interface reference against the declared XIDL interface IID and the coclass's actual implemented-interface list.
- XIDL `default="yes"` against `IMPLTYPEFLAG_FDEFAULT` on the matching COM implemented-interface entry.
- Coclass application UUID, module name and module context are retained in the XIDL manifest and generated catalog for activation planning; the reconciler does not infer server registration from interface order.

The COM projection includes unconditional and `target="midl"` declarations. `target="xpidl"` and `target="wsdl"` declarations remain fully represented in the manifest and generated catalog but are excluded from COM ABI matching. Any unrecognized conditional target produces blocking diagnostic `COM954` rather than being assumed to be MIDL-compatible.

COM IIDs and CLSIDs are the identity keys. Name differences are warnings when the identifier matches. Additional COM implemented interfaces not listed by XIDL are warnings because source/event interfaces may be exposed by the type library without appearing in the class binding list. Missing expected interfaces, incorrect default flags, duplicate identifiers, a wrong type kind, or mismatched LIBID/version are blocking.

## Diagnostics

| Code | Meaning | Effect |
|---|---|---|
| `COM930`–`COM934` | Missing/invalid/mismatched type-library identity or version | Blocking |
| `COM940`–`COM943` | Invalid/missing/duplicate CLSID or non-coclass type kind | Blocking |
| `COM944` | Coclass name differs while CLSID matches | Warning |
| `COM945`–`COM951` | Missing interface bindings, invalid default declaration, unresolved IID, missing/duplicate implementation or default-flag mismatch | Blocking |
| `COM952` | Additional COM interface not declared in the XIDL coclass binding list | Warning |
| `COM953` | XIDL contains no coclass activation declarations | Blocking |

The overall compatibility gate requires successful type validation, interface reconciliation, coclass reconciliation, method reconciliation and complete required layouts. A report cannot become compatible solely because interface IIDs match when the type library identity or class activation bindings disagree.

## Testing

Unit tests cover matching LIBID/version/CLSID/IID evidence, version and identity mismatches, missing coclasses, incorrect default-interface flags, non-coclass type kinds and additional source interfaces. The real upstream XIDL release corpus validates the library/coclass projection across VirtualBox 6.1.4, 7.0.6, 7.1.8, 7.2.4 and 7.2.24. `tools/Test-RealVirtualBoxComInventory.ps1` is an opt-in Windows integration test: it verifies the official 7.2.24 installer hash, extracts and installs only the `VBoxApplication` main binaries, runs `VirtualBox.ComInspector` against the registered LIBID 1.3 type library, and reconciles that evidence against the matching XIDL. The workflow runs this step only for a manual `workflow_dispatch` on Windows and uploads the JSON inventory/report for diagnosis.
