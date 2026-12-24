# VirtualBox PowerShell SDK Engineering Playbook

This playbook defines the repeatable engineering workflow for the VirtualBox PowerShell SDK. It adapts useful practices from agent-oriented engineering systems to this repository's actual toolchain: ChatGPT-assisted development, GitHub operations through ComposIO, and GitHub Actions as the authoritative build and test environment.

It does not assume a local coding-agent runtime or autonomous background agents.

## Project invariants

- All implementation work for the current development line is committed to `feature/v0.1`. Do not modify or merge `main`.
- The target is a comprehensive, version-aware SDK over the VirtualBox Main API, not a hand-picked collection of examples.
- Compatibility targets remain Windows PowerShell 5.1 and PowerShell 7+, with multi-target .NET assemblies.
- Release-specific COM ABI differences must be explicit and verified against official SDK metadata. Never infer vtable slots or signatures from memory.
- COM interface ownership, HRESULT handling, BSTR/SAFEARRAY marshalling, native allocations and disposal order are correctness and safety boundaries.
- API completeness is measured against a versioned inventory. Do not claim complete coverage without a reproducible comparison.
- No release is published until all release gates in this playbook are met.

## Delivery loop

Every implementation slice follows this sequence.

1. **Understand** — inspect the current branch, relevant source, generated metadata, tests, docs and latest CI. Resolve the precise API contract and release differences.
2. **Plan** — identify files, ABI impacts, ownership rules, error behavior, tests, docs and coverage-ledger changes. Keep changes vertically complete and bounded.
3. **Implement** — modify source and tests together. Generated files must be reproducible from their declared inputs and generator version.
4. **Verify** — build all target frameworks; run unit, contract, packaging and PowerShell smoke tests; run Windows PowerShell 5.1 checks; run release-corpus and COM integration checks when the workflow/environment supports them.
5. **Review** — inspect the complete diff for unsafe interop, resource leaks, incomplete error handling, misleading docs, compatibility regressions and untested paths.
6. **Ship the slice** — commit a coherent change to `feature/v0.1`, dispatch or observe CI, inspect failed jobs and logs, fix root causes, then rerun. Do not mark a slice complete while required checks are pending or failing.

## Evidence requirements

For every public API operation, record:
- Official Main API interface/member and source SDK/XIDL revision.
- Presence and signature for each supported release family.
- Generated interop declaration and ABI evidence.
- Runtime adapter or dispatch implementation.
- Input validation and HRESULT behavior.
- Ownership, marshalling and disposal rules.
- Unit/contract coverage and real COM integration coverage.
- PowerShell cmdlet exposure, if applicable.
- Documentation and known limitations.

The coverage ledger is the source of truth. Use explicit states such as Not started, Discovered, Generated, Implemented, Tested, Verified and Unsupported. Distinguish compile-time verification from execution against a real VirtualBox installation.

## COM and native-resource rules

- Prefer generated, strongly typed declarations and explicit release-family dispatch.
- Use scoped wrappers for BSTR, SAFEARRAY and other owned native resources.
- Never free memory owned by the COM server or release an interface whose ownership was not transferred.
- Preserve HRESULT values and operation context in exceptions.
- Do not hide failures behind broad catches, silent fallbacks or test skips.
- Dispose progress/session/interface objects in documented order; unlock sessions even when operations fail.
- Integration cleanup must be resilient and must report incomplete cleanup rather than masking it.

## Test policy

- Add a regression test for each discovered defect.
- Test invalid inputs and failure HRESULTs, not only success paths.
- Test Unicode, empty and null cases for string marshalling where contractually valid.
- Run cross-platform tests for pure managed logic and Windows-only tests for COM.
- Real-runtime tests must be opt-in or environment-gated, but must not skip an unknown failure as an environmental limitation.
- A host capability skip is permitted only when a specific, positively identified prerequisite is absent and the reason is reported.
- Keep CI as the authoritative evidence; local or workbench inspection is supplementary.

## Documentation and release discipline

- Update user documentation, examples, API reference and coverage ledger with each public feature.
- Clearly identify release-family limitations and unsupported options.
- Keep generated metadata provenance and regeneration commands documented.
- Use semantic, focused commits.
- Do not create a release or claim production readiness until all release families, PowerShell editions, package contents, API inventory and real COM checks meet the acceptance criteria.
