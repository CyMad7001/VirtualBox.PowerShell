using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxConnectionTests
{
    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    public void Connect_RejectsReleaseFamiliesWithoutRuntimeAdapters(string version)
    {
        var exception = Assert.Throws<NotSupportedException>(
            () => VirtualBoxConnection.Connect(version));

        Assert.Contains("currently targets the VirtualBox 7.2 COM contract", exception.Message);
        Assert.Contains(version, exception.Message);
    }

    [Theory]
    [InlineData("7.2.4")]
    [InlineData("7.2.24")]
    [InlineData("7.2.24r175303")]
    public void Connect_RecognizesSupportedRuntimeReleaseFamily(string version)
    {
        var profile = VirtualBoxReleaseProfile.Resolve(version);

        Assert.Equal(7, profile.Major);
        Assert.Equal(2, profile.Minor);
        Assert.Equal("VirtualBox.Interop.V7_2_24", profile.InteropNamespace);
    }
}
