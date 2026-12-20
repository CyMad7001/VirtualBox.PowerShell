using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComSafeArrayMarshalingResolverTests
{
    [Theory]
    [InlineData("VT_BSTR", "BStr")]
    [InlineData("VT_VARIANT", "Variant")]
    [InlineData("VT_I4", "Scalar")]
    [InlineData("VT_DISPATCH", "Dispatch")]
    [InlineData("VT_UNKNOWN", "Interface")]
    public void ClassifiesKnownSafeArrayElementSubtypes(string vartype, string expected)
    {
        var result = ComSafeArrayMarshalingResolver.Resolve([new("SafeArray", "VT_SAFEARRAY", ElementType: new("Scalar", vartype))]);
        var plan = Assert.Single(result.Plans);
        Assert.Equal(expected, plan.Classification);
        Assert.Equal(vartype, plan.SafeArraySubType);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void PreservesUserDefinedEnumIdentityWithoutGuessingClrType()
    {
        var id = Guid.NewGuid();
        var descriptor = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY",
            ElementType: new("UserDefined", "VT_USERDEFINED", ReferencedTypeGuid: id, ReferencedTypeKind: "TKIND_ENUM"));
        var plan = Assert.Single(ComSafeArrayMarshalingResolver.Resolve([descriptor]).Plans);
        Assert.Equal("UserDefinedEnum", plan.Classification);
        Assert.Equal(id, plan.UserDefinedTypeGuid);
        Assert.Null(plan.SafeArraySubType);
    }

    [Fact]
    public void RejectsUnresolvedAndPointerElementTypes()
    {
        var unresolved = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY",
            ElementType: new("UserDefined", "VT_USERDEFINED"));
        var pointer = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY",
            ElementType: new("Pointer", "VT_PTR", ElementType: new("Scalar", "VT_I4")));
        var result = ComSafeArrayMarshalingResolver.Resolve([unresolved, pointer]);
        Assert.Equal(2, result.Plans.Count);
        Assert.Contains(result.Diagnostics, d => d.Code == "COM913");
        Assert.Contains(result.Plans, p => p.Classification == "UnresolvedUserDefined");
        Assert.Contains(result.Plans, p => p.Classification == "Unsupported");
    }

    [Fact]
    public void ResolvesGuidlessSafeArrayElementByUniqueNameAndTypeKind()
    {
        var descriptor = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY",
            ElementType: new("UserDefined", "VT_USERDEFINED", "IWidget", Guid.Empty, "TKIND_INTERFACE"));
        var references = new ComTypeReferenceResolution("1.4",
            [new("Widget.Items[]", "IWidget", null, "TKIND_INTERFACE", "Parameter.Element", true)], []);

        var result = ComSafeArrayMarshalingResolver.Resolve([descriptor], references);

        var plan = Assert.Single(result.Plans);
        Assert.Equal("IWidget", plan.UserDefinedTypeName);
        Assert.Equal("UserDefinedInterface", plan.Classification);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Code is "COM914" or "COM915");
    }

    [Fact]
    public void ClassifiesPointerToInterfaceSafeArrayElement()
    {
        var descriptor = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY",
            ElementType: new("Pointer", "VT_PTR", ElementType:
                new("UserDefined", "VT_USERDEFINED", "IWidget", Guid.Empty, "TKIND_INTERFACE")));
        var references = new ComTypeReferenceResolution("1.4",
            [new("Widget.Items[]", "IWidget", null, "TKIND_INTERFACE", "Parameter.Element", true)], []);

        var result = ComSafeArrayMarshalingResolver.Resolve([descriptor], references);

        Assert.Equal("UserDefinedInterface", Assert.Single(result.Plans).Classification);
        Assert.DoesNotContain(result.Diagnostics, diagnostic => diagnostic.Code is "COM913" or "COM914" or "COM915");
    }

    [Fact]
    public void ReportsMissingGuidResolutionForUserDefinedSafeArrayElement()
    {
        var id = Guid.NewGuid();
        var descriptor = SafeArrayOfUserType(id, "TKIND_ENUM");
        var references = new ComTypeReferenceResolution("1.4",
            [new("Widget.Values[]", "Value", id, "TKIND_ENUM", "Variable.Element", false)], []);
        var result = ComSafeArrayMarshalingResolver.Resolve([descriptor], references);
        Assert.Contains(result.Diagnostics, d => d.Code == "COM914");
    }

    [Fact]
    public void AcceptsResolvedGuidForUserDefinedSafeArrayElement()
    {
        var id = Guid.NewGuid();
        var descriptor = SafeArrayOfUserType(id, "TKIND_ENUM");
        var references = new ComTypeReferenceResolution("1.4",
            [new("Widget.Values[]", "Value", id, "TKIND_ENUM", "Variable.Element", true)], []);
        var result = ComSafeArrayMarshalingResolver.Resolve([descriptor], references);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code is "COM914" or "COM915");
    }

    [Fact]
    public void ReportsMissingDeclaredTypeKindForResolvedGuid()
    {
        var id = Guid.NewGuid();
        var descriptor = SafeArrayOfUserType(id, "TKIND_ENUM");
        var references = new ComTypeReferenceResolution("1.4",
            [new("Widget.Values[]", "Value", id, null, "Variable.Element", true)], []);
        var result = ComSafeArrayMarshalingResolver.Resolve([descriptor], references);
        Assert.Contains(result.Diagnostics, d => d.Code == "COM915");
    }

    [Fact]
    public void RequiresEveryReferenceToTheGuidToResolve()
    {
        var id = Guid.NewGuid();
        var descriptor = SafeArrayOfUserType(id, "TKIND_RECORD");
        var references = new ComTypeReferenceResolution("1.4",
        [
            new("Widget.First[]", "Value", id, "TKIND_RECORD", "Variable.Element", true),
            new("Widget.Second[]", "Value", id, "TKIND_RECORD", "Parameter.Element", false)
        ], []);
        var result = ComSafeArrayMarshalingResolver.Resolve([descriptor], references);
        Assert.Contains(result.Diagnostics, d => d.Code == "COM914");
    }

    [Fact]
    public void FollowsAliasTargetToUserDefinedElementIdentity()
    {
        var id = Guid.NewGuid();
        var alias = new ComTypeDescriptorEvidence("Alias", "VT_USERDEFINED",
            AliasTarget: new("UserDefined", "VT_USERDEFINED", ReferencedTypeGuid: id, ReferencedTypeKind: "TKIND_RECORD"));
        var descriptor = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY", ElementType: alias);
        var references = new ComTypeReferenceResolution("1.4",
            [new("Widget.Items[]", "Item", id, "TKIND_RECORD", "Variable.Element.Alias", true)], []);
        var result = ComSafeArrayMarshalingResolver.Resolve([descriptor], references);
        var plan = Assert.Single(result.Plans);
        Assert.Equal("UserDefinedRecord", plan.Classification);
        Assert.Equal(id, plan.UserDefinedTypeGuid);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == "COM914");
    }

    private static ComTypeDescriptorEvidence SafeArrayOfUserType(Guid id, string typeKind) =>
        new("SafeArray", "VT_SAFEARRAY",
            ElementType: new("UserDefined", "VT_USERDEFINED", ReferencedTypeGuid: id, ReferencedTypeKind: typeKind));
}
