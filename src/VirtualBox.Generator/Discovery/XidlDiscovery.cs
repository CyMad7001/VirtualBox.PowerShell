using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace VirtualBox.Generator.Discovery;

/// <summary>Discovers VirtualBox API declarations while retaining the source XML tree.</summary>
public static class XidlDiscovery
{
    private static readonly string[] KnownTopLevelDeclarations = ["interface", "enum", "struct", "const", "typedef"];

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
        var interfaces = semanticDeclarations.Where(e => Is(e, "interface")).Select(ParseInterface).ToArray();
        var enums = semanticDeclarations.Where(e => Is(e, "enum")).Select(ParseEnum).ToArray();
        var structs = semanticDeclarations.Where(e => Is(e, "struct")).Select(ParseStruct).ToArray();
        var constants = semanticDeclarations.Where(e => Is(e, "const") && !IsInside(e, "enum")).Select(ParseConstant).ToArray();
        var typedefs = semanticDeclarations.Where(e => Is(e, "typedef")).Select(ParseTypedef).ToArray();
        var diagnostics = new List<DiscoveryDiagnostic>();

        if (interfaces.Length == 0)
            diagnostics.Add(new("XIDL001", "Warning", "No interface declarations were found. Confirm that the input is the VirtualBox Main API XIDL file."));
        foreach (var declaration in semanticDeclarations.Where(e => KnownTopLevelDeclarations.Contains(e.Name.LocalName, StringComparer.OrdinalIgnoreCase)))
            if (string.IsNullOrWhiteSpace(Attr(declaration, "name")))
                diagnostics.Add(new("XIDL002", "Warning", $"A {declaration.Name.LocalName} declaration has no name.", Location(declaration)));

        var bytes = File.ReadAllBytes(fullPath);
        return new ApiManifest("1.5", Path.GetFileName(fullPath), Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
            version, DateTimeOffset.UtcNow, source, interfaces, enums, structs, constants, diagnostics)
        {
            Typedefs = typedefs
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

    private static ApiInterface ParseInterface(XElement e)
    {
        var attributes = e.Elements().Where(x => Is(x, "attribute")).Select(x => new ApiAttribute(
            Attr(x, "name") ?? "", Attr(x, "type") ?? "", Attr(x, "getter"), Attr(x, "setter"), Description(x), Metadata(x))).ToArray();
        var methods = e.Elements().Where(x => Is(x, "method")).Select(ParseMethod).ToArray();
        var attributeIndex = 0;
        var methodIndex = 0;
        var memberOrder = e.Elements()
            .Where(x => Is(x, "attribute") || Is(x, "method"))
            .Select(x => Is(x, "attribute")
                ? new ApiMemberOrder("attribute", attributeIndex++, Attr(x, "name") ?? "")
                : new ApiMemberOrder("method", methodIndex++, Attr(x, "name") ?? ""))
            .ToArray();
        return new ApiInterface(Attr(e, "name") ?? "", Attr(e, "uuid"), Attr(e, "extends"), Description(e),
            attributes, methods, Metadata(e))
        {
            MemberOrder = memberOrder
        };
    }

    private static ApiMethod ParseMethod(XElement e)
    {
        var parameters = e.Elements().Where(x => Is(x, "param") || Is(x, "parameter"))
            .Select(x => new ApiParameter(Attr(x, "name") ?? "", Attr(x, "type") ?? "",
                Attr(x, "dir"), Attr(x, "nullable"), Metadata(x), Description(x))).ToArray();

        // VirtualBox XIDL models the logical return value as a param with dir="return".
        var returnType = Attr(e, "return") ?? Attr(e, "type") ??
            parameters.FirstOrDefault(p => string.Equals(p.Direction, "return", StringComparison.OrdinalIgnoreCase))?.Type;

        return new ApiMethod(Attr(e, "name") ?? "", returnType, Description(e), parameters, Metadata(e));
    }

    private static ApiEnum ParseEnum(XElement e) => new(Attr(e, "name") ?? "",
        e.Elements().Where(x => Is(x, "const") || Is(x, "enumvalue") || Is(x, "value"))
            .Select(x => new ApiEnumValue(Attr(x, "name") ?? "", Attr(x, "value"), Description(x), Metadata(x))).ToArray(), Metadata(e), Description(e));

    private static ApiStruct ParseStruct(XElement e) => new(Attr(e, "name") ?? "",
        e.Elements().Where(x => Is(x, "field") || Is(x, "member"))
            .Select(x => new ApiField(Attr(x, "name") ?? "", Attr(x, "type") ?? "", Metadata(x), Description(x))).ToArray(), Metadata(e), Description(e));

    private static ApiConstant ParseConstant(XElement e) => new(Attr(e, "name") ?? "", Attr(e, "type") ?? "", Attr(e, "value"), Metadata(e), Description(e));

    private static ApiTypedef ParseTypedef(XElement e) => new(Attr(e, "name") ?? "", Attr(e, "type"), Metadata(e), Description(e));

    // Keep UUIDs and all version-specific attributes in metadata for declarations
    // whose public model does not yet expose a dedicated identity property.
    private static IReadOnlyDictionary<string, string> Metadata(XElement e) => e.Attributes()
        .Where(a => !a.IsNamespaceDeclaration &&
            (a.Name.Namespace != XNamespace.None || !new[] { "name", "type", "extends", "getter", "setter", "return", "dir", "nullable", "value" }
                .Contains(a.Name.LocalName, StringComparer.OrdinalIgnoreCase)))
        .ToDictionary(AttributeKey, a => a.Value, StringComparer.Ordinal);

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
