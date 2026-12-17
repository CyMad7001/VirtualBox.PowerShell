using VirtualBox.Generator.Discovery;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComArrayShapeResolverTests
{
    [Fact]
    public void AcceptsSafeArrayWithElementTypeAndNoFixedDimensions()
    {
        var safeArray = new ComTypeDescriptorEvidence("SafeArray", "VT_SAFEARRAY", ElementType: Scalar());
        var result = ComArrayShapeResolver.Resolve(Evidence(WithVariable(safeArray)));
        Assert.Empty(result.Diagnostics);
        var shape = Assert.Single(result.Arrays);
        Assert.Equal("SAFEARRAY", shape.Kind);
        Assert.Null(shape.FixedRank);
        Assert.True(shape.IsValid);
    }

    [Fact]
    public void RejectsSafeArrayWithoutElementType()
    {
        var result = ComArrayShapeResolver.Resolve(Evidence(WithVariable(new("SafeArray", "VT_SAFEARRAY"))));
        Assert.Contains(result.Diagnostics, item => item.Code == "COM902");
        Assert.False(Assert.Single(result.Arrays).IsValid);
    }

    [Fact]
    public void ValidatesFixedCArrayDimensionsAndBounds()
    {
        var valid = new ComTypeDescriptorEvidence("CArray", "VT_CARRAY", ElementType: Scalar(),
            Dimensions: [new(3, -1), new(4, 0)]);
        var result = ComArrayShapeResolver.Resolve(Evidence(WithVariable(valid)));
        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, Assert.Single(result.Arrays).FixedRank);

        var invalid = new ComTypeDescriptorEvidence("CArray", "VT_CARRAY", ElementType: Scalar(),
            Dimensions: [new(0, 0), new(uint.MaxValue, int.MaxValue)]);
        var invalidResult = ComArrayShapeResolver.Resolve(Evidence(WithVariable(invalid)));
        Assert.Contains(invalidResult.Diagnostics, item => item.Code == "COM905");
        Assert.Contains(invalidResult.Diagnostics, item => item.Code == "COM906");
    }

    [Fact]
    public void RejectsCArrayWithoutDimensions()
    {
        var result = ComArrayShapeResolver.Resolve(Evidence(WithVariable(new("CArray", "VT_CARRAY", ElementType: Scalar()))));
        Assert.Contains(result.Diagnostics, item => item.Code == "COM904");
    }

    private static ComTypeDescriptorEvidence Scalar() => new("Scalar", "VT_I4");
    private static ComTypeEvidence WithVariable(ComTypeDescriptorEvidence descriptor) =>
        new("Holder", Guid.NewGuid(), "TKIND_RECORD", "", [], [], Variables: [new("Items", 1, "VAR_PERINSTANCE", "ARRAY", "", descriptor, 0)]);
    private static ComTypeLibraryEvidence Evidence(ComTypeEvidence type) =>
        new("1.4", new(Guid.NewGuid(), 1, 0, 0, "SYS_WIN64"), [type]);
}
