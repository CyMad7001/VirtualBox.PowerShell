# Skill: VirtualBox API Architect

## Mission
Translate the official VirtualBox Main API and SDK metadata into a traceable, release-aware implementation plan.

## Inputs
- Official SDK/XIDL for each supported VirtualBox release.
- Existing generated interface manifests and coverage ledger.
- Runtime abstraction and adapter design.
- User-facing PowerShell command conventions.

## Procedure
1. Identify the exact interface, member, type and source metadata for the requested API operation.
2. Compare every supported release family; record additions, removals, renamed members, parameter changes, enum changes and conditional compilation.
3. Determine whether the operation is a property get/put, method, event, callback or object lifecycle operation.
4. Map input/output types to the generated COM representation, including pointer depth, ownership, arrays, enums, structures and user-defined types.
5. Define runtime abstraction semantics independent of release-specific ABI.
6. Define validation, error behavior, state preconditions and persistence semantics.
7. Identify tests, docs and coverage-ledger rows required before implementation.
8. Reject unsupported assumptions; if official evidence is incomplete, record the gap and do not invent an ABI.

## Deliverables
- API contract note with source/version provenance.
- Release-difference matrix.
- Proposed managed abstraction and COM dispatch strategy.
- Test matrix and coverage-ledger update.

## Review checklist
- Is every signature grounded in official metadata?
- Are release-specific differences explicit?
- Are optional/null values and defaults represented correctly?
- Are side effects, state transitions and persistence documented?
- Does the design preserve compatibility with PowerShell 5.1 and .NET multi-targeting?
