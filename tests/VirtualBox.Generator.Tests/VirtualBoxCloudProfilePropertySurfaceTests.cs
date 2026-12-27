using System;
using System.Collections.Generic;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxCloudProfilePropertySurfaceTests
{
    [Fact]
    public void ConnectionExposesCloudProfilePropertyReadback()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetCloudProfileProperties));
        Assert.NotNull(method);
        Assert.Equal(typeof(IReadOnlyDictionary<string, string>), method!.ReturnType);
        Assert.Equal(new[] { typeof(string), typeof(string) }, System.Linq.Enumerable.Select(method.GetParameters(), parameter => parameter.ParameterType));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeCloudProfileGetProperties()
    {
        AssertSurface(typeof(VirtualBox.Interop.V6_1_4.ICloudProfile));
        AssertSurface(typeof(VirtualBox.Interop.V7_0_6.ICloudProfile));
        AssertSurface(typeof(VirtualBox.Interop.V7_1_8.ICloudProfile));
        AssertSurface(typeof(VirtualBox.Interop.V7_2_24.ICloudProfile));
    }

    private static void AssertSurface(Type profile)
    {
        var method = profile.GetMethod("GetProperties", new[] { typeof(IntPtr), typeof(IntPtr).MakeByRefType(), typeof(IntPtr).MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }
}
