# Versioning strategy

GitVersion calculates package and assembly versions from Git history. The repository starts at `0.1.0` and uses `main` as the stable integration branch.

The active development branch is `feature/v0.1`. Its prerelease label is derived from the branch name. Validate the calculated version in CI before publishing packages; branch labels and increment rules can affect the numeric patch component.

Release branches use `release/<semver>` and hotfix branches use `hotfix/<name>` when those workflows are introduced. No release is published directly from a feature branch.
