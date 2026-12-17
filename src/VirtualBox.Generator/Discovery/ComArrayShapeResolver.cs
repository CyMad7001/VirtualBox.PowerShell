namespace VirtualBox.Generator.Discovery;

/// <summary>Validates fixed CARRAY bounds and SAFEARRAY element descriptors from typelib evidence.</summary>
public static class ComArrayShapeResolver
{
    public static ComArrayShapeResolution Resolve(ComTypeLibraryEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        ArgumentNullException.ThrowIfNull(evidence.Types);
        var arrays = new List<ComResolvedArrayShape>();
        var diagnostics = new List<DiscoveryDiagnostic>();
        foreach (var type in evidence.Types)
        {
            foreach (var variable in type.Variables ?? Array.Empty<ComVariableEvidence>())
                if (variable.TypeDescriptor is not null) Visit(type.Name + "." + variable.Name, variable.TypeDescriptor);
            foreach (var function in type.Functions ?? Array.Empty<ComFunctionEvidence>())
            {
                if (function.TypeDescriptor is not null) Visit(type.Name + "." + function.Name + ".return", function.TypeDescriptor);
                foreach (var parameter in function.Parameters ?? Array.Empty<ComFunctionParameterEvidence>())
                    if (parameter.TypeDescriptor is not null) Visit(type.Name + "." + function.Name + "." + parameter.Name, parameter.TypeDescriptor);
            }
            if (type.VtableInterface is not null)
                foreach (var function in type.VtableInterface.Functions ?? Array.Empty<ComFunctionEvidence>())
                {
                    if (function.TypeDescriptor is not null) Visit(type.Name + ".VTable." + function.Name + ".return", function.TypeDescriptor);
                    foreach (var parameter in function.Parameters ?? Array.Empty<ComFunctionParameterEvidence>())
                        if (parameter.TypeDescriptor is not null) Visit(type.Name + ".VTable." + function.Name + "." + parameter.Name, parameter.TypeDescriptor);
                }
        }
        return new(evidence.SchemaVersion, arrays, diagnostics.OrderBy(item => item.Code, StringComparer.Ordinal).ThenBy(item => item.Location, StringComparer.Ordinal).ToArray());

        void Visit(string owner, ComTypeDescriptorEvidence descriptor, int depth = 0)
        {
            if (depth > 32)
            {
                diagnostics.Add(Error("COM901", "Array/type descriptor nesting exceeds the supported validation depth.", owner));
                return;
            }
            var isSafeArray = descriptor.Kind.Equals("SafeArray", StringComparison.OrdinalIgnoreCase) || descriptor.VarType.Equals("VT_SAFEARRAY", StringComparison.OrdinalIgnoreCase);
            var isCArray = descriptor.Kind.Equals("CArray", StringComparison.OrdinalIgnoreCase) || descriptor.VarType.Equals("VT_CARRAY", StringComparison.OrdinalIgnoreCase);
            if (isSafeArray || isCArray)
            {
                var shapeDiagnostics = new List<DiscoveryDiagnostic>();
                if (descriptor.ElementType is null)
                    Add(isSafeArray ? "COM902" : "COM903", isSafeArray
                        ? "SAFEARRAY descriptor has no element TYPEDESC; element marshaling cannot be determined."
                        : "CARRAY descriptor has no element TYPEDESC.");
                if (isCArray)
                {
                    if (descriptor.Dimensions is null || descriptor.Dimensions.Count == 0)
                        Add("COM904", "CARRAY descriptor has no fixed dimension bounds.");
                    else
                    {
                        for (var i = 0; i < descriptor.Dimensions.Count; i++)
                        {
                            var dimension = descriptor.Dimensions[i];
                            if (dimension.ElementCount == 0)
                                Add("COM905", $"CARRAY dimension {i} has zero elements.");
                            var upperBound = (long)dimension.LowerBound + dimension.ElementCount - 1L;
                            if (dimension.ElementCount > 0 && (upperBound < int.MinValue || upperBound > int.MaxValue))
                                Add("COM906", $"CARRAY dimension {i} lower/upper bounds exceed the supported signed 32-bit range.");
                        }
                    }
                }
                // SAFEARRAY dimensions are runtime descriptor metadata, not a fixed TYPEDESC bound.
                // Do not reject absent Dimensions for SAFEARRAY.
                arrays.Add(new(owner, isSafeArray ? "SAFEARRAY" : "CARRAY", descriptor.ElementType is not null,
                    isSafeArray ? null : descriptor.Dimensions?.Count, descriptor.Dimensions?.ToArray() ?? Array.Empty<ComArrayDimensionEvidence>(),
                    shapeDiagnostics.ToArray()));
                diagnostics.AddRange(shapeDiagnostics);
                void Add(string code, string message)
                {
                    var item = new DiscoveryDiagnostic(code, "Error", message, owner);
                    shapeDiagnostics.Add(item);
                }
            }
            if (descriptor.ElementType is not null) Visit(owner + "[]", descriptor.ElementType, depth + 1);
            if (descriptor.AliasTarget is not null) Visit(owner + ".alias", descriptor.AliasTarget, depth + 1);
        }
        static DiscoveryDiagnostic Error(string code, string message, string location) => new(code, "Error", message, location);
    }
}

public sealed record ComResolvedArrayShape(string Owner, string Kind, bool HasElementType, int? FixedRank,
    IReadOnlyList<ComArrayDimensionEvidence> Dimensions, IReadOnlyList<DiscoveryDiagnostic> Diagnostics)
{
    public bool IsValid => HasElementType && Diagnostics.All(item => !item.Severity.Equals("Error", StringComparison.OrdinalIgnoreCase));
}
public sealed record ComArrayShapeResolution(string SchemaVersion, IReadOnlyList<ComResolvedArrayShape> Arrays,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);
