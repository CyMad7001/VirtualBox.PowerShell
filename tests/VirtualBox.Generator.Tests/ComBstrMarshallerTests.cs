using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class ComBstrMarshallerTests
{
    [Fact]
    public void BstrArrayRoundTripsUnicodeAndEmptyElements()
    {
        if (!OperatingSystem.IsWindows()) return;

        var expected = new[]
        {
            string.Empty,
            "VirtualBox",
            "München – 東京 🖥️",
            @"C:\Virtual Machines\Test VM"
        };

        using var safeArray = ComSafeArrayMarshaller.CreateBstrArray(expected);

        Assert.Equal(expected, ComSafeArrayMarshaller.ReadBstrArray(safeArray));
    }

    [Fact]
    public void BstrArrayReaderRejectsAnArrayWithTheWrongVariantType()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var safeArray = ComSafeArrayMarshaller.CreateInt64Array(new long[] { 1, 2 });

        var exception = Assert.Throws<InvalidOperationException>(
            () => ComSafeArrayMarshaller.ReadBstrArray(safeArray));

        Assert.Contains("Expected SAFEARRAY(VT_BSTR)", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void BstrArrayRejectsNullInput()
    {
        Assert.Throws<ArgumentNullException>(
            () => ComSafeArrayMarshaller.CreateBstrArray(null!));
    }

    [Fact]
    public void BstrHandleRoundTripsUnicodeAndEmptyValues()
    {
        if (!OperatingSystem.IsWindows()) return;

        const string expected = "VirtualBox – München – 東京 🖥️";

        using var value = BStrHandle.Allocate(expected);

        Assert.Equal(expected, value.ToManagedString());
    }

    [Fact]
    public void BstrHandleRejectsNullInput()
    {
        Assert.Throws<ArgumentNullException>(() => BStrHandle.Allocate(null!));
    }
}
