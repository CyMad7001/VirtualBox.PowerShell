using Xunit;
using VirtualBox.Generator.Discovery;
using VirtualBox.Generator.Generation;

namespace VirtualBox.Generator.Tests;

public sealed class CSharpCatalogGeneratorTests
{
    [Fact]
    public void EmitsStableTypedInventoryAndEscapesSourceStrings()
    {
        var manifest = new ApiManifest("1.1", "VirtualBox.xidl", new string('a', 64), "7.2.0", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            new[] { new ApiInterface("IVirtualBox", "11111111-1111-1111-1111-111111111111", "IUnknown", "API \"root\"", 
                new[] { new ApiAttribute("Version", "wstring", "get_Version", null, "API version", null) },
                new[] { new ApiMethod("FindMachine", "IMachine", "Find a machine", new[] { new ApiParameter("name", "wstring", "in", "notnull", null) }, null) }, null) },
            Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(), Array.Empty<ApiConstant>(), Array.Empty<DiscoveryDiagnostic>());

        var first = CSharpCatalogGenerator.Generate(manifest);
        var second = CSharpCatalogGenerator.Generate(manifest);
        Assert.Equal(first, second);
        Assert.Contains("public const string ApiVersion = \"7.2.0\";", first);
        Assert.Contains("API \\\"root\\\"", first);
        Assert.Contains("new(\"FindMachine\", \"Method\", \"IMachine\"", first);
        Assert.Contains("new(\"name\", \"wstring\", \"in\", \"notnull\")", first);
        Assert.Contains("Inventory only", first);
    }

    [Fact]
    public void RejectsInvalidNamespace()
    {
        var manifest = new ApiManifest("1.1", "x", new string('a', 64), "7.2", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            Array.Empty<ApiInterface>(), Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(), Array.Empty<ApiConstant>(), Array.Empty<DiscoveryDiagnostic>());
        Assert.Throws<ArgumentException>(() => CSharpCatalogGenerator.Generate(manifest, "Bad Namespace"));
    }
}
