using System.Security.Cryptography;
using System.Xml;
using System.Xml.Linq;

namespace VirtualBox.Generator.Discovery;

/// <summary>Reads public declarations from a VirtualBox XIDL input.</summary>
public static class XidlDiscovery
{
    public static ApiManifest Discover(string path, string version)
    {
        var fullPath = Path.GetFullPath(path);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null, IgnoreComments = true, IgnoreWhitespace = true };
        XDocument document;
        using (var reader = XmlReader.Create(fullPath, settings)) document = XDocument.Load(reader, LoadOptions.None);
        var root = document.Root ?? throw new InvalidDataException("XIDL document has no root element.");
        var interfaces = Elements(root, "interface").Select(ParseInterface).ToArray();
        var enums = Elements(root, "enum").Select(ParseEnum).ToArray();
        var structs = Elements(root, "struct").Select(ParseStruct).ToArray();
        var constants = Elements(root, "const").Select(ParseConstant).ToArray();
        var bytes = File.ReadAllBytes(fullPath);
        return new ApiManifest("1.0", Path.GetFileName(fullPath), Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), version, DateTimeOffset.UtcNow, interfaces, enums, structs, constants);
    }

    private static IEnumerable<XElement> Elements(XElement root, string name) => root.Descendants().Where(e => Is(e, name));
    private static ApiInterface ParseInterface(XElement e)
    {
        var attributes = e.Elements().Where(x => Is(x, "attribute")).Select(x => new ApiAttribute(Attr(x, "name") ?? "", Attr(x, "type") ?? "", Attr(x, "getter"), Attr(x, "setter"), Attr(x, "doc"))).ToArray();
        var methods = e.Elements().Where(x => Is(x, "method")).Select(ParseMethod).ToArray();
        return new ApiInterface(Attr(e, "name") ?? "", Attr(e, "uuid"), Attr(e, "extends"), Attr(e, "doc") ?? ChildText(e, "desc"), attributes, methods);
    }
    private static ApiMethod ParseMethod(XElement e)
    {
        var parameters = e.Elements().Where(x => Is(x, "param") || Is(x, "parameter")).Select(x => new ApiParameter(Attr(x, "name") ?? "", Attr(x, "type") ?? "", Attr(x, "dir"), Attr(x, "nullable"))).ToArray();
        return new ApiMethod(Attr(e, "name") ?? "", Attr(e, "return") ?? Attr(e, "type"), Attr(e, "doc") ?? ChildText(e, "desc"), parameters);
    }
    private static ApiEnum ParseEnum(XElement e) => new(Attr(e, "name") ?? "", e.Elements().Where(x => Is(x, "const") || Is(x, "enumvalue") || Is(x, "value")).Select(x => new ApiEnumValue(Attr(x, "name") ?? "", Attr(x, "value"), Attr(x, "doc"))).ToArray());
    private static ApiStruct ParseStruct(XElement e) => new(Attr(e, "name") ?? "", e.Elements().Where(x => Is(x, "field") || Is(x, "member")).Select(x => new ApiField(Attr(x, "name") ?? "", Attr(x, "type") ?? "")).ToArray());
    private static ApiConstant ParseConstant(XElement e) => new(Attr(e, "name") ?? "", Attr(e, "type") ?? "", Attr(e, "value"));
    private static bool Is(XElement e, string name) => e.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase);
    private static string? Attr(XElement e, string name) => e.Attributes().FirstOrDefault(a => a.Name.LocalName.Equals(name, StringComparison.OrdinalIgnoreCase))?.Value;
    private static string? ChildText(XElement e, string name) => e.Elements().FirstOrDefault(x => Is(x, name))?.Value.Trim();
}
