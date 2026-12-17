using System.Collections.ObjectModel;

namespace VirtualBox.Generator.Discovery;

/// <summary>
/// A declaration indexed from the VirtualBox XIDL manifest.
/// </summary>
public sealed record ApiTypeSymbol(
    string Name,
    string Kind,
    string? Uuid,
    object Declaration);

/// <summary>
/// A type use discovered in an interface, method, or structure declaration.
/// </summary>
public sealed record ApiTypeReference(
    string Owner,
    string Member,
    string TypeName,
    string SourceKind,
    ApiTypeSymbol? ResolvedType);

/// <summary>
/// Deterministic name and UUID index for XIDL declarations and their type uses.
/// This is a discovery aid; it does not assert that a declaration has a valid COM ABI.
/// </summary>
public sealed record ApiTypeIndex(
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
        "resultcode", "HRESULT", "SAFEARRAY", "IUnknown", "IDispatch",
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

        var references = new List<ApiTypeReference>();

        void Reference(string owner, string member, string? type, string sourceKind)
        {
            if (string.IsNullOrWhiteSpace(type))
                return;

            var normalized = type.Trim();
            var resolved = byName.TryGetValue(normalized, out var symbol) ? symbol : null;
            references.Add(new(owner, member, normalized, sourceKind, resolved));

            if (resolved is null && !BuiltInTypes.Contains(normalized) && !normalized.StartsWith("$", StringComparison.Ordinal))
                diagnostics.Add(new("XIDL104", "Warning", $"Unresolved XIDL type '{normalized}' used by '{owner}.{member}'."));
        }

        foreach (var item in manifest.Interfaces.OrderBy(x => x.Name, StringComparer.Ordinal))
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

        return new(
            new ReadOnlyDictionary<string, ApiTypeSymbol>(byName),
            new ReadOnlyDictionary<string, ApiTypeSymbol>(byUuid),
            references.AsReadOnly(),
            diagnostics.AsReadOnly());
    }

    private static string? GetUuid(IReadOnlyDictionary<string, string>? metadata) =>
        metadata is not null && metadata.TryGetValue("uuid", out var uuid) ? uuid : null;
}
