using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComPropertyAccessorShapeTests
{
    [Fact]
    public void AcceptsGetterAndSetterWithExactlyOneValueSlot()
    {
        var result = Reconcile(
            Function("getName", "INVOKE_PROPERTYGET",
                Parameter("value", "VT_BSTR*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL")),
            Function("setName", "INVOKE_PROPERTYPUT",
                Parameter("value", "VT_BSTR", "PARAMFLAG_FIN")));

        Assert.True(result.IsCompatible);
        Assert.Equal(2, result.Matches.Count);
        Assert.All(result.Matches, match => Assert.True(match.IsCompatible));
    }

    [Fact]
    public void RejectsSetterWithMoreThanOneExplicitValueParameter()
    {
        var result = Reconcile(
            Function("setName", "INVOKE_PROPERTYPUT",
                Parameter("value", "VT_BSTR", "PARAMFLAG_FIN"),
                Parameter("unexpected", "VT_I4", "PARAMFLAG_FIN")));

        Assert.False(result.IsCompatible);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM631");
        Assert.Contains(result.Matches, match => !match.IsCompatible);
    }

    [Fact]
    public void RejectsGetterWithUnexpectedIndexParameter()
    {
        var result = Reconcile(
            Function("getName", "INVOKE_PROPERTYGET",
                Parameter("index", "VT_I4", "PARAMFLAG_FIN"),
                Parameter("value", "VT_BSTR*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL")));

        Assert.False(result.IsCompatible);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM632");
    }

    [Fact]
    public void RejectsSetterWithRetvalParameter()
    {
        var result = Reconcile(
            Function("setName", "INVOKE_PROPERTYPUT",
                Parameter("value", "VT_BSTR", "PARAMFLAG_FIN"),
                Parameter("result", "VT_I4*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL")));

        Assert.False(result.IsCompatible);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM633");
    }

    private static ComMethodReconciliation Reconcile(params ComFunctionEvidence[] functions)
    {
        var iid = Guid.Parse("11111111-1111-1111-1111-111111111111");
        var manifest = new ApiManifest("1.1", "test.xidl", new string('a', 64), "test",
            DateTimeOffset.UnixEpoch, new ApiNode("idl", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            new[] { new ApiInterface("ITest", iid.ToString(), "IUnknown", null,
                new[] { new ApiAttribute("Name", "wstring", "getName", "setName", null) },
                Array.Empty<ApiMethod>()) }, Array.Empty<ApiEnum>(), Array.Empty<ApiStruct>(),
            Array.Empty<ApiConstant>(), Array.Empty<DiscoveryDiagnostic>());
        var evidence = new ComTypeLibraryEvidence("1.3",
            new ComLibraryEvidence(Guid.NewGuid(), 1, 3, 0, "SYS_WIN64"),
            new[] { new ComTypeEvidence("ITest", iid, "TKIND_INTERFACE", "",
                new[] { new ComImplementedInterfaceEvidence("IUnknown", ComVtableLayoutResolver.IUnknownId, "TKIND_INTERFACE", "") },
                functions) });
        return ComMethodReconciler.Reconcile(manifest, evidence);
    }

    private static ComFunctionEvidence Function(string name, string invocation, params ComFunctionParameterEvidence[] parameters) =>
        new(name, 1, "FUNC_PUREVIRTUAL", 12, 3, invocation, "CC_STDCALL", "VT_HRESULT", "", parameters, 0);

    private static ComFunctionParameterEvidence Parameter(string name, string type, string flags) =>
        new(name, type, flags);
}
