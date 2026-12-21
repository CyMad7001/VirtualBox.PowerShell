using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComXidlTargetPolicyTests
{
    [Theory]
    [InlineData(null, ComXidlTargetApplicability.Applicable)]
    [InlineData("midl", ComXidlTargetApplicability.Applicable)]
    [InlineData("xpidl", ComXidlTargetApplicability.Excluded)]
    [InlineData("wsdl", ComXidlTargetApplicability.Excluded)]
    [InlineData("midl/xpidl", ComXidlTargetApplicability.Excluded)]
    [InlineData("midl/wsdl", ComXidlTargetApplicability.Excluded)]
    [InlineData("futureTarget", ComXidlTargetApplicability.Unknown)]
    public void Classify_MapsKnownTargetsAndFailsClosedForUnknownTargets(string? target, ComXidlTargetApplicability expected)
    {
        IReadOnlyDictionary<string, string>? metadata = target is null
            ? null
            : new Dictionary<string, string> { ["xidlConditionalTarget"] = target };
        Assert.Equal(expected, ComXidlTargetPolicy.Classify(metadata));
    }

    [Theory]
    [InlineData("internal", "yes")]
    [InlineData("internal", "true")]
    public void Classify_ExcludesInternalDeclarations(string key, string value)
    {
        var metadata = new Dictionary<string, string>
        {
            ["xidlConditionalTarget"] = "midl",
            [key] = value
        };

        Assert.Equal(ComXidlTargetApplicability.Excluded, ComXidlTargetPolicy.Classify(metadata));
    }

    [Fact]
    public void Classify_DoesNotExcludeMidlInterfacesWithWsMapSuppressed()
    {
        var metadata = new Dictionary<string, string>
        {
            ["xidlConditionalTarget"] = "midl",
            ["wsmap"] = "suppress"
        };

        Assert.Equal(ComXidlTargetApplicability.Applicable, ComXidlTargetPolicy.Classify(metadata));
    }

    [Fact]
    public void Classify_ExcludesLocalServiceCoclasses()
    {
        var coclass = new ApiCoclass("VirtualBoxSDS", Guid.NewGuid().ToString(), "virtualbox.org",
            "VirtualBox System Service", Guid.NewGuid().ToString(), "VBoxSVC", "LocalService",
            Array.Empty<ApiCoclassInterface>());

        Assert.Equal(ComXidlTargetApplicability.Excluded, ComXidlTargetPolicy.Classify(coclass));
    }

    [Fact]
    public void InterfaceReconciler_ExcludesInternalInterfacesFromCOMInventoryMatching()
    {
        var internalInterface = new ApiInterface("IVirtualBoxSDS", Guid.NewGuid().ToString(), "$unknown", null,
            Array.Empty<ApiAttribute>(), Array.Empty<ApiMethod>(),
            new Dictionary<string, string>
            {
                ["xidlConditionalTarget"] = "midl",
                ["internal"] = "yes",
                ["wsmap"] = "suppress"
            });
        var manifest = new ApiManifest("1.6", "VirtualBox.xidl", new string('a', 64), "7.2.24", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            new[] { internalInterface }, Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(), Array.Empty<ApiConstant>(),
            Array.Empty<DiscoveryDiagnostic>());
        var inventory = new ComTypeLibraryEvidence("1.4",
            new ComLibraryEvidence(Guid.NewGuid(), 1, 3, 0, "SYS_WIN64"), Array.Empty<ComTypeEvidence>());

        var result = ComInterfaceReconciler.Reconcile(manifest, inventory);

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void InterfaceReconciler_ExcludesWSDLOnlyInterfacesFromCOMInventoryMatching()
    {
        var webInterface = new ApiInterface("IWebsessionManager", "930c8fea-453a-4a65-aca9-19ed9a872f88", "$unknown", null,
            Array.Empty<ApiAttribute>(), Array.Empty<ApiMethod>(),
            new Dictionary<string, string> { ["xidlConditionalTarget"] = "wsdl" });
        var manifest = new ApiManifest("1.6", "VirtualBox.xidl", new string('a', 64), "7.2.24", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            new[] { webInterface }, Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(), Array.Empty<ApiConstant>(),
            Array.Empty<DiscoveryDiagnostic>());
        var inventory = new ComTypeLibraryEvidence("1.4",
            new ComLibraryEvidence(Guid.NewGuid(), 1, 3, 0, "SYS_WIN64"), Array.Empty<ComTypeEvidence>());

        var result = ComInterfaceReconciler.Reconcile(manifest, inventory);

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void InterfaceReconciler_FailsClosedForUnknownConditionalTargets()
    {
        var apiInterface = new ApiInterface("IFuture", Guid.NewGuid().ToString(), "$unknown", null,
            Array.Empty<ApiAttribute>(), Array.Empty<ApiMethod>(),
            new Dictionary<string, string> { ["xidlConditionalTarget"] = "futureTarget" });
        var manifest = new ApiManifest("1.6", "VirtualBox.xidl", new string('a', 64), "7.2.24", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            new[] { apiInterface }, Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(), Array.Empty<ApiConstant>(),
            Array.Empty<DiscoveryDiagnostic>());
        var inventory = new ComTypeLibraryEvidence("1.4",
            new ComLibraryEvidence(Guid.NewGuid(), 1, 3, 0, "SYS_WIN64"), Array.Empty<ComTypeEvidence>());

        var result = ComInterfaceReconciler.Reconcile(manifest, inventory);

        Assert.False(result.IsCompatible);
        Assert.Contains(result.Diagnostics, item => item.Code == "COM954");
    }
}
