# XIDL discovery and semantic resolution

The discovery stage preserves the source XIDL syntax tree and projects known
declarations into a versioned API manifest. Unknown XML constructs and
unrecognized attributes remain available through the loss-minimizing
`ApiNode` tree, including element namespace URIs, prefixes, local namespace declarations and namespaced attribute identities. Semantic metadata also retains qualified names for namespaced extension attributes, avoiding local-name collisions with standard XIDL attributes. Elements nested inside `doc`/`desc` remain in the source tree but are not promoted into API declarations or missing-name diagnostics. Semantic element matching follows the parent namespace, and core XIDL attributes are read only from unqualified attributes so extension elements and attributes cannot shadow standard declarations. Documentation prefers a non-empty `doc` attribute, falls back to a nested `desc`, and normalizes whitespace while retaining inline markup text. Interface member projection descends through XIDL `if` wrappers, retains MIDL/XPCOM conditional variants as separate declarations, and records inherited branch targets in `xidlConditionalTarget` metadata. An `<interface>` nested inside a `<class>` is treated as a coclass/default-interface reference rather than a second API interface declaration; it remains available in the raw source tree. The version 1.5 manifest projects typedef aliases into a
first-class `ApiTypedef` collection and records each interface's mixed attribute /
method declaration order as `ApiMemberOrder` entries. Semantic validation and
catalog generation consume the same parsed declaration data instead of independently
walking XML; the catalogue also retains getter/setter names for attributes and descriptions for enums, enum values, structs, fields, constants and typedefs. Older
manifests without the ordered-member projection use a deterministic attributes-then-
methods fallback.

## Pinned upstream release corpus

`tools/Test-XidlReleaseCorpus.ps1` downloads the upstream XIDL at immutable Git tags and runs the real discovery CLI against five release baselines. It verifies the downloaded SHA-256, projected declaration counts, the `IVirtualBox` UUID, reserved-method metadata and manifest provenance. It also builds the semantic type index and generates the catalog for each release; the latest catalog is compiled with implicit usings disabled. The script runs on both Windows and Ubuntu in CI and deletes its temporary downloads and generated manifests afterward; no Oracle XIDL source is vendored or published by this repository.

| Upstream tag | XIDL interfaces | COM/MIDL interfaces | Enums | Enum values | Methods | Attributes | Parameters | Coclasses |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `v6.1.4` | 196 | 194 | 122 | 825 | 571 | 958 | 1,370 | 4 |
| `v7.0.6` | 226 | 224 | 139 | 1,096 | 632 | 1,120 | 1,507 | 4 |
| `v7.1.8` | 242 | 238 | 144 | 1,143 | 654 | 1,169 | 1,562 | 4 |
| `v7.2.4` | 242 | 240 | 147 | 1,164 | 658 | 1,177 | 1,572 | 4 |
| `v7.2.24` | 242 | 240 | 147 | 1,165 | 659 | 1,178 | 1,574 | 4 |

These are deliberately separated release lines, not a claim that every maintenance release has been tested. The tag and source hash are pinned in the verifier so changes to upstream tags or download content fail closed. The fixtures exercise actual version-specific `IVirtualBox` UUID and reserved-method changes, rather than assuming one API identity across releases.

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

This is a semantic model, not yet a COM ABI model. The retained XIDL declaration
order is source evidence only; it does not establish the final COM vtable order.
In particular, it does not infer vtable slots, COM method ordering, HRESULT/retval
transformation, parameter marshaling, or generated interface declarations. Those
require separate verification against Oracle's generated MIDL/type-library metadata.
## Upstream compatibility smoke test

The parser tests include a compact, non-verbatim structural sample based on
VirtualBox 7.2.24 `src/VBox/Main/idl/VirtualBox.xidl`. It exercises the upstream
DOCTYPE declaration, interface UUIDs and inheritance, reserved-member metadata,
attribute SAFEARRAYs, `dir="in"` / `dir="out"` method parameters and enum values.
The fixture is deliberately not a vendored copy of Oracle source; see the
[upstream XIDL source](https://fossies.org/linux/VirtualBox/src/VBox/Main/idl/VirtualBox.xidl)
for the complete release input. The upstream build uses this XIDL as the master
Main API declaration and generates COM/XPCOM IDL from it.

