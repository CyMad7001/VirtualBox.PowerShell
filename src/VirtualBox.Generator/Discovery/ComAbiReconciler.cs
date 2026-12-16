namespace VirtualBox.Generator.Discovery;

/// <summary>
/// Reconciles XIDL method semantics with independently observed COM type-library
/// evidence. It reports mismatches; it never fabricates ABI details.
/// </summary>
public static class ComAbiReconciler
{
    public static ComAbiReconciliation Reconcile(ApiMethodAbi xidl, ComMethodEvidence com)
    {
        ArgumentNullException.ThrowIfNull(xidl);
        ArgumentNullException.ThrowIfNull(com);

        var diagnostics = new List<DiscoveryDiagnostic>();
        if (!Guid.TryParse(com.InterfaceId, out _))
            diagnostics.Add(Error("COM301", "COM interface identifier is not a valid GUID.", com.MethodName));

        if (com.VtableSlot < 3)
            diagnostics.Add(Error("COM302", "A COM interface method slot must follow IUnknown's three slots.", com.MethodName));

        if (!string.Equals(xidl.Name, com.MethodName, StringComparison.Ordinal))
            diagnostics.Add(Error("COM303",
                $"XIDL method '{xidl.Name}' does not match COM method '{com.MethodName}'.", com.MethodName));

        if (!com.ReturnsHResult)
            diagnostics.Add(Error("COM304",
                "Observed COM method does not expose an HRESULT return; verify the type-library projection.", com.MethodName));

        if (xidl.Parameters.Count != com.Parameters.Count)
            diagnostics.Add(Error("COM305",
                $"Parameter count differs: XIDL has {xidl.Parameters.Count}, COM has {com.Parameters.Count}.",
                com.MethodName));

        var count = Math.Min(xidl.Parameters.Count, com.Parameters.Count);
        for (var i = 0; i < count; i++)
        {
            var expected = xidl.Parameters[i].Direction;
            var observed = com.Parameters[i].Direction;
            if (expected != ApiParameterDirection.Unspecified &&
                !DirectionsCompatible(expected, observed))
            {
                diagnostics.Add(Error("COM306",
                    $"Parameter {i} ('{xidl.Parameters[i].Name}') direction differs: XIDL {expected}, COM {observed}.",
                    xidl.Parameters[i].Name));
            }
        }

        if (com.RetvalParameterIndex is int retval)
        {
            if (retval < 0 || retval >= com.Parameters.Count)
                diagnostics.Add(Error("COM307", "COM retval parameter index is outside the parameter list.", com.MethodName));
            else if (com.Parameters[retval].Direction == ComParameterDirection.In)
                diagnostics.Add(Error("COM308", "COM retval parameter must be an out or in/out parameter.", com.MethodName));
        }

        return new ComAbiReconciliation(diagnostics.Count == 0, diagnostics);
    }

    private static bool DirectionsCompatible(ApiParameterDirection xidl, ComParameterDirection com) =>
        (xidl, com) switch
        {
            (ApiParameterDirection.In, ComParameterDirection.In) => true,
            (ApiParameterDirection.Out, ComParameterDirection.Out) => true,
            (ApiParameterDirection.InOut, ComParameterDirection.InOut) => true,
            _ => false
        };

    private static DiscoveryDiagnostic Error(string code, string message, string? location) =>
        new(code, "Error", message, location);
}

/// <summary>Normalized evidence extracted from ITypeInfo / ITypeLib.</summary>
public sealed record ComMethodEvidence(
    string InterfaceId,
    string MethodName,
    int VtableSlot,
    bool ReturnsHResult,
    IReadOnlyList<ComParameterEvidence> Parameters,
    int? RetvalParameterIndex = null);

public sealed record ComParameterEvidence(ComParameterDirection Direction);

public enum ComParameterDirection { In, Out, InOut }

public sealed record ComAbiReconciliation(
    bool IsCompatible,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);
