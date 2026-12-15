using System.Text.Json;

namespace VirtualBox.Generator.Discovery;

public sealed record CoverageReport(string SchemaVersion, string ApiVersion, string ComLibraryVersion,
    int DeclaredInterfaces, int InspectedComTypes, int MatchedInterfaces, IReadOnlyList<CoverageEntry> Interfaces,
    IReadOnlyList<string> ComOnlyTypes, IReadOnlyList<string> XidlOnlyInterfaces);
public sealed record CoverageEntry(string Interface, string? Iid, bool ComTypeFound,
    int DeclaredMembers, int ComMembers, IReadOnlyList<string> MissingMembers, IReadOnlyList<string> AdditionalMembers);

public static class CoverageReportGenerator
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static CoverageReport Generate(string xidlManifestPath, string comManifestPath)
    {
        var xidl = JsonSerializer.Deserialize<ApiManifest>(File.ReadAllText(xidlManifestPath), Options)
            ?? throw new InvalidDataException("XIDL manifest is empty or invalid.");
        using var comDocument = JsonDocument.Parse(File.ReadAllText(comManifestPath));
        var root = comDocument.RootElement;
        var library = root.GetProperty("library");
        var comVersion = $"{library.GetProperty("majorVersion").GetUInt16()}.{library.GetProperty("minorVersion").GetUInt16()}";
        var comTypes = root.GetProperty("types").EnumerateArray().Select(ParseComType).ToArray();
        var byName = comTypes.GroupBy(t => NormalizeTypeName(t.Name), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var entries = new List<CoverageEntry>();

        foreach (var api in xidl.Interfaces)
        {
            var declared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var attribute in api.Attributes)
            {
                declared.Add(CanonicalMember(attribute.Name));
                if (!string.IsNullOrWhiteSpace(attribute.Getter)) declared.Add(CanonicalMember(attribute.Getter));
                if (!string.IsNullOrWhiteSpace(attribute.Setter)) declared.Add(CanonicalMember(attribute.Setter));
            }
            foreach (var method in api.Methods) declared.Add(CanonicalMember(method.Name));

            if (!byName.TryGetValue(NormalizeTypeName(api.Name), out var com))
            {
                entries.Add(new CoverageEntry(api.Name, api.Uuid, false, declared.Count, 0, declared.Order().ToArray(), []));
                continue;
            }
            var exposed = com.Members.Select(CanonicalMember).ToHashSet(StringComparer.OrdinalIgnoreCase);
            entries.Add(new CoverageEntry(api.Name, api.Uuid, true, declared.Count, exposed.Count,
                declared.Except(exposed, StringComparer.OrdinalIgnoreCase).Order().ToArray(),
                exposed.Except(declared, StringComparer.OrdinalIgnoreCase).Order().ToArray()));
        }

        var xidlNames = xidl.Interfaces.Select(i => NormalizeTypeName(i.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new CoverageReport("1.0", xidl.VirtualBoxVersion, comVersion, xidl.Interfaces.Count, comTypes.Length,
            entries.Count(e => e.ComTypeFound), entries,
            comTypes.Where(t => !xidlNames.Contains(NormalizeTypeName(t.Name))).Select(t => t.Name).Order().ToArray(),
            entries.Where(e => !e.ComTypeFound).Select(e => e.Interface).Order().ToArray());
    }

    private static ComType ParseComType(JsonElement type)
    {
        var members = new List<string>();
        foreach (var collectionName in new[] { "functions", "variables" })
            if (type.TryGetProperty(collectionName, out var collection) && collection.ValueKind == JsonValueKind.Array)
                members.AddRange(collection.EnumerateArray().Select(m => m.GetProperty("name").GetString() ?? ""));
        return new ComType(type.GetProperty("name").GetString() ?? "", members);
    }

    private static string NormalizeTypeName(string name) => name.StartsWith('I') && name.Length > 1 && char.IsUpper(name[1]) ? name[1..] : name;

    private static string CanonicalMember(string name)
    {
        var member = name.Trim();
        foreach (var prefix in new[] { "get_", "set_", "put_", "get", "set", "put" })
        {
            if (!member.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || member.Length == prefix.Length) continue;
            var suffix = member[prefix.Length..];
            if (prefix.EndsWith('_') || char.IsUpper(suffix[0])) return suffix.TrimStart('_');
        }
        return member;
    }

    private sealed record ComType(string Name, IReadOnlyList<string> Members);
}
