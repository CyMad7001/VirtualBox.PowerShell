namespace VirtualBox.Generator.Discovery;

/// <summary>
/// Resolves XIDL names to managed types and records the COM marshaling contract.
/// This is a semantic mapping only: method-level HRESULT/retval transformation
/// and interface vtable layout are deliberately handled by later ABI stages.
/// </summary>
public static class ApiTypeResolver
{
    private static readonly IReadOnlyDictionary<string, PrimitiveType> Primitives =
        new Dictionary<string, PrimitiveType>(StringComparer.OrdinalIgnoreCase)
        {
            ["void"] = new("void", "Void", null),
            ["boolean"] = new("bool", "VariantBool", null),
            ["octet"] = new("byte", "U1", null),
            ["short"] = new("short", "I2", null),
            ["unsigned short"] = new("ushort", "UI2", null),
            ["long"] = new("int", "I4", null),
            ["unsigned long"] = new("uint", "UI4", null),
            ["long long"] = new("long", "I8", null),
            ["unsigned long long"] = new("ulong", "UI8", null),
            ["float"] = new("float", "R4", null),
            ["double"] = new("double", "R8", null),
            ["wstring"] = new("string", "BStr", null),
            ["uuid"] = new("global::System.Guid", "Struct", null),
            ["result"] = new("int", "I4", null),
            ["any"] = new("object", "Struct", null)
        };

    public static ApiTypeResolution Resolve(ApiManifest manifest, string typeName)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentException.ThrowIfNullOrWhiteSpace(typeName);

        var aliases = ReadAliases(manifest.Source);
        var interfaces = manifest.Interfaces.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
        var enums = manifest.Enums.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
        var structs = manifest.Structs.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
        var diagnostics = new List<DiscoveryDiagnostic>();
        var visited = new List<string>();

        ResolvedApiType Visit(string name)
        {
            name = Normalize(name);
            if (Primitives.TryGetValue(name, out var primitive))
                return new(name, ApiTypeKind.Primitive, primitive.ClrType, primitive.MarshalAs, null);

            if (interfaces.TryGetValue(name, out var apiInterface))
                return new(name, ApiTypeKind.Interface, EscapeIdentifier(apiInterface.Name), "Interface", apiInterface.Name);

            if (enums.TryGetValue(name, out var apiEnum))
                return new(name, ApiTypeKind.Enum, EscapeIdentifier(apiEnum.Name), "I4", apiEnum.Name);

            if (structs.TryGetValue(name, out var apiStruct))
                return new(name, ApiTypeKind.Struct, EscapeIdentifier(apiStruct.Name), "Struct", apiStruct.Name);

            if (!aliases.TryGetValue(name, out var target))
            {
                diagnostics.Add(new DiscoveryDiagnostic(
                    "XIDL201", "Warning", $"XIDL type '{name}' could not be resolved.", name));
                return new(name, ApiTypeKind.Unknown, "object", null, null);
            }

            var cycleAt = visited.FindIndex(x => x.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (cycleAt >= 0)
            {
                var cycle = visited.Skip(cycleAt).Append(name);
                diagnostics.Add(new DiscoveryDiagnostic(
                    "XIDL202", "Error", $"Typedef cycle detected: {string.Join(" -> ", cycle)}.", name));
                return new(name, ApiTypeKind.Unknown, "object", null, null);
            }

            visited.Add(name);
            var resolved = Visit(target);
            visited.RemoveAt(visited.Count - 1);
            return resolved with { OriginalName = name, AliasTarget = target };
        }

        var result = Visit(typeName);
        return new ApiTypeResolution(result, diagnostics);
    }

    private static Dictionary<string, string> ReadAliases(ApiNode source)
    {
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void VisitNode(ApiNode node)
        {
            if (node.Name.Equals("typedef", StringComparison.OrdinalIgnoreCase))
            {
                var name = GetAttribute(node, "name");
                var type = GetAttribute(node, "type");
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(type))
                    aliases[name] = type;
            }

            foreach (var child in node.Children)
                VisitNode(child);
        }

        VisitNode(source);
        return aliases;
    }

    private static string? GetAttribute(ApiNode node, string name) =>
        node.Attributes.FirstOrDefault(x => x.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    private static string Normalize(string name) =>
        string.Join(" ", name.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string EscapeIdentifier(string name) =>
        name is "event" or "params" or "object" or "string" or "base" or "interface"
            ? "@" + name : name;

    private sealed record PrimitiveType(string ClrType, string MarshalAs, string? Reserved);
}

public enum ApiTypeKind
{
    Primitive,
    Interface,
    Enum,
    Struct,
    Unknown
}

public sealed record ResolvedApiType(
    string OriginalName,
    ApiTypeKind Kind,
    string ClrType,
    string? MarshalAs,
    string? TargetName,
    string? AliasTarget = null);

public sealed record ApiTypeResolution(
    ResolvedApiType Type,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);
