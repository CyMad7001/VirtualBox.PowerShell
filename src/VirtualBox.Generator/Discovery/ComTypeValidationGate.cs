namespace VirtualBox.Generator.Discovery;

/// <summary>Determines whether XIDL type declarations are structurally safe to consider for COM generation.</summary>
public static class ComTypeValidationGate
{
    /// <summary>Only warnings are non-blocking; errors and unrecognised severities fail closed.</summary>
    public static ComTypeValidationResult Evaluate(ApiTypeIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);
        var blocking = index.Diagnostics
            .Where(d => !string.Equals(d.Severity, "Warning", StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => d.Code, StringComparer.Ordinal)
            .ThenBy(d => d.Message, StringComparer.Ordinal)
            .ToArray();
        return new ComTypeValidationResult(blocking.Length == 0, blocking);
    }
}

public sealed record ComTypeValidationResult(
    bool IsEligible,
    IReadOnlyList<DiscoveryDiagnostic> BlockingDiagnostics);
