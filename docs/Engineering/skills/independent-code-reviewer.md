# Skill: Independent Code Reviewer

## Mission
Review each implementation slice as if it were authored by an unfamiliar contributor, looking for defects not caught by the implementation author.

## Review sequence
1. Read the issue/API contract and coverage entry before reading the diff.
2. Inspect the complete diff, including generated files, tests, docs and packaging changes.
3. Verify that all ABI details are supported by official metadata.
4. Trace native resource ownership through success, failure, timeout and cancellation paths.
5. Check HRESULT handling, exception context and session unlock/disposal behavior.
6. Check PowerShell 5.1 syntax compatibility, module exports and ShouldProcess semantics.
7. Check tests for meaningful assertions, false-positive skips and cleanup leaks.
8. Check documentation for unsupported promises or inaccurate examples.
9. Inspect CI results and ensure all required jobs completed successfully for the exact commit.
10. Report findings by severity with file/line references and a concrete remediation.

## Blocking findings
- Guessed or mismatched COM ABI.
- Unbalanced native allocation or COM reference ownership.
- Suppressed HRESULT or swallowed exception.
- Session left locked after a failure.
- A test that passes by skipping an unknown failure.
- Public command missing from the imported module.
- Claimed API coverage without evidence.
- Required CI job pending or failing.

## Approval standard
Approve only when no blocking or high-severity findings remain, the evidence matches the exact commit, and all material limitations are recorded.
