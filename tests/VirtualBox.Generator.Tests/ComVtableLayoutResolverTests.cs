using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComVtableLayoutResolverTests
{
    [Fact]
    public void ResolvesIUnknownRootAndDeclaredSlots()
    {
        var item = Interface("IVm", Guid.NewGuid(), [Ref("IUnknown", ComVtableLayoutResolver.IUnknownId, "TKIND_INTERFACE")],
            [Function("Launch", 1, 3, 12), Function("PowerDown", 2, 4, 16)]);
        var result = ComVtableLayoutResolver.Resolve(Evidence(item));
        var layout = Assert.Single(result.Interfaces);
        Assert.True(layout.IsComplete);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, layout.Slots.Select(slot => slot.Slot));
        Assert.Equal("Launch", layout.Slots[3].Name);
        Assert.True(layout.Slots[0].IsRuntimeBaseMethod);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void CarriesInheritedSlotsIntoDerivedInterface()
    {
        var baseId = Guid.NewGuid();
        var baseType = Interface("IBase", baseId, [Ref("IUnknown", ComVtableLayoutResolver.IUnknownId, "TKIND_INTERFACE")],
            [Function("Open", 1, 3, 12)]);
        var derived = Interface("IDerived", Guid.NewGuid(), [Ref("IBase", baseId, "TKIND_INTERFACE")],
            [Function("Close", 2, 4, 16)]);
        var result = ComVtableLayoutResolver.Resolve(Evidence(baseType, derived));
        var layout = Assert.Single(result.Interfaces, item => item.Name == "IDerived");
        Assert.True(layout.IsComplete);
        Assert.Equal("Open", layout.Slots[3].Name);
        Assert.True(layout.Slots[3].IsInherited);
        Assert.Equal("Close", layout.Slots[4].Name);
        Assert.False(layout.Slots[4].IsInherited);
    }

    [Fact]
    public void UsesSevenSlotsForIDispatchRoot()
    {
        var item = Interface("IAutomation", Guid.NewGuid(), [Ref("IDispatch", ComVtableLayoutResolver.IDispatchId, "TKIND_INTERFACE")],
            [Function("Execute", 1, 7, 28)]);
        var layout = Assert.Single(ComVtableLayoutResolver.Resolve(Evidence(item)).Interfaces);
        Assert.True(layout.IsComplete);
        Assert.Equal("Invoke", layout.Slots[6].Name);
        Assert.Equal("Execute", layout.Slots[7].Name);
    }

    [Fact]
    public void ReportsDuplicateSlotWithoutOverwritingBaseMethod()
    {
        var item = Interface("IVm", Guid.NewGuid(), [Ref("IUnknown", ComVtableLayoutResolver.IUnknownId, "TKIND_INTERFACE")],
            [Function("Invalid", 1, 2, 8)]);
        var result = ComVtableLayoutResolver.Resolve(Evidence(item));
        var layout = Assert.Single(result.Interfaces);
        Assert.False(layout.IsComplete);
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM408");
        Assert.Equal("Release", layout.Slots[2].Name);
    }

    [Fact]
    public void ReportsUnknownBaseAndDoesNotInventItsSlots()
    {
        var item = Interface("IChild", Guid.NewGuid(), [Ref("IMissing", Guid.NewGuid(), "TKIND_INTERFACE")],
            [Function("Call", 1, 3, 12)]);
        var layout = Assert.Single(ComVtableLayoutResolver.Resolve(Evidence(item)).Interfaces);
        Assert.False(layout.IsComplete);
        Assert.Contains(layout.Diagnostics, diagnostic => diagnostic.Code == "COM405");
    }

    [Fact]
    public void ReportsInheritanceCycles()
    {
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var first = Interface("IFirst", firstId, [Ref("ISecond", secondId, "TKIND_INTERFACE")], []);
        var second = Interface("ISecond", secondId, [Ref("IFirst", firstId, "TKIND_INTERFACE")], []);
        var result = ComVtableLayoutResolver.Resolve(Evidence(first, second));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM403");
        Assert.All(result.Interfaces, layout => Assert.False(layout.IsComplete));
    }

    [Fact]
    public void ResolvesDualDispatchInterfaceThroughItsAssociatedVtableView()
    {
        var iid = Guid.NewGuid();
        var vtable = new ComVtableInterfaceEvidence("IAutomationVtbl", iid, "TKIND_INTERFACE", "",
            [Ref("IUnknown", ComVtableLayoutResolver.IUnknownId, "TKIND_INTERFACE")],
            [Function("Execute", 1, 3, 12)]);
        var dual = new ComTypeEvidence("IAutomation", iid, "TKIND_DISPATCH", "TYPEFLAG_FDUAL", [], [], true, vtable);
        var layout = Assert.Single(ComVtableLayoutResolver.Resolve(Evidence(dual)).Interfaces);
        Assert.False(layout.IsDispatchOnly);
        Assert.True(layout.IsComplete);
        Assert.Equal("Execute", layout.Slots[3].Name);
    }

    [Fact]
    public void DoesNotTreatDualInterfaceWithMismatchedVtableIidAsComplete()
    {
        var dual = new ComTypeEvidence("IAutomation", Guid.NewGuid(), "TKIND_DISPATCH", "TYPEFLAG_FDUAL", [], [], true,
            new ComVtableInterfaceEvidence("IAutomationVtbl", Guid.NewGuid(), "TKIND_INTERFACE", "", [], []));
        var result = ComVtableLayoutResolver.Resolve(Evidence(dual));
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM409");
        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM410");
        Assert.False(Assert.Single(result.Interfaces).IsComplete);
    }

    [Fact]
    public void IgnoresGuidlessNonInterfaceTypesWhenBuildingVtableGraph()
    {
        var record = new ComTypeEvidence("GUID", Guid.Empty, "TKIND_RECORD", "", [], [],
            InstanceSizeBytes: 16, AlignmentBytes: 4);

        var result = ComVtableLayoutResolver.Resolve(Evidence(record));

        Assert.Empty(result.Interfaces);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void UsesIErrorInfoRuntimeBaseSlots()
    {
        var item = Interface("IVirtualBoxErrorInfo", Guid.NewGuid(),
            [Ref("IErrorInfo", ComVtableLayoutResolver.IErrorInfoId, "TKIND_INTERFACE")],
            [Function("GetCode", 1, 8, 32)]);

        var layout = Assert.Single(ComVtableLayoutResolver.Resolve(Evidence(item)).Interfaces);

        Assert.True(layout.IsComplete);
        Assert.Equal("GetHelpContext", layout.Slots[7].Name);
        Assert.Equal("GetCode", layout.Slots[8].Name);
    }

    [Fact]
    public void ReaderLoadsInspectorSchema14Json()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vbox-com-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """
        {
          "schemaVersion": "1.4",
          "library": { "guid": "d7569351-1750-46f0-936e-bd127d5bc264", "majorVersion": 1, "minorVersion": 3, "lcid": 0, "systemKind": "SYS_WIN32" },
          "types": [{
            "name": "IVm", "guid": "11111111-1111-1111-1111-111111111111", "typeKind": "TKIND_INTERFACE", "typeFlags": "", "instanceSizeBytes": 0, "alignmentBytes": 1, "variables": [{ "name": "Count", "memberId": 2, "variableKind": "VAR_PERINSTANCE", "type": "VT_I4", "flags": "", "typeDescriptor": { "kind": "Scalar", "varType": "VT_I4" }, "fieldOffsetBytes": 8 }],
            "implementedInterfaces": [{ "name": "IUnknown", "guid": "00000000-0000-0000-C000-000000000046", "typeKind": "TKIND_INTERFACE", "flags": "" }],
            "functions": [{ "name": "Launch", "memberId": 1, "functionKind": "FUNC_VIRTUAL", "invocationKind": "INVOKE_FUNC", "callingConvention": "CC_STDCALL", "returnType": "VT_HRESULT", "typeDescriptor": { "kind": "Pointer", "varType": "VT_PTR", "elementType": { "kind": "UserDefined", "varType": "VT_USERDEFINED", "referencedTypeName": "IVm", "referencedTypeGuid": "11111111-1111-1111-1111-111111111111", "referencedTypeKind": "TKIND_INTERFACE" } }, "flags": "", "parameters": [], "vtableOffsetBytes": 12, "vtableSlot": 3, "optionalParameterCount": 0, "statusCodes": [] }]
          }]
        }
        """);
        try
        {
            var evidence = ComTypeLibraryEvidenceReader.Read(path);
            var layout = Assert.Single(ComVtableLayoutResolver.Resolve(evidence).Interfaces);
            Assert.Equal("IVm", layout.Name);
            Assert.Equal("Launch", layout.Slots[3].Name);
            var function = Assert.Single(evidence.Types[0].Functions);
            Assert.Equal("Pointer", function.TypeDescriptor!.Kind);
            Assert.Equal("IVm", function.TypeDescriptor.ElementType!.ReferencedTypeName);
            var variable = Assert.Single(evidence.Types[0].Variables!);
            Assert.Equal(8, variable.FieldOffsetBytes);
            Assert.Equal("VT_I4", variable.TypeDescriptor!.VarType);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReaderRejectsUnsupportedInventorySchema()
    {
        var path = Path.Combine(Path.GetTempPath(), $"vbox-com-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{\"schemaVersion\":\"1.1\"}");
        try { Assert.Throws<NotSupportedException>(() => ComTypeLibraryEvidenceReader.Read(path)); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void LeavesDispatchOnlyInterfacesWithoutInventedVtable()
    {
        var item = new ComTypeEvidence("IDispatchOnly", Guid.NewGuid(), "TKIND_DISPATCH", "", [], []);
        var layout = Assert.Single(ComVtableLayoutResolver.Resolve(Evidence(item)).Interfaces);
        Assert.True(layout.IsDispatchOnly);
        Assert.Empty(layout.Slots);
    }

    private static ComTypeLibraryEvidence Evidence(params ComTypeEvidence[] types) =>
        new("1.3", new ComLibraryEvidence(Guid.NewGuid(), 1, 3, 0, "SYS_WIN32"), types);

    private static ComTypeEvidence Interface(string name, Guid id,
        IReadOnlyList<ComImplementedInterfaceEvidence> bases, IReadOnlyList<ComFunctionEvidence> functions) =>
        new(name, id, "TKIND_INTERFACE", "", bases, functions);

    private static ComImplementedInterfaceEvidence Ref(string name, Guid id, string kind) => new(name, id, kind, "IMPLTYPEFLAG_FDEFAULT");
    private static ComFunctionEvidence Function(string name, int memid, int slot, int offset) =>
        new(name, memid, "FUNC_VIRTUAL", offset, slot);
}
