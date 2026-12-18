namespace VirtualBox.Generator.Discovery;

/// <summary>Determines whether XIDL declarations are structurally safe to consider for COM generation.</summary>
public static class ComTypeValidationGate
{
    /// <summary>Errors in the XIDL type index block generation; warnings remain visible but non-blocking.</summary>
    public static ComTypeValidationResult Evaluate(ApiTypeIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);
        var blocking = index.Diagnostics
            .Where(d => d.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => d.Code, StringComparer.Ordinal)
            .ThenBy(d => d.Message, StringComparer.Ordinal)
            .ToArray();
        return new ComTypeValidationResult(blocking.Length == 0, blocking);
    }
}

public sealed record ComTypeValidationResult(
    bool IsEligible,
    IReadOnlyList<DiscoveryDiagnostic> BlockingDiagnostics);
