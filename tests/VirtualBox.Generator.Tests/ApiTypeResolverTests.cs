using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ApiTypeResolverTests
{
    [Theory]
    [InlineData("boolean", "bool", "VariantBool")]
    [InlineData("octet", "byte", "U1")]
    [InlineData("short", "short", "I2")]
    [InlineData("unsigned short", "ushort", "UI2")]
    [InlineData("long", "int", "I4")]
    [InlineData("unsigned long", "uint", "UI4")]
    [InlineData("long long", "long", "I8")]
    [InlineData("unsigned long long", "ulong", "UI8")]
    [InlineData("float", "float", "R4")]
    [InlineData("double", "double", "R8")]
    [InlineData("wstring", "string", "BStr")]
    [InlineData("uuid", "global::System.Guid", "Struct")]
    public void MapsXidlPrimitivesToClrAndComTypes(string xidl, string clr, string marshalAs)
    {
        var result = ApiTypeResolver.Resolve(Manifest(), xidl);

        Assert.Equal(ApiTypeKind.Primitive, result.Type.Kind);
        Assert.Equal(clr, result.Type.ClrType);
        Assert.Equal(marshalAs, result.Type.MarshalAs);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ResolvesInterfaceEnumAndStructReferences()
    {
        var manifest = Manifest(
            interfaces: [new ApiInterface("IMachine", "uuid", "IUnknown", null, [], [])],
            enums: [new ApiEnum("MachineState", [], [])],
            structs: [new ApiStruct("GuestInfo", [], [])]);

        var machine = ApiTypeResolver.Resolve(manifest, "IMachine").Type;
        var state = ApiTypeResolver.Resolve(manifest, "MachineState").Type;
        var guest = ApiTypeResolver.Resolve(manifest, "GuestInfo").Type;

        Assert.Equal((ApiTypeKind.Interface, "IMachine", "Interface"), (machine.Kind, machine.ClrType, machine.MarshalAs));
        Assert.Equal((ApiTypeKind.Enum, "MachineState", "I4"), (state.Kind, state.ClrType, state.MarshalAs));
        Assert.Equal((ApiTypeKind.Struct, "GuestInfo", "Struct"), (guest.Kind, guest.ClrType, guest.MarshalAs));
    }

    [Fact]
    public void ResolvesTypedefChainsFromPreservedSourceTree()
    {
        var source = Node("idl", [],
            Node("typedef", ("name", "MachineId"), ("type", "unsigned long")),
            Node("typedef", ("name", "MachineIdAlias"), ("type", "MachineId")));
        var result = ApiTypeResolver.Resolve(Manifest(source), "MachineIdAlias");

        Assert.Equal(ApiTypeKind.Primitive, result.Type.Kind);
        Assert.Equal("uint", result.Type.ClrType);
        Assert.Equal("MachineId", result.Type.AliasTarget);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReportsTypedefCycles()
    {
        var source = Node("idl", [],
            Node("typedef", ("name", "First"), ("type", "Second")),
            Node("typedef", ("name", "Second"), ("type", "First")));
        var result = ApiTypeResolver.Resolve(Manifest(source), "First");

        Assert.Equal(ApiTypeKind.Unknown, result.Type.Kind);
        Assert.Contains(result.Diagnostics, x => x.Code == "XIDL202" && x.Severity == "Error");
    }

    [Fact]
    public void ReportsUnknownTypesInsteadOfSilentlyTreatingThemAsStrings()
    {
        var result = ApiTypeResolver.Resolve(Manifest(), "NotInTheApi");

        Assert.Equal(ApiTypeKind.Unknown, result.Type.Kind);
        Assert.Equal("object", result.Type.ClrType);
        Assert.Contains(result.Diagnostics, x => x.Code == "XIDL201");
    }

    private static ApiManifest Manifest(
        ApiNode? source = null,
        IReadOnlyList<ApiInterface>? interfaces = null,
        IReadOnlyList<ApiEnum>? enums = null,
        IReadOnlyList<ApiStruct>? structs = null) =>
        new("1.1", "VirtualBox.xidl", new string('a', 64), "test",
            DateTimeOffset.UnixEpoch, source ?? Node("idl", []),
            interfaces ?? [], enums ?? [], structs ?? [], [], []);

    private static ApiNode Node(string name, params ApiNode[] children) =>
        new(name, new Dictionary<string, string>(), null, children);

    private static ApiNode Node(string name, (string Key, string Value) first, params (string Key, string Value)[] rest)
    {
        var attributes = new Dictionary<string, string> { [first.Key] = first.Value };
        foreach (var item in rest) attributes[item.Key] = item.Value;
        return new ApiNode(name, attributes, null, []);
    }

    private static ApiNode Node(string name, (string Key, string Value) first, (string Key, string Value) second) =>
        new(name, new Dictionary<string, string> { [first.Key] = first.Value, [second.Key] = second.Value }, null, []);
}
