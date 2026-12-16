using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ApiMethodAbiResolverTests
{
    [Theory]
    [InlineData("in", ApiParameterDirection.In)]
    [InlineData("out", ApiParameterDirection.Out)]
    [InlineData("inout", ApiParameterDirection.InOut)]
    [InlineData("in-out", ApiParameterDirection.InOut)]
    [InlineData(null, ApiParameterDirection.In)]
    public void ResolvesParameterDirection(string? source, ApiParameterDirection expected)
    {
        var result = ApiMethodAbiResolver.Resolve(Manifest(),
            Method(new ApiParameter("value", "long", source, null)));
        Assert.Equal(expected, Assert.Single(result.Parameters).Direction);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void PreservesArrayPointerAndNullableSemantics()
    {
        var metadata = new Dictionary<string, string>
        {
            ["safearray"] = "yes", ["pointerDepth"] = "2"
        };
        var result = ApiMethodAbiResolver.Resolve(Manifest(),
            Method(new ApiParameter("items", "wstring", "out", "true", metadata)));
        var parameter = Assert.Single(result.Parameters);

        Assert.True(parameter.IsSafeArray);
        Assert.Equal(2, parameter.PointerDepth);
        Assert.True(parameter.Nullable);
        Assert.Equal(ApiParameterDirection.Out, parameter.Direction);
    }

    [Fact]
    public void PreservesOptionalParameterMetadata()
    {
        var metadata = new Dictionary<string, string> { ["optional"] = "true" };
        var result = ApiMethodAbiResolver.Resolve(Manifest(),
            Method(new ApiParameter("value", "long", "in", null, metadata)));
        Assert.True(Assert.Single(result.Parameters).IsOptional);
    }

    [Fact]
    public void ReportsInvalidOptionalMetadata()
    {
        var metadata = new Dictionary<string, string> { ["optional"] = "perhaps" };
        var result = ApiMethodAbiResolver.Resolve(Manifest(),
            Method(new ApiParameter("value", "long", "in", null, metadata)));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "XIDL206");
    }

    [Fact]
    public void ReportsInvalidDirectionAndNullableMetadata()
    {
        var result = ApiMethodAbiResolver.Resolve(Manifest(),
            Method(new ApiParameter("value", "long", "sideways", "sometimes")));

        Assert.Equal(ApiParameterDirection.Unspecified,
            Assert.Single(result.Parameters).Direction);
        Assert.Contains(result.Diagnostics, x => x.Code == "XIDL203");
        Assert.Contains(result.Diagnostics, x => x.Code == "XIDL205");
    }

    private static ApiMethod Method(ApiParameter parameter) =>
        new("DoWork", "void", null, new[] { parameter });

    private static ApiManifest Manifest() =>
        new("1.1", "test.xidl", new string('a', 64), "test",
            DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            Array.Empty<ApiInterface>(), Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(),
            Array.Empty<ApiConstant>(), Array.Empty<DiscoveryDiagnostic>());
}
