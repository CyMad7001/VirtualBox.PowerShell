# Engineering playbook

This playbook governs implementation of the VirtualBox.PowerShell SDK. It adapts evidence-led engineering, explicit verification, staged delivery and independent review practices to this repository and its ChatGPT + ComposIO + GitHub workflow.

## Operating contract

- Work on `feature/v0.1` only. Never commit to, reset, merge into, or otherwise modify `main`.
- Use the connected GitHub account through ComposIO for repository reads, commits, workflow dispatch and CI inspection. Do not require a local coding-agent runtime.
- Continue through implementation, verification and review without asking for routine permission. Stop only for a genuinely blocking product/security decision, unavailable credentials, destructive ambiguity, or missing upstream evidence.
- Make small, logically coherent commits. Never claim a change is complete until the relevant tests and CI jobs have passed.
- Treat the current branch as source of truth; re-read branch HEAD before committing and after every commit.
- Do not conceal failures by weakening assertions, silently skipping tests, widening catches, or converting unknown errors into environmental skips.

## Six-stage delivery loop

### 1. Understand
1. Confirm branch, HEAD SHA, clean/expected working state and latest workflow run.
2. Read the relevant source, tests, generated metadata, docs and project conventions.
3. State the observed problem, expected behavior, affected release families and evidence needed.
4. Separate confirmed facts from hypotheses. Never infer a COM contract from method names alone.

### 2. Plan
1. Identify the smallest vertical slice that delivers observable behavior.
2. Trace the public API through PowerShell, managed abstractions, release adapter, generated COM declaration and native ownership boundary.
3. Define success and failure cases, release-specific differences, ownership transfer and cleanup.
4. Add/update a coverage-ledger row before claiming a surface is supported.
5. Identify the exact test layers: unit, ABI/generator, Windows COM, installed VirtualBox runtime, PowerShell 5.1 and PowerShell 7.

### 3. Implement
1. Prefer handwritten release-neutral contracts with strongly typed per-release adapters.
2. Keep generated files generated. Modify the generator and evidence inputs, then regenerate; do not hand-edit generated COM interfaces.
3. Preserve HRESULTs and operation names. Check every HRESULT-returning call.
4. Make pointer ownership explicit. Pair every owned BSTR, SAFEARRAY, VARIANT, COM interface and session/progress resource with one deterministic release path.
5. Do not assume COM interfaces, IIDs, enum values or vtable layouts are compatible across release families.
6. Reject unsupported options explicitly. Never silently discard encryption, platform, storage or other caller intent.
7. Add tests in the same commit as behavior changes.

### 4. Verify
Run the narrowest relevant tests first, then the full solution build and test suite. On Windows, run the real COM type-library reconciliation and installed VirtualBox integration tests. Verify the module package and both PowerShell host smoke tests. On Linux, verify portable build/test paths; platform-specific skips must be explicit and narrowly justified.

For every workflow:
- inspect run status and conclusion (a queued or in-progress run is not success);
- inspect every job and failed/skipped step;
- inspect logs for the actual cause when any step fails;
- rerun after fixes and verify the new run is attached to the intended branch/commit.

### 5. Independently review
Review the final diff as if it were written by someone else. Check:
- ABI signatures and release compatibility against pinned upstream XIDL and official type-library evidence;
- HRESULT handling, pointer ownership, nulls, array shape, BSTR/VARIANT behavior and cleanup on exceptions;
- resource/session ordering and failure recovery;
- API consistency, validation, PowerShell naming, docs and compatibility;
- tests that prove both success and failure paths;
- accidental unrelated changes, generated-file drift, secrets and unsafe commands.

A passing build is necessary, not sufficient. Resolve every material review finding before marking the slice complete.

### 6. Complete
1. Commit the reviewed slice to `feature/v0.1`.
2. Dispatch/observe CI and verify all required jobs for that commit.
3. Update documentation and the coverage ledger with evidence and remaining limitations.
4. Report commit SHA, CI run link, passed checks, limitations and the next concrete slice.
5. Do not publish a release or claim full API coverage until the release acceptance criteria are met.

## VirtualBox-specific invariants

- Oracle XIDL and matching official SDK type libraries are authoritative. Pin release tags, commits and hashes.
- The target release corpus currently includes 6.1.4, 7.0.6, 7.1.8, 7.2.4 and 7.2.24; installed runtime validation includes 6.1.50, 7.0.20, 7.1.8 and 7.2.24.
- Runtime targets remain .NET Standard 2.0 and .NET 8, supporting Windows PowerShell 5.1 and PowerShell 7+ according to the documented host/runtime matrix.
- Keep version-specific COM interfaces and adapter calls isolated. A common public contract does not imply common ABI.
- Do not treat the generated API catalog as a complete managed wrapper.
- Do not report 100% coverage without a machine-generated, release-by-release member/ABI coverage report and tests for every claimed public operation.
- VM integration tests must clean up disposable VMs even when launch/progress operations fail. Skip only on a positively identified unsupported environment; unknown failures remain failures.
- Machine creation and registration are distinct Main API operations. A newly created machine is not registered until RegisterMachine succeeds.

## Definition of done for a vertical slice

- Public behavior and unsupported cases are documented.
- Release-specific ABI evidence is recorded.
- Unit/contract tests cover validation, success, HRESULT failure and cleanup.
- Relevant Windows integration and cross-platform tests pass.
- PowerShell 5.1/7 compatibility is preserved where applicable.
- CI passes on the branch commit.
- Independent review finds no unresolved high-severity issue.
- Coverage ledger and user-facing docs match actual implementation.


## Resumable implementation checkpoint

The rolling execution state, ordered roadmap, per-slice checkpoint template and fresh-context resume protocol live in [IMPLEMENTATION-ROADMAP.md](IMPLEMENTATION-ROADMAP.md). Update that file after every verified implementation slice.

## Specialist skill guides

Use these focused guides as review and implementation lenses. They are version-controlled project instructions, not autonomous local agents; ChatGPT applies them during the ComposIO/GitHub workflow.

- [VirtualBox API Architect](skills/virtualbox-api-architect.md): XIDL discovery, API inventory, release diffs and coverage boundaries.
- [COM Interop Specialist](skills/com-interop-specialist.md): ABI signatures, marshalling, HRESULTs, ownership and cleanup.
- [PowerShell SDK Engineer](skills/powershell-sdk-engineer.md): public cmdlet design, PowerShell 5.1/7 compatibility and module packaging.
- [Test and Verification Engineer](skills/test-verification-engineer.md): test layers, release matrices, negative cases and CI evidence.
- [Independent Code Reviewer](skills/independent-code-reviewer.md): adversarial review of the final diff and unresolved risks.

For each vertical slice, select the relevant specialist guides, then apply the full six-stage loop above. A role guide never overrides the operating contract, pinned upstream evidence or the completion checklist.
