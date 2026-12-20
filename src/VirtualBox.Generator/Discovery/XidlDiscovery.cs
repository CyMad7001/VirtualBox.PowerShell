using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace VirtualBox.Generator.Discovery;

/// <summary>Discovers VirtualBox API declarations while retaining the source XML tree.</summary>
public static class XidlDiscovery
{
    private static readonly string[] KnownTopLevelDeclarations = ["library", "interface", "enum", "struct", "const", "typedef", "class"];

    public static ApiManifest Discover(string path, string version)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath)) throw new FileNotFoundException("XIDL source file was not found.", fullPath);

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Ignore,
            XmlResolver = null,
            IgnoreComments = false,
            IgnoreWhitespace = false,
            MaxCharactersInDocument = 128L * 1024 * 1024
        };
        XDocument document;
        using (var reader = XmlReader.Create(fullPath, settings))
            document = XDocument.Load(reader, LoadOptions.SetLineInfo);

        var root = document.Root ?? throw new InvalidDataException("XIDL document has no root element.");
        var source = ParseNode(root);
        var declarations = root.DescendantsAndSelf().ToArray();
        var semanticDeclarations = declarations.Where(e => !IsInDocumentation(e)).ToArray();
        // An <interface> nested inside <class> is a coclass/default-interface reference,
        // not a second declaration of the referenced API interface.
        var interfaces = semanticDeclarations.Where(e => Is(e, "interface") && !IsInside(e, "class"))
            .Select(ParseInterface).ToArray();
        var enums = semanticDeclarations.Where(e => Is(e, "enum")).Select(ParseEnum).ToArray();
        var structs = semanticDeclarations.Where(e => Is(e, "struct")).Select(ParseStruct).ToArray();
        var constants = semanticDeclarations.Where(e => Is(e, "const") && !IsInside(e, "enum")).Select(ParseConstant).ToArray();
        var typedefs = semanticDeclarations.Where(e => Is(e, "typedef")).Select(ParseTypedef).ToArray();
        var libraryElement = root.Elements().FirstOrDefault(e => Is(e, "library"));
        var library = libraryElement is null ? null : ParseLibrary(libraryElement);
        var coclasses = semanticDeclarations.Where(e => Is(e, "class")).Select(ParseCoclass).ToArray();
        var diagnostics = new List<DiscoveryDiagnostic>();

        if (interfaces.Length == 0)
            diagnostics.Add(new("XIDL001", "Warning", "No interface declarations were found. Confirm that the input is the VirtualBox Main API XIDL file."));
        foreach (var declaration in semanticDeclarations.Where(e => KnownTopLevelDeclarations.Any(name => Is(e, name))))
            if (string.IsNullOrWhiteSpace(Attr(declaration, "name")))
                diagnostics.Add(new("XIDL002", "Warning", $"A {declaration.Name.LocalName} declaration has no name.", Location(declaration)));

        var bytes = File.ReadAllBytes(fullPath);
        return new ApiManifest("1.6", Path.GetFileName(fullPath), Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            version, DateTimeOffset.UtcNow, source, interfaces, enums, structs, constants, diagnostics)
        {
            Typedefs = typedefs,
            Library = library,
            Coclasses = coclasses
        };
    }

    private static ApiNode ParseNode(XElement element)
    {
        var attributes = element.Attributes().Where(a => !a.IsNamespaceDeclaration)
            .ToDictionary(AttributeKey, a => a.Value, StringComparer.Ordinal);
        var namespaceDeclarations = element.Attributes().Where(a => a.IsNamespaceDeclaration)
            .ToDictionary(a => a.Name.LocalName == "xmlns" ? string.Empty : a.Name.LocalName,
                a => a.Value, StringComparer.Ordinal);
        var children = element.Elements().Select(ParseNode).ToArray();
        var text = string.Concat(element.Nodes().OfType<XText>().Select(t => t.Value));
        return new ApiNode(element.Name.LocalName, attributes, string.IsNullOrWhiteSpace(text) ? null : text.Trim(), children)
        {
            NamespaceUri = element.Name.NamespaceName,
            Prefix = element.GetPrefixOfNamespace(element.Name.Namespace),
            NamespaceDeclarations = namespaceDeclarations
        };
    }

    private static ApiLibrary ParseLibrary(XElement e) => new(
        Attr(e, "name") ?? "", Attr(e, "uuid"), Attr(e, "version"), Metadata(e, ConditionalTarget(e)), Description(e));

    private static ApiCoclass ParseCoclass(XElement e)
    {
        var application = e.Ancestors().FirstOrDefault(a => Is(a, "application"));
        var module = e.Ancestors().FirstOrDefault(a => Is(a, "module"));
        var interfaces = e.Elements().Where(x => Is(x, "interface"))
            .Select(x => new ApiCoclassInterface(Attr(x, "name") ?? "",
                string.Equals(Attr(x, "default"), "yes", StringComparison.OrdinalIgnoreCase), Metadata(x, ConditionalTarget(x))))
            .ToArray();
        return new ApiCoclass(Attr(e, "name") ?? "", Attr(e, "uuid"), Attr(e, "namespace"),
            application is null ? null : Attr(application, "name"), application is null ? null : Attr(application, "uuid"),
            module is null ? null : Attr(module, "name"), module is null ? null : Attr(module, "context"),
            interfaces, Metadata(e, ConditionalTarget(e)), Description(e));
    }

    private static ApiInterface ParseInterface(XElement e)
    {
        var members = EnumerateInterfaceMembers(e, ConditionalTarget(e)).ToArray();
        var attributes = members.Where(x => Is(x.Element, "attribute")).Select(x => new ApiAttribute(
            Attr(x.Element, "name") ?? "", Attr(x.Element, "type") ?? "", Attr(x.Element, "getter"), Attr(x.Element, "setter"),
            Description(x.Element), Metadata(x.Element, x.ConditionalTarget))).ToArray();
        var methods = members.Where(x => Is(x.Element, "method")).Select(x => ParseMethod(x.Element, x.ConditionalTarget)).ToArray();
        var attributeIndex = 0;
        var methodIndex = 0;
        var memberOrder = members.Select(x => Is(x.Element, "attribute")
            ? new ApiMemberOrder("attribute", attributeIndex++, Attr(x.Element, "name") ?? "")
            : new ApiMemberOrder("method", methodIndex++, Attr(x.Element, "name") ?? ""))
            .ToArray();
        return new ApiInterface(Attr(e, "name") ?? "", Attr(e, "uuid"), Attr(e, "extends"), Description(e),
            attributes, methods, Metadata(e, ConditionalTarget(e)))
        {
            MemberOrder = memberOrder
        };
    }

    private static IEnumerable<(XElement Element, string? ConditionalTarget)> EnumerateInterfaceMembers(
        XElement parent, string? conditionalTarget = null)
    {
        foreach (var child in parent.Elements())
        {
            if (Is(child, "attribute") || Is(child, "method"))
            {
                yield return (child, conditionalTarget);
            }
            else if (Is(child, "if"))
            {
                var target = Attr(child, "target");
                var nestedTarget = string.IsNullOrWhiteSpace(target)
                    ? conditionalTarget
                    : string.IsNullOrWhiteSpace(conditionalTarget) ? target : conditionalTarget + "/" + target;
                foreach (var member in EnumerateInterfaceMembers(child, nestedTarget))
                    yield return member;
            }
        }
    }

    private static ApiMethod ParseMethod(XElement e, string? conditionalTarget = null)
    {
        var parameters = e.Elements().Where(x => Is(x, "param") || Is(x, "parameter"))
            .Select(x => new ApiParameter(Attr(x, "name") ?? "", Attr(x, "type") ?? "",
                Attr(x, "dir"), Attr(x, "nullable"), Metadata(x), Description(x))).ToArray();

        // VirtualBox XIDL models the logical return value as a param with dir="return".
        var returnType = Attr(e, "return") ?? Attr(e, "type") ??
            parameters.FirstOrDefault(p => string.Equals(p.Direction, "return", StringComparison.OrdinalIgnoreCase))?.Type;

        return new ApiMethod(Attr(e, "name") ?? "", returnType, Description(e), parameters, Metadata(e, conditionalTarget));
    }

    private static ApiEnum ParseEnum(XElement e) => new(Attr(e, "name") ?? "",
        e.Elements().Where(x => Is(x, "const") || Is(x, "enumvalue") || Is(x, "value"))
            .Select(x => new ApiEnumValue(Attr(x, "name") ?? "", Attr(x, "value"), Description(x), Metadata(x, ConditionalTarget(x)))).ToArray(), Metadata(e, ConditionalTarget(e)), Description(e));

    private static ApiStruct ParseStruct(XElement e) => new(Attr(e, "name") ?? "",
        e.Elements().Where(x => Is(x, "field") || Is(x, "member"))
            .Select(x => new ApiField(Attr(x, "name") ?? "", Attr(x, "type") ?? "", Metadata(x, ConditionalTarget(x)), Description(x))).ToArray(), Metadata(e, ConditionalTarget(e)), Description(e));

    private static ApiConstant ParseConstant(XElement e) => new(Attr(e, "name") ?? "", Attr(e, "type") ?? "", Attr(e, "value"), Metadata(e, ConditionalTarget(e)), Description(e));

    private static ApiTypedef ParseTypedef(XElement e) => new(Attr(e, "name") ?? "", Attr(e, "type"), Metadata(e, ConditionalTarget(e)), Description(e));

    private static string? ConditionalTarget(XElement e)
    {
        var targets = e.Ancestors().Where(ancestor => Is(ancestor, "if"))
            .Select(ancestor => Attr(ancestor, "target"))
            .Where(target => !string.IsNullOrWhiteSpace(target))
            .Reverse().ToArray();
        return targets.Length == 0 ? null : string.Join("/", targets);
    }

    // Keep UUIDs and all version-specific attributes in metadata for declarations
    // whose public model does not yet expose a dedicated identity property.
    private static IReadOnlyDictionary<string, string> Metadata(XElement e, string? conditionalTarget = null)
    {
        var metadata = e.Attributes()
            .Where(a => !a.IsNamespaceDeclaration &&
                (a.Name.Namespace != XNamespace.None || !new[] { "name", "type", "extends", "getter", "setter", "return", "dir", "nullable", "value" }
                    .Contains(a.Name.LocalName, StringComparer.OrdinalIgnoreCase)))
            .ToDictionary(AttributeKey, a => a.Value, StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(conditionalTarget))
            metadata["xidlConditionalTarget"] = conditionalTarget;
        return metadata;
    }

    private static string AttributeKey(XAttribute attribute) => attribute.Name.Namespace == XNamespace.None
        ? attribute.Name.LocalName
        : $"{{{attribute.Name.NamespaceName}}}{attribute.Name.LocalName}";

    private static string? Description(XElement e)
    {
        var attribute = Attr(e, "doc");
        if (!string.IsNullOrWhiteSpace(attribute)) return NormalizeDescription(attribute);
        var description = e.Elements().FirstOrDefault(x => Is(x, "desc"))?.Value;
        return NormalizeDescription(description);
    }

    private static string? NormalizeDescription(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static bool IsInside(XElement e, string ancestor) => e.Ancestors().Any(a => Is(a, ancestor));

    private static bool IsInDocumentation(XElement e) => IsInside(e, "desc") || IsInside(e, "doc");
    private static string? Location(XElement e) => e is IXmlLineInfo line && line.HasLineInfo() ? $"line {line.LineNumber}" : null;
    private static bool Is(XElement e, string name) =>
        e.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase) &&
        (e.Parent is null || e.Name.Namespace == e.Parent.Name.Namespace);

    private static string? Attr(XElement e, string name) => e.Attributes()
        .FirstOrDefault(a => !a.IsNamespaceDeclaration && a.Name.Namespace == XNamespace.None &&
            a.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;
}
