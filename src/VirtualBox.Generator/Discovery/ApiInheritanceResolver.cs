namespace VirtualBox.Generator.Discovery;

/// <summary>
/// Resolves XIDL interface inheritance without modifying the source manifest.
/// Inherited members are included in effective member lists; declarations on a
/// derived interface replace same-named base declarations.
/// </summary>
public static class ApiInheritanceResolver
{
    private static readonly HashSet<string> ExternalRootInterfaces =
        new(StringComparer.OrdinalIgnoreCase) { "IUnknown", "IDispatch" };

    public static ApiInheritanceResolution Resolve(ApiManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);

        var interfaces = manifest.Interfaces.ToDictionary(
            item => item.Name, StringComparer.OrdinalIgnoreCase);
        var resolved = new Dictionary<string, ResolvedApiInterface>(
            StringComparer.OrdinalIgnoreCase);
        var diagnostics = new List<DiscoveryDiagnostic>();
        var visiting = new List<string>();

        ResolvedApiInterface Visit(ApiInterface current)
        {
            if (resolved.TryGetValue(current.Name, out var cached))
                return cached;

            var cycleIndex = visiting.FindIndex(
                name => name.Equals(current.Name, StringComparison.OrdinalIgnoreCase));

            if (cycleIndex >= 0)
            {
                var cycle = visiting.Skip(cycleIndex).Append(current.Name).ToArray();
                diagnostics.Add(new DiscoveryDiagnostic(
                    "XIDL101", "Error",
                    $"Interface inheritance cycle detected: {string.Join(" -> ", cycle)}.",
                    current.Name));

                return DeclaredOnly(current);
            }

            visiting.Add(current.Name);

            var chain = new List<string>();
            var attributes = new Dictionary<string, ApiAttribute>(
                StringComparer.OrdinalIgnoreCase);
            var methods = new Dictionary<string, ApiMethod>(
                StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrWhiteSpace(current.Extends))
            {
                if (interfaces.TryGetValue(current.Extends, out var baseInterface))
                {
                    var inherited = Visit(baseInterface);
                    chain.AddRange(inherited.InheritanceChain);
                    chain.Add(baseInterface.Name);

                    foreach (var attribute in inherited.Attributes)
                        attributes[attribute.Name] = attribute;

                    foreach (var method in inherited.Methods)
                        methods[method.Name] = method;
                }
                else if (!ExternalRootInterfaces.Contains(current.Extends))
                {
                    diagnostics.Add(new DiscoveryDiagnostic(
                        "XIDL102", "Warning",
                        $"Base interface '{current.Extends}' referenced by '{current.Name}' was not declared in this manifest.",
                        current.Name));
                }
            }

            foreach (var attribute in current.Attributes)
                attributes[attribute.Name] = attribute;

            foreach (var method in current.Methods)
                methods[method.Name] = method;

            visiting.RemoveAt(visiting.Count - 1);

            var result = new ResolvedApiInterface(
                current.Name,
                current.Uuid,
                chain,
                attributes.Values.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray(),
                methods.Values.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray());

            resolved[current.Name] = result;
            return result;
        }

        foreach (var item in manifest.Interfaces.OrderBy(
                     item => item.Name, StringComparer.Ordinal))
            Visit(item);

        return new ApiInheritanceResolution(
            manifest.VirtualBoxVersion,
            manifest.SourceSha256,
            manifest.Interfaces.OrderBy(x => x.Name, StringComparer.Ordinal)
                .Select(item => resolved[item.Name]).ToArray(),
            diagnostics.OrderBy(x => x.Code, StringComparer.Ordinal)
                .ThenBy(x => x.Location, StringComparer.Ordinal).ToArray());
    }

    private static ResolvedApiInterface DeclaredOnly(ApiInterface item) =>
        new(item.Name, item.Uuid, Array.Empty<string>(),
            item.Attributes.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray(),
            item.Methods.OrderBy(x => x.Name, StringComparer.Ordinal).ToArray());
}

public sealed record ResolvedApiInterface(
    string Name,
    string? Uuid,
    IReadOnlyList<string> InheritanceChain,
    IReadOnlyList<ApiAttribute> Attributes,
    IReadOnlyList<ApiMethod> Methods);

public sealed record ApiInheritanceResolution(
    string VirtualBoxVersion,
    string SourceSha256,
    IReadOnlyList<ResolvedApiInterface> Interfaces,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics);
