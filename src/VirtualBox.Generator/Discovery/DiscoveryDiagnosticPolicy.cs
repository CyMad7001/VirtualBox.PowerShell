namespace VirtualBox.Generator.Discovery;

/// <summary>Applies the shared fail-closed policy to discovery diagnostics.</summary>
public static class DiscoveryDiagnosticPolicy
{
    /// <summary>Warnings are informational; errors and unknown severities block generation.</summary>
    public static bool IsBlocking(DiscoveryDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return !string.Equals(diagnostic.Severity, "Warning", StringComparison.OrdinalIgnoreCase);
    }

    public static bool HasBlocking(IEnumerable<DiscoveryDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        return diagnostics.Any(IsBlocking);
    }
}
