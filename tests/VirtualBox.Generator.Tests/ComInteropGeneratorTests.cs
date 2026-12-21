using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using VirtualBox.Generator.Discovery;
using VirtualBox.Generator.Generation;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComInteropGeneratorTests
{
    [Fact]
    public void GeneratesCallableInterfacesInVerifiedVtableOrderAndCompiles()
    {
        var fixture = CreateFixture();
        Assert.True(fixture.Layouts.Interfaces.Single().IsComplete);
        Assert.True(fixture.Methods.IsCompatible);

        var source = ComInteropGenerator.Generate(fixture.Manifest, fixture.Evidence,
            fixture.Layouts, fixture.Methods, isCompatible: true, "VirtualBox.Interop.Tests");

        Assert.Contains("[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]", source);
        Assert.Contains("int GetValue([Out] out int result);", source);
        Assert.Contains("int UseBuffer([In] IntPtr buffer);", source);
        Assert.Contains("int CreateMachines([In] IntPtr groups, [Out] out IntPtr machines);", source);
        Assert.Contains("public enum TestMode : int", source);
        Assert.Contains("[Guid(\"1CF2B120-547D-101B-8E65-08002B2BD119\")]", source);
        Assert.Contains("int GetHelpContext([Out] out uint pdwHelpContext);", source);
        Assert.Contains("public static ITest CreateVirtualBox()", source);
        Assert.Contains("Marshal.ReleaseComObject(instance)", source);
        Assert.DoesNotContain("Marshal.FinalReleaseComObject", source);
        Assert.True(source.IndexOf("int GetValue(", StringComparison.Ordinal) < source.IndexOf("int UseBuffer(", StringComparison.Ordinal));
        Assert.True(source.IndexOf("int UseBuffer(", StringComparison.Ordinal) < source.IndexOf("int CreateMachines(", StringComparison.Ordinal));

        AssertGeneratedSourceCompiles(source);
    }

    [Fact]
    public void DoesNotEmitLocalServiceCoclassesInThePublicFactory()
    {
        var fixture = CreateFixture();
        var serviceCoclass = new ApiCoclass("VirtualBoxSDS", Guid.NewGuid().ToString("D"), "virtualbox.org",
            "VirtualBox System Service", Guid.NewGuid().ToString("D"), "VBoxSVC", "LocalService",
            new[] { new ApiCoclassInterface("IVirtualBoxSDS", true) });
        var manifest = fixture.Manifest with
        {
            Coclasses = fixture.Manifest.Coclasses.Append(serviceCoclass).ToArray()
        };

        var source = ComInteropGenerator.Generate(manifest, fixture.Evidence, fixture.Layouts,
            fixture.Methods, isCompatible: true, "VirtualBox.Interop.Tests");

        Assert.Contains("CreateVirtualBox()", source);
        Assert.DoesNotContain("CreateVirtualBoxSDS()", source);
    }

    [Fact]
    public void RefusesGenerationWhenReconciliationIsNotCompatible()
    {
        var fixture = CreateFixture();
        var exception = Assert.Throws<InvalidOperationException>(() =>
            ComInteropGenerator.Generate(fixture.Manifest, fixture.Evidence, fixture.Layouts,
                fixture.Methods, isCompatible: false));

        Assert.Contains("not compatible", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static void AssertGeneratedSourceCompiles(string source)
    {
        var trustedAssemblies = (string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES");
        Assert.False(string.IsNullOrWhiteSpace(trustedAssemblies));
        var references = trustedAssemblies!.Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("GeneratedVirtualBoxInterop",
            new[] { CSharpSyntaxTree.ParseText(source) }, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
    }

    private static Fixture CreateFixture()
    {
        var libraryId = Guid.Parse("d7569351-1750-46f0-936e-bd127d5bc264");
        var interfaceId = Guid.Parse("a3f6d4b5-4b5c-4b6d-8e9f-010203040506");
        var classId = Guid.Parse("b1a7a4f2-47b9-4a1e-82b2-07ccd5323c3f");
        var unknownId = ComVtableLayoutResolver.IUnknownId;

        var getValue = Function("GetValue", 1, 3,
            new ComFunctionParameterEvidence("result", "VT_I4*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL",
                Pointer(new ComTypeDescriptorEvidence("Scalar", "VT_I4"))));
        var useBuffer = Function("UseBuffer", 2, 4,
            new ComFunctionParameterEvidence("buffer", "VT_UI1*", "PARAMFLAG_FIN",
                Pointer(new ComTypeDescriptorEvidence("Scalar", "VT_UI1"))));
        var safeArray = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY", ElementType:
            new ComTypeDescriptorEvidence("Scalar", "VT_BSTR"));
        var interfaceElement = Pointer(new ComTypeDescriptorEvidence("UserDefined", "VT_USERDEFINED",
            "IMachine", Guid.Parse("f0e1d2c3-b4a5-4678-9012-3456789abcde"), "TKIND_DISPATCH"));
        var outputArray = Function("CreateMachines", 3, 5,
            new ComFunctionParameterEvidence("groups", "SAFEARRAY<VT_BSTR>", "PARAMFLAG_FIN", safeArray),
            new ComFunctionParameterEvidence("machines", "SAFEARRAY<USERDEFINED:IMachine*>*", "PARAMFLAG_FOUT, PARAMFLAG_FRETVAL",
                Pointer(new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY", ElementType: interfaceElement))));

        var interfaceType = new ComTypeEvidence("ITest", interfaceId, "TKIND_INTERFACE", string.Empty,
            new[] { new ComImplementedInterfaceEvidence("IUnknown", unknownId, "TKIND_INTERFACE", string.Empty) },
            new[] { getValue, useBuffer, outputArray }, IsDualInterface: false, VtableInterface: null,
            InstanceSizeBytes: 0, AlignmentBytes: 8, Variables: Array.Empty<ComVariableEvidence>());
        var coclassType = new ComTypeEvidence("VirtualBox", classId, "TKIND_COCLASS", string.Empty,
            new[] { new ComImplementedInterfaceEvidence("ITest", interfaceId, "TKIND_INTERFACE", "IMPLTYPEFLAG_FDEFAULT") },
            Array.Empty<ComFunctionEvidence>(), IsDualInterface: false, VtableInterface: null,
            InstanceSizeBytes: 0, AlignmentBytes: 8, Variables: Array.Empty<ComVariableEvidence>());
        var evidence = new ComTypeLibraryEvidence("1.4",
            new ComLibraryEvidence(libraryId, 1, 3, 0, "SYS_WIN64"), new[] { interfaceType, coclassType });

        var apiInterface = new ApiInterface("ITest", interfaceId.ToString("D"), "IUnknown", null,
            Array.Empty<ApiAttribute>(), new[] { new ApiMethod("GetValue", "long", null, Array.Empty<ApiParameter>()) });
        var enumType = new ApiEnum("TestMode", new[]
        {
            new ApiEnumValue("Disabled", "0", null),
            new ApiEnumValue("Enabled", "1", null)
        });
        var coclass = new ApiCoclass("VirtualBox", classId.ToString("D"), null, null, null, null, null,
            new[] { new ApiCoclassInterface("ITest", true) });
        var manifest = new ApiManifest("1.6", "VirtualBox.xidl", new string('0', 64), "7.2.24",
            DateTimeOffset.UnixEpoch, new ApiNode("library", new Dictionary<string, string>(), null, Array.Empty<ApiNode>()),
            new[] { apiInterface }, new[] { enumType }, Array.Empty<ApiStruct>(), Array.Empty<ApiConstant>(),
            Array.Empty<DiscoveryDiagnostic>())
        {
            Library = new ApiLibrary("VirtualBox", libraryId.ToString("D"), "1.3"),
            Coclasses = new[] { coclass }
        };

        var layouts = ComVtableLayoutResolver.Resolve(evidence);
        var methods = ComMethodReconciler.Reconcile(manifest, evidence);
        return new Fixture(manifest, evidence, layouts, methods);
    }

    private static ComFunctionEvidence Function(string name, int memberId, int slot,
        params ComFunctionParameterEvidence[] parameters) =>
        new(name, memberId, "FUNC_PUREVIRTUAL", slot * 8, slot, "INVOKE_FUNC", "CC_STDCALL",
            "VT_HRESULT", null, parameters, 0, Array.Empty<int>(), new ComTypeDescriptorEvidence("Scalar", "VT_HRESULT"));

    private static ComTypeDescriptorEvidence Pointer(ComTypeDescriptorEvidence element) =>
        new("Pointer", "VT_PTR", ElementType: element);

    private sealed record Fixture(ApiManifest Manifest, ComTypeLibraryEvidence Evidence,
        ComVtableLayoutResolution Layouts, ComMethodReconciliation Methods);
}
