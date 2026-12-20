namespace VirtualBox.Generator.Discovery;

/// <summary>Classifies SAFEARRAY element descriptors without inventing CLR marshaling metadata.</summary>
public static class ComSafeArrayMarshalingResolver
{
    public static ComSafeArrayMarshalingResolution Resolve(IEnumerable<ComTypeDescriptorEvidence> descriptors, ComTypeReferenceResolution references)
    {
        ArgumentNullException.ThrowIfNull(references);
        var result = Resolve(descriptors);
        var diagnostics = result.Diagnostics.ToList();
        foreach (var plan in result.Plans.Where(item => item.UserDefinedTypeGuid.HasValue || !string.IsNullOrWhiteSpace(item.UserDefinedTypeName)))
        {
            var userDefinedTypeGuid = plan.UserDefinedTypeGuid.GetValueOrDefault();
            var matches = references.References.Where(item =>
                (userDefinedTypeGuid != Guid.Empty && item.TypeId == userDefinedTypeGuid) ||
                (!string.IsNullOrWhiteSpace(plan.UserDefinedTypeName) && item.Name.Equals(plan.UserDefinedTypeName, StringComparison.OrdinalIgnoreCase))).ToArray();
            var identity = userDefinedTypeGuid != Guid.Empty ? $"GUID '{userDefinedTypeGuid}'" : $"name '{plan.UserDefinedTypeName}'";
            if (matches.Length == 0 || matches.Any(item => !item.IsResolved))
                diagnostics.Add(new DiscoveryDiagnostic("COM914", "Error",
                    $"SAFEARRAY user-defined element {identity} does not resolve in the captured type-library graph.", plan.Location));
            else if (matches.Any(item => string.IsNullOrWhiteSpace(item.DeclaredTypeKind)))
                diagnostics.Add(new DiscoveryDiagnostic("COM915", "Error",
                    $"SAFEARRAY user-defined element {identity} has no declared TYPEKIND evidence.", plan.Location));
        }
        return new ComSafeArrayMarshalingResolution(result.SchemaVersion, result.Plans,
            diagnostics.OrderBy(item => item.Code, StringComparer.Ordinal).ThenBy(item => item.Location, StringComparer.Ordinal).ToArray());
    }

    public static ComSafeArrayMarshalingResolution Resolve(IEnumerable<ComTypeDescriptorEvidence> descriptors)
    {
        ArgumentNullException.ThrowIfNull(descriptors);
        var plans = new List<ComSafeArrayMarshalingPlan>();
        var diagnostics = new List<DiscoveryDiagnostic>();
        var index = 0;
        foreach (var descriptor in descriptors)
        {
            if (descriptor is not null) Visit($"descriptor[{index}]", descriptor);
            index++;
        }
        return new("1.4", plans.OrderBy(p => p.Location, StringComparer.Ordinal).ToArray(),
            diagnostics.OrderBy(d => d.Code, StringComparer.Ordinal).ThenBy(d => d.Location, StringComparer.Ordinal).ToArray());

        void Visit(string location, ComTypeDescriptorEvidence descriptor, int depth = 0)
        {
            if (depth > 32)
            {
                diagnostics.Add(new("COM911", "Error", "SAFEARRAY element descriptor nesting exceeds the supported analysis depth.", location));
                return;
            }
            var isSafeArray = descriptor.Kind.Equals("SafeArray", StringComparison.OrdinalIgnoreCase) ||
                descriptor.VarType.Equals("VT_SAFEARRAY", StringComparison.OrdinalIgnoreCase);
            if (isSafeArray)
            {
                var element = descriptor.ElementType;
                var classification = Classify(element, out var subtype, out var userGuid, out var explanation);
                var userDefined = FindUserDefined(element);
                plans.Add(new(location, classification, subtype, userGuid, element is not null, explanation,
                    userDefined?.ReferencedTypeName, userDefined?.ReferencedTypeKind));
                if (element is null)
                    diagnostics.Add(new("COM912", "Error", "SAFEARRAY has no captured element descriptor; no marshaling subtype can be selected.", location));
                else if (classification is "Unsupported" or "UnresolvedUserDefined" or "Unknown")
                    diagnostics.Add(new("COM913", "Error", explanation, location));
            }
            if (descriptor.ElementType is not null) Visit(location + "[]", descriptor.ElementType, depth + 1);
            if (descriptor.AliasTarget is not null) Visit(location + ".alias", descriptor.AliasTarget, depth + 1);
        }
    }

