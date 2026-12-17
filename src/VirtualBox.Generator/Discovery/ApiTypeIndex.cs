using System.Collections.ObjectModel;

namespace VirtualBox.Generator.Discovery;

/// <summary>A declaration indexed from a VirtualBox XIDL manifest.</summary>
public sealed record ApiTypeSymbol(string Name, string Kind, string? Uuid, object Declaration);

/// <summary>A type use discovered in an interface, method, or structure declaration.</summary>
public sealed record ApiTypeReference(
    string Owner, string Member, string TypeName, string SourceKind, ApiTypeSymbol? ResolvedType);

/// <summary>
/// Deterministic, version-stamped name and UUID index for XIDL declarations.
/// This is discovery evidence only; it does not assert that a declaration has a valid COM ABI.
/// </summary>
public sealed record ApiTypeIndex(
    string SchemaVersion,
    string VirtualBoxVersion,
    IReadOnlyDictionary<string, ApiTypeSymbol> ByName,
    IReadOnlyDictionary<string, ApiTypeSymbol> ByUuid,
    IReadOnlyList<ApiTypeReference> References,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics)
{
    private static readonly HashSet<string> BuiltInTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "wstring", "string", "boolean", "bool", "octet", "byte", "char",
        "short", "unsigned short", "long", "unsigned long", "long long",
        "unsigned long long", "long double", "float", "double", "uuid",
        "resultcode", "result", "any", "HRESULT", "SAFEARRAY", "IUnknown", "IDispatch",
        "void", "unsigned char", "unsigned", "int", "unsigned int"
    };

    public static ApiTypeIndex Build(ApiManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        var diagnostics = new List<DiscoveryDiagnostic>();
        var byName = new Dictionary<string, ApiTypeSymbol>(StringComparer.Ordinal);
        var byUuid = new Dictionary<string, ApiTypeSymbol>(StringComparer.OrdinalIgnoreCase);

        void Add(string name, string kind, string? uuid, object declaration)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                diagnostics.Add(new("XIDL100", "Warning", $"A {kind} declaration has no name."));
                return;
            }

            var symbol = new ApiTypeSymbol(name, kind, uuid, declaration);
            if (!byName.TryAdd(name, symbol))
                diagnostics.Add(new("XIDL101", "Error", $"Duplicate XIDL declaration name '{name}' ({kind})."));

            if (string.IsNullOrWhiteSpace(uuid))
                return;

            if (!Guid.TryParse(uuid, out var parsed))
            {
                diagnostics.Add(new("XIDL102", "Warning", $"Declaration '{name}' has malformed UUID '{uuid}'."));
                return;
            }

            var canonical = parsed.ToString("D");
            if (!byUuid.TryAdd(canonical, symbol))
                diagnostics.Add(new("XIDL103", "Error", $"UUID '{canonical}' is assigned to more than one declaration."));
        }

        foreach (var item in manifest.Interfaces.OrderBy(x => x.Name, StringComparer.Ordinal))
            Add(item.Name, "interface", item.Uuid, item);
        foreach (var item in manifest.Enums.OrderBy(x => x.Name, StringComparer.Ordinal))
            Add(item.Name, "enum", GetUuid(item.Metadata), item);
        foreach (var item in manifest.Structs.OrderBy(x => x.Name, StringComparer.Ordinal))
            Add(item.Name, "struct", GetUuid(item.Metadata), item);

        // XIDL typedefs are represented in the loss-minimizing source tree. Index them
        // alongside named declarations so uses can be resolved without discarding aliases.
        var aliases = new List<ApiNode>();
        void CollectAliases(ApiNode node)
        {
            if (node.Name.Equals("typedef", StringComparison.OrdinalIgnoreCase))
                aliases.Add(node);
            foreach (var child in node.Children)
                CollectAliases(child);
        }
        CollectAliases(manifest.Source);
        foreach (var alias in aliases.OrderBy(x => GetAttribute(x, "name"), StringComparer.Ordinal))
            Add(GetAttribute(alias, "name") ?? string.Empty, "typedef", null, alias);

        var references = new List<ApiTypeReference>();
        void Reference(string owner, string member, string? type, string sourceKind)
        {
            if (string.IsNullOrWhiteSpace(type))
                return;

            var normalized = type.Trim();
            var resolved = byName.TryGetValue(normalized, out var symbol) ? symbol : null;
            references.Add(new(owner, member, normalized, sourceKind, resolved));

            if (resolved is null && !BuiltInTypes.Contains(normalized) &&
                !normalized.StartsWith("$", StringComparison.Ordinal))
                diagnostics.Add(new("XIDL104", "Warning",
                    $"Unresolved XIDL type '{normalized}' used by '{owner}.{member}'."));
        }

        var aliasTargets = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var alias in aliases)
        {
            var name = GetAttribute(alias, "name");
            var target = GetAttribute(alias, "type");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(target))
            {
                diagnostics.Add(new("XIDL106", "Warning", "A typedef declaration is missing its name or target type."));
                continue;
            }
            aliasTargets.TryAdd(name, target.Trim());
            Reference(name, "typedef", target, "typedef-target");
        }

        var aliasVisitState = new Dictionary<string, byte>(StringComparer.Ordinal);
        void VisitAlias(string name, List<string> path)
        {
            if (aliasVisitState.TryGetValue(name, out var state))
            {
                if (state == 1)
                {
                    var start = path.IndexOf(name);
                    var cycle = path.Skip(Math.Max(start, 0)).Append(name);
                    diagnostics.Add(new("XIDL107", "Error", $"XIDL typedef cycle detected: {string.Join(" -> ", cycle)}."));
                }
                return;
            }
            aliasVisitState[name] = 1;
            path.Add(name);
            if (aliasTargets.TryGetValue(name, out var target) && aliasTargets.ContainsKey(target))
                VisitAlias(target, path);
            path.RemoveAt(path.Count - 1);
            aliasVisitState[name] = 2;
        }
        foreach (var name in aliasTargets.Keys.OrderBy(x => x, StringComparer.Ordinal))
            VisitAlias(name, new List<string>());

        var interfaces = manifest.Interfaces.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray();
        foreach (var item in interfaces)
        {
            if (!string.IsNullOrWhiteSpace(item.Extends) &&
                !string.Equals(item.Extends, "$unknown", StringComparison.Ordinal))
                Reference(item.Name, "extends", item.Extends, "inheritance");

            foreach (var attribute in item.Attributes.OrderBy(x => x.Name, StringComparer.Ordinal))
                Reference(item.Name, attribute.Name, attribute.Type, "attribute");

            foreach (var method in item.Methods.OrderBy(x => x.Name, StringComparer.Ordinal))
            {
                Reference(item.Name, method.Name + ".return", method.ReturnType, "return");
                foreach (var parameter in method.Parameters.OrderBy(x => x.Name, StringComparer.Ordinal))
                    Reference(item.Name, method.Name + "." + parameter.Name, parameter.Type, "parameter");
            }
        }

        foreach (var item in manifest.Structs.OrderBy(x => x.Name, StringComparer.Ordinal))
            foreach (var field in item.Fields.OrderBy(x => x.Name, StringComparer.Ordinal))
                Reference(item.Name, field.Name, field.Type, "field");

        // Duplicate names are already reported above. Keep the first declaration for graph
        // traversal so malformed input produces diagnostics rather than an index-construction exception.
        var interfaceByName = interfaces
            .GroupBy(x => x.Name, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
        var visitState = new Dictionary<string, byte>(StringComparer.Ordinal);
        var reportedCycles = new HashSet<string>(StringComparer.Ordinal);
        void Visit(string name, List<string> path)
        {
            if (visitState.TryGetValue(name, out var state))
            {
                if (state == 1)
                {
                    var start = path.IndexOf(name);
                    var cycle = path.Skip(start).Append(name).ToArray();
                    var key = string.Join(" -> ", cycle);
                    if (reportedCycles.Add(key))
                        diagnostics.Add(new("XIDL105", "Error",
                            $"XIDL interface inheritance cycle detected: {key}."));
                }
                return;
            }

            visitState[name] = 1;
            path.Add(name);
            var parent = interfaceByName[name].Extends;
            if (!string.IsNullOrWhiteSpace(parent) &&
                !string.Equals(parent, "$unknown", StringComparison.Ordinal) &&
                interfaceByName.ContainsKey(parent))
                Visit(parent, path);
            path.RemoveAt(path.Count - 1);
            visitState[name] = 2;
        }

        foreach (var item in interfaceByName.Keys.OrderBy(x => x, StringComparer.Ordinal))
            Visit(item, new List<string>());

        return new(
            manifest.SchemaVersion,
            manifest.VirtualBoxVersion,
            new ReadOnlyDictionary<string, ApiTypeSymbol>(byName),
            new ReadOnlyDictionary<string, ApiTypeSymbol>(byUuid),
            references.AsReadOnly(),
            diagnostics.AsReadOnly());
    }

    private static string? GetUuid(IReadOnlyDictionary<string, string>? metadata) =>
        metadata is not null && metadata.TryGetValue("uuid", out var uuid) ? uuid : null;

    private static string? GetAttribute(ApiNode node, string name) =>
        node.Attributes.FirstOrDefault(x => x.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;
}
