using System;
using System.Runtime.InteropServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComInterfaceReferenceTests
{
    [Fact]
    public void GetInterfacePointerRejectsNullInstance()
    {
        Assert.Throws<ArgumentNullException>(() => ComObjectMarshaller.GetInterfacePointer(null!, typeof(ITestComObject)));
    }

    [Fact]
    public void GetInterfacePointerRequiresAnInterfaceType()
    {
        Assert.Throws<ArgumentException>(() => ComObjectMarshaller.GetInterfacePointer(new object(), typeof(object)));
    }

    [Fact]
    public void GetInterfacePointerReturnsAnOwnedTypedReference()
    {
        if (!OperatingSystem.IsWindows()) return;

        var instance = new TestComObject("typed-interface-pointer");
        var pointer = ComObjectMarshaller.GetInterfacePointer(instance, typeof(ITestComObject));
        using var typed = ComObjectLease<ITestComObject>.FromOwnedIUnknown(pointer);

        Assert.Equal("typed-interface-pointer", typed.Value.Value);
    }

    [Fact]
    public void FromOwnedIUnknownRejectsNullBeforePlatformCheck()
    {
        Assert.Throws<ArgumentException>(() => ComObjectLease<ITestComObject>.FromOwnedIUnknown(IntPtr.Zero));
    }

    [Fact]
    public void FromObjectRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => ComObjectLease<ITestComObject>.FromObject(null!));
    }

    [Fact]
    public void FromObjectReturnsAnIndependentlyOwnedTypedLease()
    {
        if (!OperatingSystem.IsWindows()) return;

        var instance = new TestComObject("factory-query-interface");
        using var typed = ComObjectLease<ITestComObject>.FromObject(instance);

        Assert.Equal("factory-query-interface", typed.Value.Value);
    }

    [Fact]
    public void QueryInterfaceRequiresAnInterfaceType()
    {
        var exception = Assert.Throws<ArgumentException>(
            () => ComInterfaceReference.GetInterfaceId<TestComObject>());
        Assert.Contains("must be an interface", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void QueryInterfaceRequiresAnExplicitGuid()
    {
        var exception = Assert.Throws<ArgumentException>(
            () => ComInterfaceReference.GetInterfaceId<IInterfaceWithoutGuid>());
        Assert.Contains("GuidAttribute", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void QueryInterfaceReturnsTheExplicitInterfaceGuid()
    {
        Assert.Equal(
            new Guid("7D5E6B42-4B6A-4E5D-8F7C-2A4E6D8B1F20"),
            ComInterfaceReference.GetInterfaceId<ITestComObject>());
    }

    [Fact]
    public void FromObjectRejectsNullBeforePlatformCheck()
    {
        Assert.Throws<ArgumentNullException>(() => ComInterfaceReference.FromObject(null!));
    }

    [Fact]
    public void QueryInterfaceAndWrapperConversionWorkForComVisibleObjects()
    {
        if (!OperatingSystem.IsWindows()) return;

        var instance = new TestComObject("query-interface");
        using var unknown = ComInterfaceReference.FromObject(instance);
        using var typed = unknown.QueryInterface<ITestComObject>();
        var wrapper = typed.GetRuntimeCallableWrapper<ITestComObject>();

        Assert.Equal("query-interface", wrapper.Value);
        ComObjectMarshaller.Release(wrapper);
    }

    [Fact]
    public void LeaseQueryInterfaceReturnsAnIndependentlyOwnedWrapper()
    {
        if (!OperatingSystem.IsWindows()) return;

        var instance = new TestComObject("lease-query-interface");
        using var source = new ComObjectLease<ITestComObject>(instance);
        using var queried = source.QueryInterface<ITestComObject>();

        source.Dispose();

        Assert.Equal("lease-query-interface", queried.Value.Value);
    }

    [Fact]
    public void LeaseQueryInterfaceRejectsDisposedLease()
    {
        var source = new ComObjectLease<object>(new object());
        source.Dispose();

        Assert.Throws<ObjectDisposedException>(() => source.QueryInterface<ITestComObject>());
    }

    [ComVisible(true)]
    [Guid("7D5E6B42-4B6A-4E5D-8F7C-2A4E6D8B1F20")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ITestComObject
    {
        string Value { get; }
    }

    public interface IInterfaceWithoutGuid { }

    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class TestComObject : ITestComObject
    {
        public TestComObject(string value) => Value = value;
        public string Value { get; }
    }
}
