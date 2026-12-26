using System;
using System.Runtime.CompilerServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMediumStorageTests
{
    private static VirtualBoxMedium CreateUninitializedMedium() =>
        (VirtualBoxMedium)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMedium));

    [Fact]
    public void LockReadAndLockWriteReturnDisposableMediumLockHandles()
    {
        Assert.Equal(typeof(VirtualBoxMediumLock), typeof(VirtualBoxMedium).GetMethod(nameof(VirtualBoxMedium.LockRead))!.ReturnType);
        Assert.Equal(typeof(VirtualBoxMediumLock), typeof(VirtualBoxMedium).GetMethod(nameof(VirtualBoxMedium.LockWrite))!.ReturnType);
    }

    [Fact]
    public void CreateBaseStorageAcceptsPowerShellFriendlyStringArrayVariants()
    {
        var method = typeof(VirtualBoxMedium).GetMethod(nameof(VirtualBoxMedium.CreateBaseStorage));
        Assert.NotNull(method);
        Assert.Equal(typeof(string[]), method!.GetParameters()[1].ParameterType);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CreateBaseStorageRejectsNonPositiveLogicalSize(long logicalSize)
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentOutOfRangeException>(() => medium.CreateBaseStorage(logicalSize));
    }

    [Theory]
    [InlineData("UnknownVariant")]
    [InlineData("Fixed,Diff")]
    public void CreateBaseStorageRejectsUnsupportedVariantNames(string variant)
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.CreateBaseStorage(1024, new[] { variant }));
    }

    [Fact]
    public void CreateBaseStorageWithVariantsRejectsUndefinedEnumValues()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentOutOfRangeException>(() => medium.CreateBaseStorageWithVariants(1024, new[] { (VirtualBoxMediumVariant)12345 }));
    }

    [Fact]
    public void CreateDiffStorageRejectsNullTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentNullException>(() => medium.CreateDiffStorage(null!));
    }

    [Fact]
    public void CreateDiffStorageRejectsTheSameMediumAsTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.CreateDiffStorage(medium));
    }

    [Fact]
    public void CreateDiffStorageRejectsUnsupportedVariantNamesBeforeComInvocation()
    {
        var medium = CreateUninitializedMedium();
        var target = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.CreateDiffStorage(target, new[] { "UnknownVariant" }));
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
