using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComCoclassReconcilerTests
{
    private static readonly Guid LibraryId = Guid.Parse("d7569351-1750-46f0-936e-bd127d5bc264");
    private static readonly Guid ClassId = Guid.Parse("B1A7A4F2-47B9-4A1E-82B2-07CCD5323C3F");
    private static readonly Guid InterfaceId = Guid.Parse("2ce10519-3c09-45d8-a12d-e887786146b7");

    [Fact]
    public void Reconcile_AcceptsMatchingLibraryCoclassAndDefaultInterface()
    {
        var result = ComCoclassReconciler.Reconcile(Manifest(), Evidence(Type("VirtualBox", ClassId,
            new ComImplementedInterfaceEvidence("IVirtualBox", InterfaceId, "TKIND_INTERFACE", "IMPLTYPEFLAG_FDEFAULT"))));

        Assert.True(result.IsCompatible);
        Assert.True(result.IsLibraryCompatible);
        Assert.Equal(1, result.MatchedCoclasses);
        var match = Assert.Single(result.Coclasses);
        Assert.True(match.IsMatched);
        var binding = Assert.Single(match.Interfaces);
        Assert.Equal(InterfaceId, binding.InterfaceId);
        Assert.True(binding.ExpectedDefault);
        Assert.True(binding.ActualDefault);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Reconcile_ExcludesLocalServiceCoclassAndItsInternalInterfaces()
    {
        var manifest = Manifest();
        var internalInterface = new ApiInterface("IVirtualBoxSDS", Guid.NewGuid().ToString(), "$unknown", null,
            Array.Empty<ApiAttribute>(), Array.Empty<ApiMethod>(),
            new Dictionary<string, string>
            {
                ["xidlConditionalTarget"] = "midl",
                ["internal"] = "yes",
                ["wsmap"] = "suppress"
            });
        var serviceCoclass = new ApiCoclass("VirtualBoxSDS", Guid.NewGuid().ToString(), "virtualbox.org",
            "VirtualBox System Service", Guid.NewGuid().ToString(), "VBoxSVC", "LocalService",
            new[] { new ApiCoclassInterface("IVirtualBoxSDS", true) });
        manifest = manifest with
        {
            Interfaces = manifest.Interfaces.Append(internalInterface).ToArray(),
            Coclasses = manifest.Coclasses.Append(serviceCoclass).ToArray()
        };

        var result = ComCoclassReconciler.Reconcile(manifest, Evidence(Type("VirtualBox", ClassId,
            new ComImplementedInterfaceEvidence("IVirtualBox", InterfaceId, "TKIND_INTERFACE", "IMPLTYPEFLAG_FDEFAULT"))));

        Assert.True(result.IsCompatible);
        Assert.Equal(1, result.MatchedCoclasses);
        Assert.Single(result.Coclasses);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void Reconcile_BlocksMismatchedLibraryIdentityAndVersion()
    {
        var result = ComCoclassReconciler.Reconcile(Manifest(),
            new ComTypeLibraryEvidence("1.4", new ComLibraryEvidence(Guid.NewGuid(), 1, 4, 0, "SYS_WIN32"),
                new[] { Type("VirtualBox", ClassId, new ComImplementedInterfaceEvidence("IVirtualBox", InterfaceId, "TKIND_INTERFACE", "IMPLTYPEFLAG_FDEFAULT")) }));

        Assert.False(result.IsCompatible);
        Assert.False(result.IsLibraryCompatible);
        Assert.Contains(result.Diagnostics, item => item.Code == "COM932");
        Assert.Contains(result.Diagnostics, item => item.Code == "COM934");
    }

    [Fact]
    public void Reconcile_BlocksMissingCoclassAndDefaultFlagMismatch()
    {
        var missing = ComCoclassReconciler.Reconcile(Manifest(), Evidence(Type("OtherClass", Guid.NewGuid(),
            new ComImplementedInterfaceEvidence("IVirtualBox", InterfaceId, "TKIND_INTERFACE", "IMPLTYPEFLAG_FDEFAULT"))));
        Assert.False(missing.IsCompatible);
        Assert.Contains(missing.Diagnostics, item => item.Code == "COM941");

        var wrongDefault = ComCoclassReconciler.Reconcile(Manifest(), Evidence(Type("VirtualBox", ClassId,
            new ComImplementedInterfaceEvidence("IVirtualBox", InterfaceId, "TKIND_INTERFACE", ""))));
        Assert.False(wrongDefault.IsCompatible);
        Assert.Contains(wrongDefault.Diagnostics, item => item.Code == "COM951");
    }

    [Fact]
    public void Reconcile_AllowsAdditionalSourceInterfaceAsWarning()
    {
        var eventInterfaceId = Guid.NewGuid();
        var result = ComCoclassReconciler.Reconcile(Manifest(), Evidence(Type("VirtualBox", ClassId,
            new ComImplementedInterfaceEvidence("IVirtualBox", InterfaceId, "TKIND_INTERFACE", "IMPLTYPEFLAG_FDEFAULT"),
            new ComImplementedInterfaceEvidence("IVirtualBoxEvents", eventInterfaceId, "TKIND_DISPATCH", "IMPLTYPEFLAG_FSOURCE"))));

        Assert.True(result.IsCompatible);
        Assert.Contains(result.Diagnostics, item => item.Code == "COM952" && item.Severity == "Warning");
    }

    [Fact]
    public void Reconcile_RejectsNonCoclassTypeKind()
    {
        var evidence = Evidence(Type("VirtualBox", ClassId,
            new ComImplementedInterfaceEvidence("IVirtualBox", InterfaceId, "TKIND_INTERFACE", "IMPLTYPEFLAG_FDEFAULT")) with { TypeKind = "TKIND_INTERFACE" });
        var result = ComCoclassReconciler.Reconcile(Manifest(), evidence);
        Assert.False(result.IsCompatible);
        Assert.Contains(result.Diagnostics, item => item.Code == "COM943");
    }

    private static ApiManifest Manifest()
    {
        var apiInterface = new ApiInterface("IVirtualBox", InterfaceId.ToString(), "$unknown", null,
            Array.Empty<ApiAttribute>(), Array.Empty<ApiMethod>(), new Dictionary<string, string>());
        var coclass = new ApiCoclass("VirtualBox", ClassId.ToString(), "virtualbox.org", "VirtualBox",
            "819B4D85-9CEE-493C-B6FC-64FFE759B3C9", "VBoxSVC", "LocalServer",
            new[] { new ApiCoclassInterface("IVirtualBox", true) });
        return new ApiManifest("1.6", "VirtualBox.xidl", new string('a', 64), "7.2.4", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            new[] { apiInterface }, Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(), Array.Empty<ApiConstant>(),
            Array.Empty<DiscoveryDiagnostic>())
        {
            Library = new ApiLibrary("VirtualBox", LibraryId.ToString(), "1.3"),
            Coclasses = new[] { coclass }
        };
    }

    private static ComTypeEvidence Type(string name, Guid id, params ComImplementedInterfaceEvidence[] interfaces) =>
        new(name, id, "TKIND_COCLASS", "", interfaces, Array.Empty<ComFunctionEvidence>());

    private static ComTypeLibraryEvidence Evidence(params ComTypeEvidence[] types) =>
        new("1.4", new ComLibraryEvidence(LibraryId, 1, 3, 0, "SYS_WIN32"), types);
}
