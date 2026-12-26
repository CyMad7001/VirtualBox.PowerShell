using System;
using System.Runtime.CompilerServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMediumStorageTests
{
    private static VirtualBoxMedium CreateUninitializedMedium() =>
        (VirtualBoxMedium)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMedium));

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CreateBaseStorageRejectsNonPositiveLogicalSize(long logicalSize)
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentOutOfRangeException>(() => medium.CreateBaseStorage(logicalSize));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ResizeRejectsNonPositiveLogicalSize(long logicalSize)
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentOutOfRangeException>(() => medium.Resize(logicalSize));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MoveToRejectsBlankDestination(string? location)
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.MoveTo(location!));
    }
}
