# Repository engineering instructions

This repository is developed and maintained through the ChatGPT + ComposIO + GitHub workflow. A local coding-agent runtime is not required. Treat the version-controlled engineering guidance as the project contract.

## Required reading

Before changing code, read:

1. [Engineering playbook](docs/Engineering/PLAYBOOK.md)
2. [SDK completion checklist](docs/Engineering/COMPLETION-CHECKLIST.md)
3. [API coverage ledger](docs/Engineering/COVERAGE-LEDGER.md)
4. The relevant specialist guide under [docs/Engineering/skills](docs/Engineering/skills/).

Use the API Architect, COM Interop Specialist, PowerShell SDK Engineer, Test and Verification Engineer, and Independent Code Reviewer guides as appropriate to the change. These are reusable instructions for the ChatGPT workflow and future contributors; they do not require installing or running an external agent framework.

## Branch and repository safety

- Work only on feature/v0.1 unless the repository owner explicitly changes this instruction.
- Never commit to, reset, merge into, or otherwise modify main.
- Use the connected GitHub account through ComposIO for repository reads, commits, workflow dispatch and CI inspection.
- Re-read the branch head before committing. After committing, verify the resulting SHA and changed paths.
- Keep commits small, cohesive and reviewable. Do not overwrite unrelated changes.
- Do not expose credentials, tokens, private keys or other secrets in source, logs, test output or documentation.

## Required delivery loop

For every meaningful vertical slice:

1. **Understand** — inspect current branch state, upstream XIDL/SDK evidence, release-specific declarations, related implementation, tests, docs and latest CI. Separate facts from hypotheses.
2. **Plan** — identify the public behavior, release families, ABI differences, ownership/lifetime rules, failure cases, test layers and coverage-ledger updates.
3. **Implement** — make the smallest coherent change. Keep generated artifacts generated; modify their source/generator and regenerate rather than hand-editing generated COM declarations.
4. **Verify** — run focused tests, full build/tests, PowerShell module packaging and PowerShell 5.1/7 smoke tests. Run Windows COM and installed VirtualBox release-family tests where applicable.
5. **Review** — inspect the final diff independently for ABI accuracy, HRESULT handling, COM pointer/BSTR/SAFEARRAY/VARIANT ownership, cleanup, compatibility, public API consistency, security and test gaps.
6. **Complete** — commit to feature/v0.1, inspect every required CI job and its logs, update the coverage ledger and docs, and report the exact commit, workflow evidence and remaining limitations.

Do not ask for routine permission to continue. Stop only for a genuinely blocking product/security decision, unavailable credentials, destructive ambiguity or missing authoritative upstream evidence.

## Technical invariants

- Target PowerShell 5.1 and PowerShell 7+ and the documented multi-target .NET frameworks.
- Keep VirtualBox release-specific COM interfaces and adapters isolated. A shared managed contract does not imply a shared COM ABI.
- Treat Oracle XIDL and matching official VirtualBox SDK type libraries as authoritative. Record release tags, source commits/hashes and reconciliation evidence.
- Never infer vtable order, IIDs, enum values, method signatures or marshalling rules from names alone.
- Check every HRESULT. Preserve operation names and error codes in exceptions.
- Make COM interface, BSTR, SAFEARRAY, VARIANT, session and progress ownership explicit; release resources deterministically on success and failure.
- Reject unsupported caller intent explicitly. Do not silently drop encryption, platform, storage, network or other options.
- Do not hide failures with broad catches, broad skips, weakened assertions or environment-based assumptions. Skip an integration test only when a positively identified prerequisite is unavailable, and keep unknown failures as failures.
- Keep real VirtualBox integration tests isolated and ensure disposable VMs are cleaned up even when operations fail.
- Do not claim complete API coverage without a measured member-by-member inventory and verified disposition for every member.

## Completion and release gate

A successful build is necessary but not sufficient. A slice is complete only when its focused and relevant regression tests pass, required CI jobs for the exact commit succeed, the independent review has no unresolved blocking/high-severity findings, the coverage ledger and docs reflect actual behavior, and known limitations are explicit.

Do not publish a release or claim the SDK is complete until every mandatory item in the completion checklist is satisfied. Report failures and pending jobs honestly.
