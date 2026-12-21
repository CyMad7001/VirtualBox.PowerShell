using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComUserDefinedTypeReferenceResolverTests
{
    [Fact]
    public void ResolvesUserDefinedReferenceByGuidRatherThanName()
    {
        var targetId = Guid.NewGuid();
        var source = Type("Source", Guid.NewGuid(), variables: [Variable("Value", new("UserDefined", "VT_USERDEFINED", "WrongName", targetId, "TKIND_ENUM"))]);
        var target = Type("ActualName", targetId, "TKIND_ENUM");
        var result = ComUserDefinedTypeReferenceResolver.Resolve(Evidence(source, target));
        Assert.Empty(result.Diagnostics);
        var reference = Assert.Single(result.References);
        Assert.Equal("WrongName", reference.Name);
        Assert.True(reference.IsResolved);
    }

    [Fact]
    public void ResolvesMissingGuidByUniqueNameAndTypeKind()
    {
        var targetId = Guid.NewGuid();
        var source = Type("Source", Guid.NewGuid(), variables: [Variable("Value", new("UserDefined", "VT_USERDEFINED", "ExistingByName", Guid.Empty, "TKIND_ENUM"))]);
        var target = Type("ExistingByName", targetId, "TKIND_ENUM");
        var result = ComUserDefinedTypeReferenceResolver.Resolve(Evidence(source, target));
        Assert.Empty(result.Diagnostics);
        var reference = Assert.Single(result.References);
        Assert.Equal(targetId, reference.TypeId);
        Assert.True(reference.IsResolved);
    }

    [Fact]
    public void RejectsAmbiguousNameFallback()
    {
        var source = Type("Source", Guid.NewGuid(), variables: [Variable("Value", new("UserDefined", "VT_USERDEFINED", "Duplicate", Guid.Empty, "TKIND_ENUM"))]);
        var first = Type("Duplicate", Guid.NewGuid(), "TKIND_ENUM");
        var second = Type("Duplicate", Guid.NewGuid(), "TKIND_ENUM");
        var result = ComUserDefinedTypeReferenceResolver.Resolve(Evidence(source, first, second));
        Assert.Contains(result.Diagnostics, item => item.Code == "COM803");
        Assert.False(Assert.Single(result.References).IsResolved);
    }

    [Fact]
    public void AcceptsInterfaceReferenceToDualDispatchType()
    {
        var id = Guid.NewGuid();
        var source = Type("Source", Guid.NewGuid(), variables: [Variable("Value", new("UserDefined", "VT_USERDEFINED", "IWidget", id, "TKIND_INTERFACE"))]);
        var dual = new ComTypeEvidence("IWidget", id, "TKIND_DISPATCH", "TYPEFLAG_FDUAL", [], [], true,
            new ComVtableInterfaceEvidence("IWidget", id, "TKIND_INTERFACE", "", [], []));
        var result = ComUserDefinedTypeReferenceResolver.Resolve(Evidence(source, dual));
        Assert.DoesNotContain(result.Diagnostics, item => item.Code == "COM805");
        Assert.True(Assert.Single(result.References).IsResolved);
    }

    [Fact]
    public void ReportsDuplicateTypeGuidsAndAmbiguousReferences()
    {
        var duplicateId = Guid.NewGuid();
        var source = Type("Source", Guid.NewGuid(), variables: [Variable("Value", new("UserDefined", "VT_USERDEFINED", "Duplicate", duplicateId, "TKIND_ENUM"))]);
        var first = Type("DuplicateA", duplicateId, "TKIND_ENUM");
        var second = Type("DuplicateB", duplicateId, "TKIND_ENUM");
        var result = ComUserDefinedTypeReferenceResolver.Resolve(Evidence(source, first, second));
        Assert.Contains(result.Diagnostics, item => item.Code == "COM801");
        Assert.Contains(result.Diagnostics, item => item.Code == "COM803");
    }

    [Fact]
    public void TraversesArrayAndAliasDescriptors()
    {
        var targetId = Guid.NewGuid();
        var nested = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY", ElementType:
            new("UserDefined", "VT_USERDEFINED", "Enum", targetId, "TKIND_ENUM"));
        var source = Type("Source", Guid.NewGuid(), variables: [Variable("Items", nested)]);
        var target = Type("Enum", targetId, "TKIND_ENUM");
        var result = ComUserDefinedTypeReferenceResolver.Resolve(Evidence(source, target));
        Assert.Empty(result.Diagnostics);
        Assert.Equal("Source.Items[]", Assert.Single(result.References).Owner);
    }

    [Theory]
    [InlineData("GUID")]
    [InlineData("DISPPARAMS")]
    [InlineData("EXCEPINFO")]
    public void AcceptsKnownPlatformAutomationRecordsWithoutLocalTypeLibraryGuids(string name)
    {
        var source = Type("Source", Guid.NewGuid(), variables:
            [Variable("Value", new("UserDefined", "VT_USERDEFINED", name, Guid.Empty, "TKIND_RECORD"))]);

        var result = ComUserDefinedTypeReferenceResolver.Resolve(Evidence(source));

        Assert.Empty(result.Diagnostics);
        var reference = Assert.Single(result.References);
        Assert.Equal(name, reference.Name);
        Assert.Null(reference.TypeId);
        Assert.Equal("TKIND_RECORD", reference.DeclaredTypeKind);
        Assert.True(reference.IsResolved);
    }

    [Fact]
    public void DoesNotAcceptPlatformAutomationNamesWithAnUnexpectedTypeKind()
    {
        var source = Type("Source", Guid.NewGuid(), variables:
            [Variable("Value", new("UserDefined", "VT_USERDEFINED", "GUID", Guid.Empty, "TKIND_ENUM"))]);

        var result = ComUserDefinedTypeReferenceResolver.Resolve(Evidence(source));

        Assert.Contains(result.Diagnostics, diagnostic => diagnostic.Code == "COM802");
        Assert.False(Assert.Single(result.References).IsResolved);
    }

    private static ComTypeLibraryEvidence Evidence(params ComTypeEvidence[] types) =>
        new("1.4", new(Guid.NewGuid(), 1, 0, 0, "SYS_WIN64"), types);
    private static ComTypeEvidence Type(string name, Guid id, string kind = "TKIND_RECORD", IReadOnlyList<ComVariableEvidence>? variables = null) =>
        new(name, id, kind, "", [], [], Variables: variables);
    private static ComVariableEvidence Variable(string name, ComTypeDescriptorEvidence descriptor) =>
        new(name, 1, "VAR_PERINSTANCE", "USERDEFINED", "", descriptor, 0);
}
