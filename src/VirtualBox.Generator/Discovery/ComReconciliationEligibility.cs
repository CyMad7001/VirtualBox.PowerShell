namespace VirtualBox.Generator.Discovery;

/// <summary>Applies the final fail-closed eligibility policy to a complete COM reconciliation.</summary>
public static class ComReconciliationEligibility
{
    public static bool Evaluate(
        bool typeValidationEligible,
        bool interfacesCompatible,
        bool coclassesCompatible,
        bool methodsCompatible,
        IEnumerable<bool> requiredLayoutChecks,
        IEnumerable<DiscoveryDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(requiredLayoutChecks);
        ArgumentNullException.ThrowIfNull(diagnostics);

        return typeValidationEligible &&
            interfacesCompatible &&
            coclassesCompatible &&
            methodsCompatible &&
            requiredLayoutChecks.All(isComplete => isComplete) &&
            !diagnostics.Any(DiscoveryDiagnosticPolicy.IsBlocking);
    }
}
