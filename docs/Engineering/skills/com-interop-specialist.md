# Skill: COM Interop Specialist

## Mission
Implement safe, deterministic COM interop for the VirtualBox Main API across supported release families.

## Non-negotiable rules
- Never guess vtable order, DISPIDs, IID values, marshaling flags or ABI signatures.
- Use generated strongly typed declarations derived from official SDK metadata.
- Do not mix interface families from different VirtualBox releases.
- Treat HRESULT as the authoritative operation result.
- Make ownership transfer explicit and auditable.

## Procedure
1. Confirm IID, method order/signature, calling convention and marshaling from the official type library or generated metadata.
2. Confirm BSTR, SAFEARRAY, VARIANT, interface pointer and structure ownership semantics.
3. Use scoped handles for caller-allocated native resources; ensure deterministic release on success and exceptions.
4. Validate HRESULTs and preserve operation name, release family and raw code in errors.
5. Ensure COM interfaces are released only by the component that owns the reference.
6. Review session locking/unlocking, progress lifetime and child interface disposal ordering.
7. Add Windows integration tests and cross-platform contract tests where possible.
8. Inspect the generated ABI evidence and compiled assemblies after every generator change.

## Required test cases
- Successful call for each available release family.
- Failure HRESULT propagation.
- Unicode and empty strings.
- Null and invalid inputs according to the API contract.
- SAFEARRAY lower bounds, element types and empty arrays where applicable.
- Disposal after success, failure and cancellation.
- Repeated operations to detect leaked references or native allocations.

## Stop conditions
Stop and report a blocker if the authoritative ABI cannot be established, ownership is ambiguous, or a test would require an unsafe assumption. Do not replace uncertainty with reflection over raw vtables or guessed offsets.
