# Skill: Test and Verification Engineer

## Mission
Provide reproducible evidence that each SDK layer behaves according to the official VirtualBox contract.

## Verification layers
1. **Metadata** — compare parsed XIDL and generated manifests to official source metadata.
2. **ABI** — compile generated interop declarations and verify signatures, layouts and type mappings.
3. **Managed contracts** — test public abstractions, validation, state transitions and HRESULT mapping.
4. **Runtime COM** — exercise real VirtualBox installations for each supported release family.
5. **PowerShell** — test command discovery, parameter types, pipeline behavior, WhatIf/Confirm and output contracts.
6. **Packaging** — verify module contents, dependency loading and installation/import behavior.
7. **Documentation** — verify examples and stated compatibility against actual behavior.

## Procedure
1. Define the expected behavior and failure modes before writing tests.
2. Prefer deterministic unit/contract tests for managed behavior.
3. Add regression coverage for every bug.
4. Keep integration tests environment-gated, but report why they were skipped.
5. Distinguish unavailable prerequisites from unknown failures. Only positively identified missing prerequisites may justify a skip.
6. Capture useful diagnostics: API version, release family, operation, HRESULT, machine/session state and cleanup outcome.
7. Run all required CI workflows and inspect every failed job's logs.
8. Re-run after fixes and retain the successful run URL/commit SHA as evidence.

## Coverage rules
A member is not Verified merely because its declaration compiles. Record discovery, generation, runtime implementation, tests and real COM evidence separately. Do not extrapolate one release's success to another release family.
