namespace VirtualBox.Generator.Discovery;

/// <summary>Versioned, provenance-bearing representation of an XIDL source document.</summary>
public sealed record ApiManifest(
    string SchemaVersion,
    string SourceFile,
    string SourceSha256,
    string VirtualBoxVersion,
    DateTimeOffset GeneratedUtc,
    ApiNode Source,
    IReadOnlyList<ApiInterface> Interfaces,
    IReadOnlyList<ApiEnum> Enums,
    IReadOnlyList<ApiStruct> Structs,
    IReadOnlyList<ApiConstant> Constants,
    IReadOnlyList<DiscoveryDiagnostic> Diagnostics)
{
    /// <summary>Named XIDL aliases parsed from typedef declarations.</summary>
    public IReadOnlyList<ApiTypedef> Typedefs { get; init; } = Array.Empty<ApiTypedef>();

    /// <summary>Type-library identity and version metadata from the root library declaration.</summary>
    public ApiLibrary? Library { get; init; }

    /// <summary>COM coclass registrations and their default/interface bindings.</summary>
    public IReadOnlyList<ApiCoclass> Coclasses { get; init; } = Array.Empty<ApiCoclass>();
}

/// <summary>Loss-minimizing syntax node. Unknown XIDL constructs and metadata are retained.</summary>
public sealed record ApiNode(
    string Name,
    IReadOnlyDictionary<string, string> Attributes,
    string? Text,
    IReadOnlyList<ApiNode> Children)
{
    /// <summary>Namespace URI of this element; empty for elements in no namespace.</summary>
    public string NamespaceUri { get; init; } = string.Empty;

    /// <summary>Prefix used by this element, or null when the element uses the default namespace or no namespace.</summary>
    public string? Prefix { get; init; }

    /// <summary>Namespace declarations introduced on this element, keyed by prefix (empty for the default namespace).</summary>
    public IReadOnlyDictionary<string, string> NamespaceDeclarations { get; init; } = new Dictionary<string, string>();
}

public sealed record ApiInterface(string Name, string? Uuid, string? Extends, string? Description,
    IReadOnlyList<ApiAttribute> Attributes, IReadOnlyList<ApiMethod> Methods,
    IReadOnlyDictionary<string, string>? Metadata = null)
{
    /// <summary>Attribute and method declaration order as it appeared in the source XIDL.</summary>
    public IReadOnlyList<ApiMemberOrder> MemberOrder { get; init; } = Array.Empty<ApiMemberOrder>();
}
public sealed record ApiMemberOrder(string Kind, int Index, string Name);
public sealed record ApiAttribute(string Name, string Type, string? Getter, string? Setter, string? Description,
    IReadOnlyDictionary<string, string>? Metadata = null);
public sealed record ApiMethod(string Name, string? ReturnType, string? Description,
    IReadOnlyList<ApiParameter> Parameters, IReadOnlyDictionary<string, string>? Metadata = null);
public sealed record ApiParameter(string Name, string Type, string? Direction, string? Nullable,
    IReadOnlyDictionary<string, string>? Metadata = null, string? Description = null);
public sealed record ApiEnum(string Name, IReadOnlyList<ApiEnumValue> Values,
    IReadOnlyDictionary<string, string>? Metadata = null, string? Description = null);
public sealed record ApiEnumValue(string Name, string? Value, string? Description,
    IReadOnlyDictionary<string, string>? Metadata = null);
public sealed record ApiStruct(string Name, IReadOnlyList<ApiField> Fields,
    IReadOnlyDictionary<string, string>? Metadata = null, string? Description = null);
public sealed record ApiField(string Name, string Type, IReadOnlyDictionary<string, string>? Metadata = null, string? Description = null);
public sealed record ApiConstant(string Name, string Type, string? Value,
    IReadOnlyDictionary<string, string>? Metadata = null, string? Description = null);
public sealed record DiscoveryDiagnostic(string Code, string Severity, string Message, string? Location = null);

public sealed record ApiTypedef(string Name, string? Type, IReadOnlyDictionary<string, string>? Metadata = null, string? Description = null);

/// <summary>COM type-library identity declared by the XIDL library element.</summary>
public sealed record ApiLibrary(string Name, string? Uuid, string? Version,
    IReadOnlyDictionary<string, string>? Metadata = null, string? Description = null);

/// <summary>COM coclass activation metadata, including its application/module registration context.</summary>
public sealed record ApiCoclass(string Name, string? Uuid, string? Namespace,
    string? ApplicationName, string? ApplicationUuid, string? ModuleName, string? ModuleContext,
    IReadOnlyList<ApiCoclassInterface> Interfaces, IReadOnlyDictionary<string, string>? Metadata = null,
    string? Description = null);

/// <summary>Interface exposed by a coclass and whether it is the default interface.</summary>
public sealed record ApiCoclassInterface(string Name, bool IsDefault,
    IReadOnlyDictionary<string, string>? Metadata = null);
