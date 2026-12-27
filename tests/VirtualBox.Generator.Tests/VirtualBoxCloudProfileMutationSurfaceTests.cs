using System;
using System.Collections.Generic;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxCloudProfileMutationSurfaceTests
{
    [Fact]
    public void ConnectionExposesCloudProfileCreateUpdateAndRemove()
    {
        AssertMethod(nameof(VirtualBoxConnection.CreateCloudProfile), typeof(string), typeof(string), typeof(IReadOnlyList<string>), typeof(IReadOnlyList<string>));
        AssertMethod(nameof(VirtualBoxConnection.SetCloudProfileProperties), typeof(string), typeof(string), typeof(IReadOnlyList<string>), typeof(IReadOnlyList<string>));
        AssertMethod(nameof(VirtualBoxConnection.RemoveCloudProfile), typeof(string), typeof(string));
    }

    [Fact]
    public void CloudProfileMutationsValidateArgumentsBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.CreateCloudProfile(" ", "profile", Array.Empty<string>(), Array.Empty<string>()));
        Assert.Throws<ArgumentException>(() => connection.CreateCloudProfile("OCI", " ", Array.Empty<string>(), Array.Empty<string>()));
        Assert.Throws<ArgumentException>(() => connection.CreateCloudProfile("OCI", "profile", new[] { "region" }, Array.Empty<string>()));
        Assert.Throws<ArgumentException>(() => connection.SetCloudProfileProperties("OCI", "profile", Array.Empty<string>(), Array.Empty<string>()));
        Assert.Throws<ArgumentException>(() => connection.RemoveCloudProfile("OCI", " "));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeCloudProfileMutationMethods()
    {
        AssertSurface(typeof(VirtualBox.Interop.V6_1_4.ICloudProvider), typeof(VirtualBox.Interop.V6_1_4.ICloudProfile));
        AssertSurface(typeof(VirtualBox.Interop.V7_0_6.ICloudProvider), typeof(VirtualBox.Interop.V7_0_6.ICloudProfile));
        AssertSurface(typeof(VirtualBox.Interop.V7_1_8.ICloudProvider), typeof(VirtualBox.Interop.V7_1_8.ICloudProfile));
        AssertSurface(typeof(VirtualBox.Interop.V7_2_24.ICloudProvider), typeof(VirtualBox.Interop.V7_2_24.ICloudProfile));
    }

    private static void AssertSurface(Type provider, Type profile)
    {
        AssertMethod(provider, "CreateProfile", typeof(IntPtr), typeof(IntPtr), typeof(IntPtr));
        AssertMethod(provider, "SaveProfiles");
        AssertMethod(provider, "GetProfileByName", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertMethod(profile, "SetProperties", typeof(IntPtr), typeof(IntPtr));
        AssertMethod(profile, "Remove");
    }

    private static void AssertMethod(Type declaringType, string name, params Type[] parameters)
    {
        var method = declaringType.GetMethod(name, parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    private static void AssertMethod(string name, params Type[] parameters)
    {
        var method = typeof(VirtualBoxConnection).GetMethod(name);
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(parameters, System.Linq.Enumerable.Select(method.GetParameters(), parameter => parameter.ParameterType));
    }
}
