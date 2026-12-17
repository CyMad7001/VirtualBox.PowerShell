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
        var unresolved = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY", ElementType: new("UserDefined", "VT_USERDEFINED"));
        var pointer = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY", ElementType: new("Pointer", "VT_PTR", ElementType: new("Scalar", "VT_I4")));
        var result = ComSafeArrayMarshalingResolver.Resolve([unresolved, pointer]);
        Assert.Equal(2, result.Plans.Count);
        Assert.Contains(result.Diagnostics, d => d.Code == "COM913");
        Assert.Contains(result.Plans, p => p.Classification == "UnresolvedUserDefined");
        Assert.Contains(result.Plans, p => p.Classification == "Unsupported");
    }

}
