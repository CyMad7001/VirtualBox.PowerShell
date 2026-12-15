namespace VirtualBox.Generator.Discovery;

public sealed record ApiManifest(string SchemaVersion, string SourceFile, string SourceSha256, string VirtualBoxVersion, DateTimeOffset GeneratedUtc, IReadOnlyList<ApiInterface> Interfaces, IReadOnlyList<ApiEnum> Enums, IReadOnlyList<ApiStruct> Structs, IReadOnlyList<ApiConstant> Constants);
public sealed record ApiInterface(string Name, string? Uuid, string? Extends, string? Description, IReadOnlyList<ApiAttribute> Attributes, IReadOnlyList<ApiMethod> Methods);
public sealed record ApiAttribute(string Name, string Type, string? Getter, string? Setter, string? Description);
public sealed record ApiMethod(string Name, string? ReturnType, string? Description, IReadOnlyList<ApiParameter> Parameters);
public sealed record ApiParameter(string Name, string Type, string? Direction, string? Nullable);
public sealed record ApiEnum(string Name, IReadOnlyList<ApiEnumValue> Values);
public sealed record ApiEnumValue(string Name, string? Value, string? Description);
public sealed record ApiStruct(string Name, IReadOnlyList<ApiField> Fields);
public sealed record ApiField(string Name, string Type);
public sealed record ApiConstant(string Name, string Type, string? Value);
