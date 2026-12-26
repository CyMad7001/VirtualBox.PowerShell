using System;
using System.Runtime.CompilerServices;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMediumStorageTests
{
    private static VirtualBoxMedium CreateUninitializedMedium() =>
        (VirtualBoxMedium)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMedium));

    private static VirtualBoxMedium CreateUninitializedMedium(string interopNamespace)
    {
        var medium = CreateUninitializedMedium();
        typeof(VirtualBoxMedium).GetField("_interopNamespace", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(medium, interopNamespace);
        typeof(VirtualBoxMedium).GetField("_rawObject", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(medium, new object());
        return medium;
    }

    [Fact]
    public void IsDisposedReflectsWhetherTheRawComReferenceHasBeenReleased()
    {
        var medium = CreateUninitializedMedium();
        Assert.True(medium.IsDisposed);

        typeof(VirtualBoxMedium).GetField("_rawObject", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(medium, new object());
        Assert.False(medium.IsDisposed);
    }

    [Fact]
    public void ConstructorRejectsUnknownReleaseNamespace()
    {
        Assert.Throws<NotSupportedException>(() => new VirtualBoxMedium(new object(), "VirtualBox.Interop.Unknown"));
    }

    [Fact]
    public void ConstructorRejectsObjectMissingSelectedReleaseInterface()
    {
        Assert.Throws<ArgumentException>(() => new VirtualBoxMedium(new object(), "VirtualBox.Interop.V7_2_24"));
    }

    [Fact]
    public void LockReadAndLockWriteReturnDisposableMediumLockHandles()
    {
        Assert.Equal(typeof(VirtualBoxMediumLock), typeof(VirtualBoxMedium).GetMethod(nameof(VirtualBoxMedium.LockRead))!.ReturnType);
        Assert.Equal(typeof(VirtualBoxMediumLock), typeof(VirtualBoxMedium).GetMethod(nameof(VirtualBoxMedium.LockWrite))!.ReturnType);
    }

    [Theory]
    [InlineData("VirtualBox.Interop.V6_1_4", false)]
    [InlineData("VirtualBox.Interop.V7_0_6", true)]
    [InlineData("VirtualBox.Interop.V7_1_8", true)]
    [InlineData("VirtualBox.Interop.V7_2_24", true)]
    public void SupportsMergeToIsReleaseAware(string interopNamespace, bool expected)
    {
        var medium = CreateUninitializedMedium(interopNamespace);
        Assert.Equal(expected, medium.SupportsMergeTo);
    }

    [Fact]
    public void MergeToRejectsTheVirtualBox61ProfileBeforeComInvocation()
    {
        var source = CreateUninitializedMedium("VirtualBox.Interop.V6_1_4");
        var target = CreateUninitializedMedium("VirtualBox.Interop.V6_1_4");

        var exception = Assert.Throws<NotSupportedException>(() => source.MergeTo(target));
        Assert.Contains("6.1.50", exception.Message);
    }

    [Fact]
    public void MergeToRejectsNullTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentNullException>(() => medium.MergeTo(null!));
    }

    [Fact]
    public void MergeToRejectsTheSameMediumAsTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.MergeTo(medium));
    }

    [Fact]
    public void MergeToIsPresentWithTheExpectedPointerAbiInEverySupportedRelease()
    {
        AssertMergeSignature<VirtualBox.Interop.V6_1_4.IMedium>();
        AssertMergeSignature<VirtualBox.Interop.V7_0_6.IMedium>();
        AssertMergeSignature<VirtualBox.Interop.V7_1_8.IMedium>();
        AssertMergeSignature<VirtualBox.Interop.V7_2_24.IMedium>();
    }

    private static void AssertMergeSignature<TMedium>()
    {
        var method = typeof(TMedium).GetMethod("MergeTo");
        Assert.NotNull(method);
        var parameters = method!.GetParameters();
        Assert.Equal(typeof(IntPtr), parameters[0].ParameterType);
        Assert.Equal(typeof(IntPtr).MakeByRefType(), parameters[1].ParameterType);
        Assert.Equal(typeof(int), method.ReturnType);
    }

    [Fact]
    public void CloneToRejectsNullTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentNullException>(() => medium.CloneTo(null!));
    }

    [Fact]
    public void CloneToRejectsTheSameMediumAsTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.CloneTo(medium));
    }

    [Fact]
    public void CloneToRejectsTheTargetAsItsParent()
    {
        var medium = CreateUninitializedMedium();
        var target = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.CloneTo(target, parent: target));
    }

    [Fact]
    public void CloneToRejectsUnsupportedVariantNamesBeforeComInvocation()
    {
        var medium = CreateUninitializedMedium();
        var target = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.CloneTo(target, new[] { "UnknownVariant" }));
    }

    [Fact]
    public void CloneToBaseRejectsNullTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentNullException>(() => medium.CloneToBase(null!));
    }

    [Fact]
    public void CloneToBaseRejectsTheSameMediumAsTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.CloneToBase(medium));
    }

    [Fact]
    public void CloneToBaseWithVariantsRejectsUndefinedEnumValues()
    {
        var medium = CreateUninitializedMedium();
        var target = CreateUninitializedMedium();
        Assert.Throws<ArgumentOutOfRangeException>(() => medium.CloneToBaseWithVariants(target, new[] { (VirtualBoxMediumVariant)12345 }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void ResizeAndCloneToRejectsNonPositiveLogicalSize(long logicalSize)
    {
        var medium = CreateUninitializedMedium();
        var target = CreateUninitializedMedium();
        Assert.Throws<ArgumentOutOfRangeException>(() => medium.ResizeAndCloneTo(target, logicalSize));
    }

    [Fact]
    public void ResizeAndCloneToRejectsTheSameMediumAsTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentException>(() => medium.ResizeAndCloneTo(medium, 1024));
    }

    [Fact]
    public void ResizeAndCloneToRejectsNullTarget()
    {
        var medium = CreateUninitializedMedium();
        Assert.Throws<ArgumentNullException>(() => medium.ResizeAndCloneTo(null!, 1024));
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