    private static string Classify(ComTypeDescriptorEvidence? element, out string? subtype, out Guid? userGuid, out string explanation)
    {
        subtype = null;
        userGuid = null;
        if (element is null) { explanation = "SAFEARRAY element type is missing."; return "Unknown"; }
        if (element.AliasTarget is not null)
            return Classify(element.AliasTarget, out subtype, out userGuid, out explanation);
        var kind = element.Kind;
        var vt = element.VarType;
        if (kind.Equals("Pointer", StringComparison.OrdinalIgnoreCase))
        {
            var userDefined = FindUserDefined(element.ElementType);
            if (userDefined is not null &&
                (userDefined.ReferencedTypeKind?.Equals("TKIND_INTERFACE", StringComparison.OrdinalIgnoreCase) == true ||
                 userDefined.ReferencedTypeKind?.Equals("TKIND_DISPATCH", StringComparison.OrdinalIgnoreCase) == true))
            {
                userGuid = userDefined.ReferencedTypeGuid;
                explanation = "Pointer-valued SAFEARRAY element resolves to a COM interface; generated interface and ownership policy are required.";
                return "UserDefinedInterface";
            }
            explanation = "Pointer-valued SAFEARRAY elements require explicit ABI and ownership analysis; no CLR subtype is inferred.";
            return "Unsupported";
        }
        if (kind.Equals("SafeArray", StringComparison.OrdinalIgnoreCase) || vt.Equals("VT_SAFEARRAY", StringComparison.OrdinalIgnoreCase))
        { subtype = "VT_SAFEARRAY"; explanation = "Nested SAFEARRAY element descriptor captured; runtime and CLR nested-array behavior still requires target-runtime validation."; return "NestedSafeArray"; }
        if (vt.Equals("VT_BSTR", StringComparison.OrdinalIgnoreCase)) { subtype = vt; explanation = "BSTR element subtype is identified by the type library."; return "BStr"; }
        if (vt.Equals("VT_VARIANT", StringComparison.OrdinalIgnoreCase)) { subtype = vt; explanation = "VARIANT element subtype is identified by the type library."; return "Variant"; }
        if (vt.Equals("VT_DISPATCH", StringComparison.OrdinalIgnoreCase)) { subtype = vt; explanation = "IDispatch element subtype is identified; generated interface type is not implied."; return "Dispatch"; }
        if (vt.Equals("VT_UNKNOWN", StringComparison.OrdinalIgnoreCase)) { subtype = vt; explanation = "IUnknown element subtype is identified; generated interface type is not implied."; return "Interface"; }
        if (kind.Equals("UserDefined", StringComparison.OrdinalIgnoreCase))
        {
            userGuid = element.ReferencedTypeGuid;
            if (string.IsNullOrWhiteSpace(element.ReferencedTypeKind))
            { explanation = "User-defined SAFEARRAY element lacks a declared TYPEKIND."; return "UnresolvedUserDefined"; }
            if (element.ReferencedTypeKind.Equals("TKIND_ENUM", StringComparison.OrdinalIgnoreCase))
            { explanation = "Enum SAFEARRAY element resolved by type identity; emitted subtype requires the generated enum type."; return "UserDefinedEnum"; }
            if (element.ReferencedTypeKind.Equals("TKIND_RECORD", StringComparison.OrdinalIgnoreCase) || element.ReferencedTypeKind.Equals("TKIND_UNION", StringComparison.OrdinalIgnoreCase))
            { explanation = "Record/union SAFEARRAY element resolved by type identity; CLR user-defined subtype requires verified generated layout."; return "UserDefinedRecord"; }
            if (element.ReferencedTypeKind.Equals("TKIND_INTERFACE", StringComparison.OrdinalIgnoreCase) || element.ReferencedTypeKind.Equals("TKIND_DISPATCH", StringComparison.OrdinalIgnoreCase))
            { explanation = "Interface SAFEARRAY element resolved by type identity; generated COM interface and ownership policy are required."; return "UserDefinedInterface"; }
            explanation = "User-defined SAFEARRAY element TYPEKIND is not supported by the current marshaling planner.";
            return "Unsupported";
        }
        if (kind.Equals("Scalar", StringComparison.OrdinalIgnoreCase) && IsSupportedScalar(vt))
        { subtype = vt; explanation = "Primitive SAFEARRAY element subtype is identified by the type library."; return "Scalar"; }
        explanation = $"SAFEARRAY element descriptor '{kind}/{vt}' is not mapped by the conservative marshaling planner.";
        return "Unsupported";
    }

    private static ComTypeDescriptorEvidence? FindUserDefined(ComTypeDescriptorEvidence? descriptor, int depth = 0)
    {
        if (descriptor is null || depth > 32) return null;
        if (descriptor.Kind.Equals("UserDefined", StringComparison.OrdinalIgnoreCase)) return descriptor;
        return FindUserDefined(descriptor.AliasTarget ?? descriptor.ElementType, depth + 1);
    }

    private static bool IsSupportedScalar(string vt) => vt.ToUpperInvariant() is
        "VT_I1" or "VT_UI1" or "VT_I2" or "VT_UI2" or "VT_I4" or "VT_UI4" or
        "VT_INT" or "VT_UINT" or "VT_I8" or "VT_UI8" or "VT_R4" or "VT_R8" or
        "VT_BOOL" or "VT_DATE" or "VT_CY" or "VT_DECIMAL" or "VT_ERROR";
}

public sealed record ComSafeArrayMarshalingPlan(string Location, string Classification, string? SafeArraySubType,
    Guid? UserDefinedTypeGuid, bool HasElementDescriptor, string Explanation,
    string? UserDefinedTypeName = null, string? UserDefinedTypeKind = null);
public sealed record ComSafeArrayMarshalingResolution(string SchemaVersion,
    IReadOnlyList<ComSafeArrayMarshalingPlan> Plans, IReadOnlyList<DiscoveryDiagnostic> Diagnostics);
