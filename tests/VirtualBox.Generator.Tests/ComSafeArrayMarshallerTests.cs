using System;
using System.Runtime.InteropServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComSafeArrayMarshallerTests
{
    [Fact]
    public void Int32ArrayRoundTripsEnumValues()
    {
        if (!OperatingSystem.IsWindows()) return;
        var source = new[] { 0, 1, 0x100, 0x10000, 0x40000000 };
        using var safeArray = ComSafeArrayMarshaller.CreateInt32Array(source);
        Assert.Equal(source, ComSafeArrayMarshaller.ReadInt32Array(safeArray));
    }

    [Fact]
    public void Int64ArrayRoundTripsLargeValues()
    {
        if (!OperatingSystem.IsWindows()) return;

        var source = new long[] { 0, 1, -1, 1_709_000_000_123_456_789 };
        using var safeArray = ComSafeArrayMarshaller.CreateInt64Array(source);

        Assert.Equal(source, ComSafeArrayMarshaller.ReadInt64Array(safeArray));
    }

    [Fact]
    public void InterfaceArrayRoundTripsComVisibleObjects()
    {
        if (!OperatingSystem.IsWindows()) return;

        var source = new ITestComObject[]
        {
            new TestComObject("first"),
            new TestComObject("second")
        };

        using var safeArray = ComSafeArrayMarshaller.CreateInterfaceArray(source);
        var result = ComSafeArrayMarshaller.ReadInterfaceArray<ITestComObject>(safeArray);

        Assert.Equal(new[] { "first", "second" }, new[] { result[0].Value, result[1].Value });
        foreach (var item in result) ComObjectMarshaller.Release(item);
    }

    [Fact]
    public void InterfaceArrayReaderHandlesEmptyArrays()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var safeArray = ComSafeArrayMarshaller.CreateInterfaceArray(Array.Empty<ITestComObject>());
        Assert.Empty(ComSafeArrayMarshaller.ReadInterfaceArray<ITestComObject>(safeArray));
    }

    [Fact]
    public void InterfaceArrayRejectsNullElements()
    {
        if (!OperatingSystem.IsWindows()) return;

        ITestComObject[] source = { new TestComObject("valid"), null! };
        var exception = Assert.Throws<ArgumentException>(() => ComSafeArrayMarshaller.CreateInterfaceArray(source));

        Assert.Contains("cannot contain null", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [ComVisible(true)]
    [Guid("F4DA2A7E-DAA5-4B4B-8BCE-9C0D3A0A6B10")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ITestComObject
    {
        string Value { get; }
    }

    [ComVisible(true)]
    [Guid("2C9F7F4C-2DA0-4D54-8C51-1D6B1C4A6A10")]
    [ClassInterface(ClassInterfaceType.None)]
    public sealed class TestComObject : ITestComObject
    {
        public TestComObject(string value) => Value = value;
        public string Value { get; }
    }

    [Fact]
    public void ByteArrayRoundTripsAllByteValues()
    {
        if (!OperatingSystem.IsWindows()) return;
        var source = new byte[] { 0, 1, 127, 128, 254, 255 };
        using var safeArray = ComSafeArrayMarshaller.CreateByteArray(source);
        Assert.Equal(source, ComSafeArrayMarshaller.ReadByteArray(safeArray));
    }

    [Fact]
    public void CreateByteArrayRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => ComSafeArrayMarshaller.CreateByteArray(null!));
    }

    [Fact]
    public void ReadByteArrayRejectsNull()
    {
        Assert.Throws<ArgumentNullException>(() => ComSafeArrayMarshaller.ReadByteArray(null!));
    }
}
