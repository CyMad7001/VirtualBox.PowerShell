using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComMethodAbiReconcilerTests
{
    [Fact]
    public void AcceptsHresultMethodWithOutRetvalAndOptionalParameters()
    {
        var api = Method("GetValue", "long", Parameter("name", "wstring", "in"), Parameter("value", "long", "out", optional: true));
        var com = Function("GetValue", "VT_HRESULT",
            ParameterEvidence("name", "VT_BSTR", "PARAMFLAG_FIN"),
            ParameterEvidence("value", "VT_I4*", "PARAMFLAG_FOUT, PARAMFLAG_FOPT"),
            ParameterEvidence("result", "VT_I4*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL"));
        var result = ComMethodAbiReconciler.Reconcile(api, com);
        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReconcilesSafeArrayReturnParameterAndPointerDepth()
    {
        var returnParameter = new ApiParameterAbi("items", Type("wstring"),
            ApiParameterDirection.Unspecified, null, true, 0, null);
        var api = new ApiMethodAbi("GetItems", Type("wstring"), [], [], returnParameter);
        var com = Function("GetItems", "VT_HRESULT",
            ParameterEvidence("result", "SAFEARRAY<VT_BSTR>*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL"));

        var result = ComMethodAbiReconciler.Reconcile(api, com);

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReconcilesIUnknownReturnAsOneLevelOfIndirection()
    {
        var result = ComMethodAbiReconciler.Reconcile(Method("QueryObject", "$unknown"),
            Function("QueryObject", "VT_HRESULT",
                ParameterEvidence("result", "VT_UNKNOWN*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL")));

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReconcilesIUnknownOutParameterAsOneLevelOfIndirection()
    {
        var api = Method("GetTrackedObject", "void",
            new ApiParameterAbi("iface", Type("$unknown"), ApiParameterDirection.Out, null, false, 0, null));
        var com = Function("GetTrackedObject", "VT_HRESULT",
            ParameterEvidence("iface", "VT_UNKNOWN*", "PARAMFLAG_FOUT"));

        var result = ComMethodAbiReconciler.Reconcile(api, com);

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Theory]
    [InlineData(ApiParameterDirection.In, "VT_UI1*", "PARAMFLAG_FIN")]
    [InlineData(ApiParameterDirection.Out, "VT_UI1**", "PARAMFLAG_FOUT")]
    public void ReconcilesExplicitPointerModifiedByteBuffers(ApiParameterDirection direction, string comType, string flags)
    {
        var api = Method("UseBuffer", "void",
            new ApiParameterAbi("buffer", ApiTypeResolver.Resolve(Manifest(), "octet").Type, direction, null, false, 1, null));
        var com = Function("UseBuffer", "VT_HRESULT", ParameterEvidence("buffer", comType, flags));

        var result = ComMethodAbiReconciler.Reconcile(api, com);

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReconcilesInterfaceParameterAndReturnPointerIndirection()
    {
        var interfaceType = new ResolvedApiType("IMachine", ApiTypeKind.Interface, "IMachine", "Interface", "IMachine");
        var parameterApi = new ApiMethodAbi("SetMachine", Type("void"),
            [new ApiParameterAbi("machine", interfaceType, ApiParameterDirection.In, null, false, 0, null)], []);
        var parameterCom = Function("SetMachine", "VT_HRESULT",
            ParameterEvidence("machine", "USERDEFINED:IMachine*", "PARAMFLAG_FIN"));

        var parameterResult = ComMethodAbiReconciler.Reconcile(parameterApi, parameterCom);

        Assert.True(parameterResult.IsCompatible);
        Assert.Empty(parameterResult.Diagnostics);

        var returnApi = new ApiMethodAbi("GetMachine", interfaceType, [], []);
        var returnCom = Function("GetMachine", "VT_HRESULT",
            ParameterEvidence("result", "USERDEFINED:IMachine**", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL"));
        var returnResult = ComMethodAbiReconciler.Reconcile(returnApi, returnCom);

        Assert.True(returnResult.IsCompatible);
        Assert.Empty(returnResult.Diagnostics);
    }

    [Fact]
    public void ReconcilesBStrParameterPointerIndirection()
    {
        var stringType = ApiTypeResolver.Resolve(Manifest(), "wstring").Type;
        var api = new ApiMethodAbi("SetDescription", Type("void"),
            [new ApiParameterAbi("description", stringType, ApiParameterDirection.In, null, false, 0, null)], []);
        var com = Function("SetDescription", "VT_HRESULT",
            ParameterEvidence("description", "VT_BSTR*", "PARAMFLAG_FIN"));

        var result = ComMethodAbiReconciler.Reconcile(api, com);

        Assert.True(result.IsCompatible);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM615" && diagnostic.Severity == "Info");
    }

    [Fact]
    public void MapsVirtualBoxBooleanAndUuidToTheirObservedComTypes()
    {
        var boolean = ApiTypeResolver.Resolve(Manifest(), "boolean").Type;
        var uuid = ApiTypeResolver.Resolve(Manifest(), "uuid").Type;
        var api = new ApiMethodAbi("SetValues", Type("void"),
        [
            new ApiParameterAbi("enabled", boolean, ApiParameterDirection.In, null, false, 0, null),
            new ApiParameterAbi("identifier", uuid, ApiParameterDirection.In, null, false, 0, null)
        ], []);
        var com = Function("SetValues", "VT_HRESULT",
            ParameterEvidence("enabled", "VT_I4", "PARAMFLAG_FIN"),
            ParameterEvidence("identifier", "VT_BSTR*", "PARAMFLAG_FIN"));

        var result = ComMethodAbiReconciler.Reconcile(api, com);

        Assert.True(result.IsCompatible);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM615" && diagnostic.Severity == "Info");
    }

    [Fact]
    public void RejectsNonStdcallComMethod()
    {
        var com = Function("Reset", "VT_HRESULT") with { CallingConvention = "CC_CDECL" };
        var result = ComMethodAbiReconciler.Reconcile(Method("Reset", "void"), com);
        Assert.Contains(result.Diagnostics, item => item.Code == "COM616");
    }

    [Fact]
    public void ReportsMissingRetvalForNonVoidXidlMethod()
    {
        var result = ComMethodAbiReconciler.Reconcile(Method("GetValue", "long"),
            Function("GetValue", "VT_HRESULT"));
        Assert.Contains(result.Diagnostics, item => item.Code == "COM605");
    }

    [Fact]
    public void ReportsDirectionTypePointerAndOptionalityMismatches()
    {
        var api = Method("GetValue", "void", Parameter("value", "long", "out", optional: true));
        var com = Function("GetValue", "VT_HRESULT", ParameterEvidence("value", "VT_BSTR", "PARAMFLAG_FIN"));
        var result = ComMethodAbiReconciler.Reconcile(api, com);
        Assert.Contains(result.Diagnostics, item => item.Code == "COM611");
        Assert.Contains(result.Diagnostics, item => item.Code == "COM612");
        Assert.Contains(result.Diagnostics, item => item.Code == "COM613");
        Assert.Contains(result.Diagnostics, item => item.Code == "COM614");
    }

    [Fact]
    public void RecognizesPointerWrappedSafeArrayParameter()
    {
        var api = Method("SetItems", "void", new ApiParameterAbi("items", Type("wstring"),
            ApiParameterDirection.Out, null, true, 0, null));
        var com = Function("SetItems", "VT_HRESULT",
            ParameterEvidence("items", "SAFEARRAY<VT_BSTR>*", "PARAMFLAG_FOUT"));
        var result = ComMethodAbiReconciler.Reconcile(api, com);
        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReconcilesSafeArrayInputWithoutInventingPointerIndirection()
    {
        var api = Method("SetItems", "void", new ApiParameterAbi("items", Type("wstring"),
            ApiParameterDirection.In, null, true, 0, null));
        var com = Function("SetItems", "VT_HRESULT",
            ParameterEvidence("items", "SAFEARRAY<VT_BSTR>", "PARAMFLAG_FIN"));

        var result = ComMethodAbiReconciler.Reconcile(api, com);

        Assert.True(result.IsCompatible);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void DetectsDuplicateRetvalAndNonHresultReturn()
    {
        var result = ComMethodAbiReconciler.Reconcile(Method("GetValue", "void"),
            Function("GetValue", "VT_I4", ParameterEvidence("a", "VT_I4*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL"),
                ParameterEvidence("b", "VT_I4*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL")));
        Assert.Contains(result.Diagnostics, item => item.Code == "COM603");
        Assert.Contains(result.Diagnostics, item => item.Code == "COM604");
        Assert.Contains(result.Diagnostics, item => item.Code == "COM606");
    }

    [Fact]
    public void MatchesMethodsAndPropertyAccessorsByNameAndInvocationKind()
    {
        var iid = Guid.NewGuid();
        var api = Manifest(new ApiInterface("ITest", iid.ToString(), "IUnknown", null,
            [new ApiAttribute("Name", "wstring", "getName", "setName", null)],
            [new ApiMethod("Reset", "void", null, [])]));
        var comType = new ComTypeEvidence("ITest", iid, "TKIND_INTERFACE", "",
            [new ComImplementedInterfaceEvidence("IUnknown", ComVtableLayoutResolver.IUnknownId, "TKIND_INTERFACE", "")],
            [Function("Reset", "VT_HRESULT"), FunctionWithInvocation("getName", "VT_HRESULT", "INVOKE_PROPERTYGET",
                ParameterEvidence("value", "VT_BSTR*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL")),
             FunctionWithInvocation("setName", "VT_HRESULT", "INVOKE_PROPERTYPUT",
                ParameterEvidence("value", "VT_BSTR", "PARAMFLAG_FIN"))]);
        var result = ComMethodReconciler.Reconcile(api, Evidence(comType));
        Assert.True(result.IsCompatible);
        Assert.Equal(3, result.Matches.Count);
        Assert.Equal(2, result.Matches.Count(item => item.IsPropertyAccessor));
    }

    [Fact]
    public void ReportsMissingAndAmbiguousComMethodMatches()
    {
        var iid = Guid.NewGuid();
        var api = Manifest(new ApiInterface("ITest", iid.ToString(), "IUnknown", null, [],
            [new ApiMethod("Missing", "void", null, []), new ApiMethod("Duplicate", "void", null, [])]));
        var type = new ComTypeEvidence("ITest", iid, "TKIND_INTERFACE", "", [],
            [Function("Duplicate", "VT_HRESULT"), Function("Duplicate", "VT_HRESULT")]);
        var result = ComMethodReconciler.Reconcile(api, Evidence(type));
        Assert.Contains(result.Diagnostics, item => item.Code == "COM620");
        Assert.Contains(result.Diagnostics, item => item.Code == "COM621");
    }

    private static ApiMethodAbi Method(string name, string returnType, params ApiParameterAbi[] parameters) =>
        new(name, Type(returnType), parameters, Array.Empty<DiscoveryDiagnostic>());
    private static ApiParameterAbi Parameter(string name, string type, string direction, bool optional = false) =>
        new(name, Type(type), direction == "out" ? ApiParameterDirection.Out : ApiParameterDirection.In,
            null, false, 0, null, optional);
    private static ResolvedApiType Type(string name) => name switch
    {
        "void" => new(name, ApiTypeKind.Primitive, "void", null, null),
        "long" => new(name, ApiTypeKind.Primitive, "int", null, null),
        "wstring" => new(name, ApiTypeKind.Primitive, "string", "BStr", null),
        _ => new(name, ApiTypeKind.Unknown, "object", null, null)
    };
    private static ComFunctionParameterEvidence ParameterEvidence(string name, string type, string flags) => new(name, type, flags);
    private static ComFunctionEvidence Function(string name, string returnType, params ComFunctionParameterEvidence[] parameters) =>
        new(name, 1, "FUNC_PUREVIRTUAL", 12, 3, "INVOKE_FUNC", "CC_STDCALL", returnType, "", parameters, parameters.Count(item => item.Flags.Contains("FOPT", StringComparison.Ordinal)));
    private static ComFunctionEvidence FunctionWithInvocation(string name, string returnType, string invocation, params ComFunctionParameterEvidence[] parameters) =>
        new(name, 1, "FUNC_PUREVIRTUAL", 12, 3, invocation, "CC_STDCALL", returnType, "", parameters, parameters.Count(item => item.Flags.Contains("FOPT", StringComparison.Ordinal)));
    private static ApiManifest Manifest(params ApiInterface[] interfaces) =>
        new("1.1", "test.xidl", new string('a', 64), "test", DateTimeOffset.UnixEpoch,
            new ApiNode("idl", new Dictionary<string, string>(), null, []), interfaces, [], [], [], []);
    private static ComTypeLibraryEvidence Evidence(params ComTypeEvidence[] types) =>
        new("1.3", new ComLibraryEvidence(Guid.NewGuid(), 1, 3, 0, "SYS_WIN64"), types);
}
