using System;
using System.Reflection;
using System.Runtime.InteropServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxComActivationTests
{
    [Theory]
    [InlineData("6.1.4", "VirtualBox.Interop.V6_1_4", "d0a0163f-e254-4e5b-a1f2-011cf991c38d")]
    [InlineData("7.0.6", "VirtualBox.Interop.V7_0_6", "7682d5eb-f00e-44f1-8ca2-99d08b1cd607")]
    [InlineData("7.1.8", "VirtualBox.Interop.V7_1_8", "d644ad1e-c501-4fc7-9ab6-aa6d763bc540")]
    [InlineData("7.2.4", "VirtualBox.Interop.V7_2_24", "2ce10519-3c09-45d8-a12d-e887786146b7")]
    [InlineData("7.2.24", "VirtualBox.Interop.V7_2_24", "2ce10519-3c09-45d8-a12d-e887786146b7")]
    public void Resolve_SelectsGeneratedFactoryWithMatchingInterfaceId(string version, string interopNamespace, string interfaceId)
    {
        var profile = VirtualBoxReleaseProfile.Resolve(version);
        Assert.Equal(interopNamespace, profile.InteropNamespace);

        var factoryType = Type.GetType(profile.InteropNamespace + ".VirtualBoxComFactory, VirtualBox.Interop", throwOnError: true);
        Assert.NotNull(factoryType);
        var factoryMethod = factoryType!.GetMethod("CreateVirtualBox", BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(factoryMethod);

        var interfaceType = factoryMethod!.ReturnType;
        Assert.Equal("IVirtualBox", interfaceType.Name);
        Assert.Equal(interopNamespace, interfaceType.Namespace);
        var guid = interfaceType.GetCustomAttribute<GuidAttribute>();
        Assert.NotNull(guid);
        Assert.Equal(Guid.Parse(interfaceId), Guid.Parse(guid!.Value));
    }
}
