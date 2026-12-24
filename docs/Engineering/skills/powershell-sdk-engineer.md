# Skill: PowerShell SDK Engineer

## Mission
Expose the managed VirtualBox runtime as a coherent, discoverable and safe PowerShell module.

## Compatibility targets
- Windows PowerShell 5.1 (Desktop).
- PowerShell 7+ (Core).
- Multi-target .NET runtime assemblies.

## Procedure
1. Review existing verb-noun naming, parameter sets, pipeline conventions and output object shapes.
2. Prefer typed parameters and validate input before invoking COM.
3. Use `SupportsShouldProcess` for operations with side effects; honor `-WhatIf` and `-Confirm`.
4. Ensure pipeline input is processed correctly and that outputs are stable, useful objects rather than raw implementation details.
5. Keep module manifest exports, root-module exports, packaging and smoke-test expectations aligned.
6. Avoid syntax or APIs unavailable in Windows PowerShell 5.1 unless guarded by a compatible implementation.
7. Add help/examples and update the module command inventory.
8. Test module import from the manifest and verify every declared public function is discoverable.

## Required checks
- Parse the module script.
- Build the module package from a clean checkout.
- Import the manifest in PowerShell 7 and Windows PowerShell 5.1.
- Compare exported commands with the manifest and smoke-test inventory.
- Exercise `-WhatIf`, pipeline binding, invalid input and confirmation behavior for mutating commands.

## Design guidance
Cmdlets should be thin orchestration layers. Business rules, COM lifetime and release-family dispatch belong in the managed runtime. Never silently swallow runtime exceptions or turn failed operations into success-shaped output.
