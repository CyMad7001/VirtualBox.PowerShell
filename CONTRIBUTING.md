# Contributing

## Principles

1. Oracle's XIDL and the installed type library are authoritative inputs; do not hand-invent interface contracts.
2. Keep generated output separate from handwritten code.
3. Preserve source release, generator version and input hashes in every manifest.
4. Treat missing runtime interfaces as compatibility differences, not parser failures.
5. Do not claim API coverage without a machine-generated comparison report.

## Build

Install the .NET 8 SDK. Run `dotnet build VirtualBox.PowerShell.sln` and `dotnet test VirtualBox.PowerShell.sln`.

## Updating an API baseline

Use an exact upstream VirtualBox tag. Record the tag and commit SHA alongside the XIDL input. Do not silently track a moving branch for release manifests.

## Generated files

Generated files must be reproducible. Changes to generated output should include the generator change or the exact source/toolchain update that explains the difference.

## COM testing

COM integration tests require Windows and a matching installed VirtualBox runtime. Keep them separate from cross-platform parser tests.
