using System.Text.Json;
using System.Text.Json.Serialization;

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
        var byName = comTypes.ToDictionary(t => Normalize(t.Name), StringComparer.OrdinalIgnoreCase);
        var entries = new List<CoverageEntry>();

        foreach (var api in xidl.Interfaces)
        {
            var declared = api.Attributes.Select(a => a.Name).Concat(api.Methods.Select(m => m.Name))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!byName.TryGetValue(Normalize(api.Name), out var com))
            {
                entries.Add(new CoverageEntry(api.Name, api.Uuid, false, declared.Count, 0, declared.Order().ToArray(), []));
                continue;
            }
            var exposed = com.Members.ToHashSet(StringComparer.OrdinalIgnoreCase);
            entries.Add(new CoverageEntry(api.Name, api.Uuid, true, declared.Count, exposed.Count,
                declared.Except(exposed, StringComparer.OrdinalIgnoreCase).Order().ToArray(),
                exposed.Except(declared, StringComparer.OrdinalIgnoreCase).Order().ToArray()));
        }

        var xidlNames = xidl.Interfaces.Select(i => Normalize(i.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new CoverageReport("1.0", xidl.VirtualBoxVersion, comVersion, xidl.Interfaces.Count, comTypes.Length,
            entries.Count(e => e.ComTypeFound), entries,
            comTypes.Where(t => !xidlNames.Contains(Normalize(t.Name))).Select(t => t.Name).Order().ToArray(),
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

    private static string Normalize(string name) => name.StartsWith('I') && name.Length > 1 && char.IsUpper(name[1]) ? name[1..] : name;
    private sealed record ComType(string Name, IReadOnlyList<string> Members);
}
