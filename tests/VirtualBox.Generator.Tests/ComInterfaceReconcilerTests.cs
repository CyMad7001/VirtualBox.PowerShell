using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComInterfaceReconcilerTests
{
    [Fact]
    public void AcceptsMatchingInterfaceAndIUnknownRoot()
    {
        var id = Guid.NewGuid();
        var xidl = Manifest(Interface("IVm", id, "IUnknown"));
        var com = Evidence(ComType("IVm", id, Ref("IUnknown", ComVtableLayoutResolver.IUnknownId)));
        var result = ComInterfaceReconciler.Reconcile(xidl, com);
        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void AcceptsUnknownXidlRootAsImplicitIUnknown()
    {
        var id = Guid.NewGuid();
        var xidl = Manifest(Interface("IVirtualBox", id, "$unknown"));
        var com = Evidence(ComType("IVirtualBox", id));

        var result = ComInterfaceReconciler.Reconcile(xidl, com);

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void AcceptsMatchingCustomBaseByIid()
    {
        var baseId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var xidl = Manifest(Interface("IBase", baseId, "IUnknown"), Interface("IChild", childId, "IBase"));
        var com = Evidence(
            ComType("IBase", baseId, Ref("IUnknown", ComVtableLayoutResolver.IUnknownId)),
            ComType("IChild", childId, Ref("IBase", baseId)));
        var result = ComInterfaceReconciler.Reconcile(xidl, com);
        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void AcceptsDualInterfaceDispatchBaseForXidlIUnknownRoot()
    {
        var id = Guid.NewGuid();
        var xidl = Manifest(Interface("IAutomation", id, "IUnknown"));
        var dual = new ComTypeEvidence("IAutomation", id, "TKIND_DISPATCH", "TYPEFLAG_FDUAL", [], [], true,
            new ComVtableInterfaceEvidence("IAutomation", id, "TKIND_INTERFACE", "",
                [new("IDispatch", ComVtableLayoutResolver.IDispatchId, "TKIND_INTERFACE", "")], []));

        var result = ComInterfaceReconciler.Reconcile(xidl, Evidence(dual));

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void AcceptsErrorInfoSpecialBaseAsImplicitSystemInterface()
    {
        var id = Guid.NewGuid();
        var xidl = Manifest(Interface("IVirtualBoxErrorInfo", id, "$errorinfo"));
        var com = Evidence(ComType("IVirtualBoxErrorInfo", id));

        var result = ComInterfaceReconciler.Reconcile(xidl, com);

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReportsMismatchedBaseInterface()
    {
        var baseId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var xidl = Manifest(Interface("IBase", baseId, "IUnknown"), Interface("IChild", childId, "IBase"));
        var com = Evidence(
            ComType("IBase", baseId, Ref("IUnknown", ComVtableLayoutResolver.IUnknownId)),
            ComType("IChild", childId, Ref("IUnknown", ComVtableLayoutResolver.IUnknownId)));
        var result = ComInterfaceReconciler.Reconcile(xidl, com);
        Assert.False(result.IsCompatible);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM508");
    }

    [Fact]
    public void ReportsMissingComInterfaceAndInvalidXidlUuid()
    {
        var xidl = Manifest(new ApiInterface("INoUuid", null, "IUnknown", null, [], []),
            new ApiInterface("IMissing", Guid.NewGuid().ToString(), "IUnknown", null, [], []));
        var result = ComInterfaceReconciler.Reconcile(xidl, Evidence());
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM501");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM502");
    }

    [Fact]
    public void UsesDualVtableViewForBaseComparison()
    {
        var baseId = Guid.NewGuid();
        var dualId = Guid.NewGuid();
        var xidl = Manifest(Interface("IBase", baseId, "IUnknown"), Interface("IAutomation", dualId, "IBase"));
        var dual = new ComTypeEvidence("IAutomation", dualId, "TKIND_DISPATCH", "TYPEFLAG_FDUAL", [], [], true,
            new ComVtableInterfaceEvidence("IAutomation", dualId, "TKIND_INTERFACE", "",
                [Ref("IBase", baseId)], []));
        var com = Evidence(ComType("IBase", baseId, Ref("IUnknown", ComVtableLayoutResolver.IUnknownId)), dual);
        var result = ComInterfaceReconciler.Reconcile(xidl, com);
        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReportsCustomComBaseWhenXidlHasNoExtends()
    {
        var baseId = Guid.NewGuid();
        var childId = Guid.NewGuid();
        var xidl = Manifest(Interface("IBase", baseId, "IUnknown"), Interface("IChild", childId, null));
        var com = Evidence(
            ComType("IBase", baseId, Ref("IUnknown", ComVtableLayoutResolver.IUnknownId)),
            ComType("IChild", childId, Ref("IBase", baseId)));
        var result = ComInterfaceReconciler.Reconcile(xidl, com);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM509");
    }

    private static ApiManifest Manifest(params ApiInterface[] interfaces) =>
        new("1.1", "VirtualBox.xidl", new string('a', 64), "test", DateTimeOffset.UtcNow,
            new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            interfaces, Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(), Array.Empty<ApiConstant>(), Array.Empty<DiscoveryDiagnostic>());

    private static ApiInterface Interface(string name, Guid id, string? parent) =>
        new(name, id.ToString(), parent, null, [], []);

    private static ComTypeEvidence ComType(string name, Guid id, params ComImplementedInterfaceEvidence[] bases) =>
        new(name, id, "TKIND_INTERFACE", "", bases, []);

    private static ComImplementedInterfaceEvidence Ref(string name, Guid id) =>
        new(name, id, "TKIND_INTERFACE", "IMPLTYPEFLAG_FDEFAULT");

    private static ComTypeLibraryEvidence Evidence(params ComTypeEvidence[] types) =>
        new("1.3", new ComLibraryEvidence(Guid.NewGuid(), 1, 3, 0, "SYS_WIN32"), types);
}
