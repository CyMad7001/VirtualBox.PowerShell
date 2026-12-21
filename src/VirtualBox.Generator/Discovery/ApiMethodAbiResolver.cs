namespace VirtualBox.Generator.Discovery;

/// <summary>
/// Converts the XIDL method model into an ABI-oriented intermediate representation.
/// XIDL dir="return" parameters are projected into ReturnParameter, not the explicit argument list.
/// </summary>
public static class ApiMethodAbiResolver
{
    public static ApiMethodAbi Resolve(ApiManifest manifest, ApiMethod method)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(method);

        var diagnostics = new List<DiscoveryDiagnostic>();
        var returnParameters = method.Parameters.Where(IsReturnParameter).ToArray();
        if (returnParameters.Length > 1)
            diagnostics.Add(new DiscoveryDiagnostic("XIDL207", "Error",
                $"Method '{method.Name}' declares {returnParameters.Length} return parameters; exactly one is supported.", method.Name));

        var returnParameter = returnParameters.FirstOrDefault();
        var returnTypeName = method.ReturnType;
        if (returnParameter is not null)
        {
            if (string.IsNullOrWhiteSpace(returnTypeName) || returnTypeName.Equals("void", StringComparison.OrdinalIgnoreCase))
                returnTypeName = returnParameter.Type;
            else if (!string.Equals(returnTypeName, returnParameter.Type, StringComparison.OrdinalIgnoreCase))
                diagnostics.Add(new DiscoveryDiagnostic("XIDL208", "Error",
                    $"Method '{method.Name}' return type '{returnTypeName}' differs from dir=return parameter type '{returnParameter.Type}'.", method.Name));
        }

        var returnType = ApiTypeResolver.Resolve(manifest, returnTypeName ?? "void");
        foreach (var diagnostic in returnType.Diagnostics) diagnostics.Add(diagnostic);
        var returnAbi = returnParameter is null ? null : ResolveParameter(manifest, returnParameter,
            ApiParameterDirection.Unspecified, diagnostics);

        var parameters = new List<ApiParameterAbi>(method.Parameters.Count - returnParameters.Length);
        foreach (var parameter in method.Parameters.Where(parameter => !IsReturnParameter(parameter)))
        {
            if (!TryParseDirection(parameter.Direction, out var direction))
            {
                diagnostics.Add(new DiscoveryDiagnostic("XIDL203", "Error",
                    "Parameter '" + parameter.Name + "' has unsupported direction '" +
                    parameter.Direction + "'.", parameter.Name));
                direction = ApiParameterDirection.Unspecified;
            }
            parameters.Add(ResolveParameter(manifest, parameter, direction, diagnostics));
        }

        return new ApiMethodAbi(method.Name, returnType.Type, parameters, diagnostics, returnAbi);
    }

    private static ApiParameterAbi ResolveParameter(ApiManifest manifest, ApiParameter parameter,
        ApiParameterDirection direction, ICollection<DiscoveryDiagnostic> diagnostics)
    {
        var resolvedType = ApiTypeResolver.Resolve(manifest, parameter.Type);
        foreach (var diagnostic in resolvedType.Diagnostics) diagnostics.Add(diagnostic);
        var nullable = ParseOptionalBoolean(parameter.Nullable, "nullable", parameter.Name, diagnostics);
        var isSafeArray = ReadMetadataBoolean(parameter.Metadata, "safearray")
            ?? ReadMetadataBoolean(parameter.Metadata, "array") ?? false;
        var pointerDepth = ReadMetadataInteger(parameter.Metadata, "pointerDepth") ??
            ReadModifierPointerDepth(parameter.Metadata) ?? 0;
        var optionalMetadata = ReadMetadataBoolean(parameter.Metadata, "optional");
        var isOptional = optionalMetadata ?? false;
        if (parameter.Metadata is not null && parameter.Metadata.TryGetValue("optional", out var optionalValue) && optionalMetadata is null)
            diagnostics.Add(new DiscoveryDiagnostic("XIDL206", "Error",
                "Parameter '" + parameter.Name + "' has invalid optional metadata value '" + optionalValue + "'.", parameter.Name));
        if (pointerDepth < 0)
        {
            diagnostics.Add(new DiscoveryDiagnostic("XIDL204", "Error",
                "Parameter '" + parameter.Name + "' has a negative pointer depth.", parameter.Name));
            pointerDepth = 0;
        }
        return new ApiParameterAbi(parameter.Name, resolvedType.Type, direction, nullable,
            isSafeArray, pointerDepth, parameter.Metadata, isOptional);
    }

    private static bool IsReturnParameter(ApiParameter parameter) =>
        string.Equals(parameter.Direction?.Trim(), "return", StringComparison.OrdinalIgnoreCase);

    private static bool TryParseDirection(string? value, out ApiParameterDirection direction)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case null:
            case "":
            case "in":
                direction = ApiParameterDirection.In;
                return true;
            case "out":
                direction = ApiParameterDirection.Out;
                return true;
            case "inout":
            case "in_out":
            case "in-out":
                direction = ApiParameterDirection.InOut;
                return true;
            default:
                direction = ApiParameterDirection.Unspecified;
                return false;
        }
    }

    private static bool? ParseOptionalBoolean(string? value, string field,
        string parameterName, ICollection<DiscoveryDiagnostic> diagnostics)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (bool.TryParse(value, out var parsed)) return parsed;
        diagnostics.Add(new DiscoveryDiagnostic("XIDL205", "Error",
            "Parameter '" + parameterName + "' has invalid " + field +
            " value '" + value + "'.", parameterName));
        return null;
    }

    private static bool? ReadMetadataBoolean(IReadOnlyDictionary<string, string>? metadata, string key)
    {
        if (metadata is null || !metadata.TryGetValue(key, out var value)) return null;
        if (bool.TryParse(value, out var parsed)) return parsed;
        return value.Equals("yes", StringComparison.OrdinalIgnoreCase) ? true
            : value.Equals("no", StringComparison.OrdinalIgnoreCase) ? false : null;
    }

    private static int? ReadModifierPointerDepth(IReadOnlyDictionary<string, string>? metadata)
    {
        if (metadata is null || !metadata.TryGetValue("mod", out var modifier)) return null;
        return modifier.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries)
            .Count(value => value.Equals("ptr", StringComparison.OrdinalIgnoreCase));
    }

    private static int? ReadMetadataInteger(IReadOnlyDictionary<string, string>? metadata, string key) =>
        metadata is not null && metadata.TryGetValue(key, out var value) &&
        int.TryParse(value, out var parsed) ? parsed : null;
}

public enum ApiParameterDirection { Unspecified, In, Out, InOut }

public sealed record ApiParameterAbi(
    string Name,
    ResolvedApiType Type,
    ApiParameterDirection Direction,
    bool? Nullable,
    bool IsSafeArray,
    int PointerDepth,
    IReadOnlyDictionary<string, string>? SourceMetadata,
    bool IsOptional = false);

public sealed record ApiMethodAbi(
    string Name,
    ResolvedApiType ReturnType,
    IReadOnlyList<ApiParameterAbi> Parameters,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics,
    ApiParameterAbi? ReturnParameter = null);
