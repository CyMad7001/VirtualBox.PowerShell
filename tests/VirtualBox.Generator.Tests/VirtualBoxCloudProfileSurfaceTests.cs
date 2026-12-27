using System;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxCloudProfileSurfaceTests
{
    [Fact]
    public void ModelExposesImmutableCloudProfileIdentity()
    {
        var profile = new VirtualBoxCloudProfile("DEFAULT", "OCI");
        Assert.Equal("DEFAULT", profile.Name);
        Assert.Equal("OCI", profile.ProviderId);
        Assert.All(typeof(VirtualBoxCloudProfile).GetProperties(BindingFlags.Public | BindingFlags.Instance), property => Assert.False(property.CanWrite));
    }

    [Fact]
    public void ConnectionExposesProviderScopedProfileInventory()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetCloudProfiles));
        Assert.NotNull(method);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxCloudProfile>), method!.ReturnType);
        Assert.Equal(new[] { typeof(string) }, System.Linq.Enumerable.Select(method.GetParameters(), parameter => parameter.ParameterType));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeCloudProfiles()
    {
        AssertSurface(typeof(VirtualBox.Interop.V6_1_4.ICloudProvider), typeof(VirtualBox.Interop.V6_1_4.ICloudProfile));
        AssertSurface(typeof(VirtualBox.Interop.V7_0_6.ICloudProvider), typeof(VirtualBox.Interop.V7_0_6.ICloudProfile));
        AssertSurface(typeof(VirtualBox.Interop.V7_1_8.ICloudProvider), typeof(VirtualBox.Interop.V7_1_8.ICloudProfile));
        AssertSurface(typeof(VirtualBox.Interop.V7_2_24.ICloudProvider), typeof(VirtualBox.Interop.V7_2_24.ICloudProfile));
    }

    private static void AssertSurface(Type provider, Type profile)
    {
        AssertOut(provider, "Profiles", typeof(IntPtr));
        AssertOut(profile, "Name", typeof(IntPtr));
        AssertOut(profile, "ProviderId", typeof(IntPtr));
    }

    private static void AssertOut(Type declaringType, string name, Type valueType)
    {
        var method = declaringType.GetMethod(name, new[] { valueType.MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }
}
