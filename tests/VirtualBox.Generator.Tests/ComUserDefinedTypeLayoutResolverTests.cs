using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComUserDefinedTypeLayoutResolverTests
{
    [Fact]
    public void ResolvesRecordFieldOffsetsAndStorageSizes()
    {
        var type = Type("TRecord", "TKIND_RECORD", 16, 8,
            Field("Id", 0, Scalar("VT_I4")), Field("Timestamp", 8, Scalar("VT_I8")));
        var result = ComUserDefinedTypeLayoutResolver.Resolve(Evidence(type));
        var layout = Assert.Single(result.Types);
        Assert.True(layout.IsComplete);
        Assert.Equal(new[] { ("Id", 0, 4), ("Timestamp", 8, 8) },
            layout.Fields.Select(field => (field.Name, field.OffsetBytes, field.SizeBytes)));
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void ReportsOverlappingAndOutOfBoundsRecordFields()
    {
        var type = Type("TBadRecord", "TKIND_RECORD", 16, 4,
            Field("First", 0, Scalar("VT_I4")), Field("Overlap", 2, Scalar("VT_I4")),
            Field("Outside", 15, Scalar("VT_I4")));
        var result = ComUserDefinedTypeLayoutResolver.Resolve(Evidence(type));
        Assert.False(Assert.Single(result.Types).IsComplete);
        Assert.Contains(result.Diagnostics, item => item.Code == "COM704");
        Assert.Contains(result.Diagnostics, item => item.Code == "COM703");
    }

    [Fact]
    public void AllowsUnionMembersToShareStorage()
    {
        var type = Type("TUnion", "TKIND_UNION", 8, 8,
            Field("AsInteger", 0, Scalar("VT_I4")), Field("AsDouble", 0, Scalar("VT_R8")));
        var layout = Assert.Single(ComUserDefinedTypeLayoutResolver.Resolve(Evidence(type)).Types);
        Assert.True(layout.IsComplete);
        Assert.Equal(2, layout.Fields.Count);
    }

    [Fact]
    public void RetainsEnumConstantValues()
    {
        var type = Type("TState", "TKIND_ENUM", 4, 4,
            new ComVariableEvidence("Ready", 0, "VAR_CONST", "VT_I4", "", Scalar("VT_I4"), ConstantValue: "1"),
            new ComVariableEvidence("Stopped", 1, "VAR_CONST", "VT_I4", "", Scalar("VT_I4"), ConstantValue: "2"));
        var layout = Assert.Single(ComUserDefinedTypeLayoutResolver.Resolve(Evidence(type)).Types);
        Assert.True(layout.IsComplete);
        Assert.Equal(new[] { ("Ready", "1"), ("Stopped", "2") }, layout.EnumConstants.Select(item => (item.Name, item.Value)));
    }

    [Fact]
    public void ReportsMissingEnumVariableKindWithoutThrowing()
    {
        var type = Type("TInvalidEnum", "TKIND_ENUM", 4, 4,
            new ComVariableEvidence("Ready", 0, null!, "VT_INT", "", Scalar("VT_INT"), ConstantValue: "1"));

        var result = ComUserDefinedTypeLayoutResolver.Resolve(Evidence(type));

        Assert.False(Assert.Single(result.Types).IsComplete);
        Assert.Contains(result.Diagnostics, item => item.Code == "COM706");
    }

    [Fact]
    public void UsesTypeLibraryPointerWidthForPointerFields()
    {
        var pointer = new ComTypeDescriptorEvidence("Pointer", "VT_PTR", ElementType: Scalar("VT_I4"));
        var type = Type("TPointerRecord", "TKIND_RECORD", 8, 8, Field("Value", 0, pointer));
        var layout = Assert.Single(ComUserDefinedTypeLayoutResolver.Resolve(Evidence(type, "SYS_WIN64")).Types);
        Assert.True(layout.IsComplete);
        Assert.Equal(8, layout.Fields[0].SizeBytes);
    }

    [Fact]
    public void ReportsUnknownUserDefinedFieldIdentity()
    {
        var descriptor = new ComTypeDescriptorEvidence("UserDefined", "VT_USERDEFINED", "Missing", Guid.NewGuid(), "TKIND_RECORD");
        var type = Type("TRecord", "TKIND_RECORD", 8, 4, Field("Nested", 0, descriptor));
        var result = ComUserDefinedTypeLayoutResolver.Resolve(Evidence(type));
        Assert.Contains(result.Diagnostics, item => item.Code == "COM705");
    }

    private static ComTypeLibraryEvidence Evidence(ComTypeEvidence type, string systemKind = "SYS_WIN64") =>
        new("1.4", new ComLibraryEvidence(Guid.NewGuid(), 1, 3, 0, systemKind), [type]);

    private static ComTypeEvidence Type(string name, string kind, int size, int alignment, params ComVariableEvidence[] variables) =>
        new(name, Guid.NewGuid(), kind, "", [], [], InstanceSizeBytes: size, AlignmentBytes: alignment, Variables: variables);

    private static ComVariableEvidence Field(string name, int offset, ComTypeDescriptorEvidence descriptor) =>
        new(name, 0, "VAR_PERINSTANCE", descriptor.VarType, "", descriptor, offset);

    private static ComTypeDescriptorEvidence Scalar(string type) => new("Scalar", type);
}
