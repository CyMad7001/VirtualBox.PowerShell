# SDK Completion Checklist

Use this checklist before declaring a release candidate or marking the SDK complete.

## API coverage
- [ ] Enumerate all interfaces, methods, properties, events, enums, structs, constants, typedefs and coclasses from official metadata for every supported release.
- [ ] Reconcile release-specific additions, removals and signature changes.
- [ ] Generate typed interop declarations reproducibly.
- [ ] Maintain a member-level coverage ledger with evidence links.
- [ ] Identify unsupported or intentionally deferred members explicitly.
- [ ] Do not claim complete coverage until every inventory row has a verified disposition.

## Runtime and COM
- [ ] Every implemented operation has release-aware dispatch.
- [ ] HRESULTs are preserved and translated consistently.
- [ ] BSTR/SAFEARRAY/VARIANT and native memory ownership is tested.
- [ ] COM interface references and session/progress objects are disposed deterministically.
- [ ] Lock/unlock and failure cleanup paths are verified.
- [ ] Real-runtime tests cover each supported release family.

## PowerShell and packaging
- [ ] Cmdlet inventory and module manifest exports agree.
- [ ] Root module exports and manifest exports agree.
- [ ] PowerShell 5.1 and PowerShell 7+ smoke tests pass.
- [ ] Mutating commands support ShouldProcess where appropriate.
- [ ] Pipeline binding, validation, output objects and help are tested.
- [ ] Package contains all runtime dependencies and imports from a clean environment.

## Build, CI and review
- [ ] All target frameworks build from a clean checkout.
- [ ] Unit, contract, generator, XIDL, COM and PowerShell tests pass.
- [ ] Required workflow jobs complete successfully for the exact commit.
- [ ] No known failure is hidden by a broad skip or catch.
- [ ] Independent review finds no blocking/high-severity issues.
- [ ] Documentation and examples match implemented behavior.

## Release readiness
- [ ] Versioning and changelog are correct.
- [ ] Provenance of generated SDK metadata is documented.
- [ ] Installation, upgrade and rollback instructions are tested.
- [ ] Known limitations and supported VirtualBox versions are published.
- [ ] No release is created until every mandatory item above is satisfied.
