using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ApiInheritanceResolverTests
{
    [Fact]
    public void ResolvesTransitiveInheritanceAndDerivedDeclarations()
    {
        var root = Interface("IBase", null,
            [Attribute("Name", "wstring")],
            [Method("Close")]);
        var middle = Interface("IMiddle", "IBase",
            [Attribute("Enabled", "boolean")],
            [Method("Refresh")]);
        var leaf = Interface("ILeaf", "IMiddle",
            [Attribute("Name", "BSTR")],
            [Method("Open")]);

        var result = ApiInheritanceResolver.Resolve(Manifest(root, middle, leaf));
        var resolved = Assert.Single(result.Interfaces, x => x.Name == "ILeaf");

        Assert.Equal(["IBase", "IMiddle"], resolved.InheritanceChain);
        Assert.Equal(["Enabled", "Name"],
            resolved.Attributes.Select(x => x.Name).ToArray());
        Assert.Equal("BSTR", resolved.Attributes.Single(x => x.Name == "Name").Type);
        Assert.Equal(["Close", "Open", "Refresh"],
            resolved.Methods.Select(x => x.Name).ToArray());
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReportsUnknownBaseInterfaceWithoutDroppingDeclaredMembers()
    {
        var item = Interface("IChild", "IMissing",
            [Attribute("Name", "wstring")], []);

        var result = ApiInheritanceResolver.Resolve(Manifest(item));
        var resolved = Assert.Single(result.Interfaces);

        Assert.Single(resolved.Attributes);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal("XIDL102", diagnostic.Code);
        Assert.Equal("IChild", diagnostic.Location);
    }

    [Fact]
    public void DetectsCyclesAndReturnsDeclaredMembers()
    {
        var first = Interface("IFirst", "ISecond",
            [Attribute("First", "wstring")], []);
        var second = Interface("ISecond", "IFirst",
            [Attribute("Second", "wstring")], []);

        var result = ApiInheritanceResolver.Resolve(Manifest(first, second));

        Assert.Contains(result.Diagnostics, x => x.Code == "XIDL101");
        Assert.All(result.Interfaces, item => Assert.NotEmpty(item.Attributes));
    }

    [Fact]
    public void AcceptsIUnknownAsAnExternalRoot()
    {
        var item = Interface("IVirtualBox", "IUnknown", [], []);

        var result = ApiInheritanceResolver.Resolve(Manifest(item));

        Assert.Empty(result.Diagnostics);
        Assert.Empty(Assert.Single(result.Interfaces).InheritanceChain);
    }

    private static ApiManifest Manifest(params ApiInterface[] interfaces) =>
        new("1.1", "VirtualBox.xidl", new string('a', 64), "test",
            DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null,
                Array.Empty<ApiNode>()),
            interfaces, Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(),
            Array.Empty<ApiConstant>(), Array.Empty<DiscoveryDiagnostic>());

    private static ApiInterface Interface(
        string name, string? parent,
        IReadOnlyList<ApiAttribute> attributes,
        IReadOnlyList<ApiMethod> methods) =>
        new(name, null, parent, null, attributes, methods);

    private static ApiAttribute Attribute(string name, string type) =>
        new(name, type, null, null, null);

    private static ApiMethod Method(string name) =>
        new(name, null, null, Array.Empty<ApiParameter>());
}
