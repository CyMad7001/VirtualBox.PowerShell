using System;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineCreationContractTests
{
    [Fact]
    public void CreateOptionsRequireMachineNameAndOperatingSystemType()
    {
        Assert.Throws<ArgumentException>(() => new VirtualBoxMachineCreateOptions(" ", "Ubuntu_64"));
        Assert.Throws<ArgumentException>(() => new VirtualBoxMachineCreateOptions("Test", " "));
    }

    [Fact]
    public void CreateOptionsCopyGroupsAndNormalizeOptionalStrings()
    {
        var groups = new[] { "/Development", "/CI" };
        var options = new VirtualBoxMachineCreateOptions("Build VM", "Ubuntu_64", groups: groups, flags: null);
        groups[0] = "/Changed";
        Assert.Equal("Build VM", options.Name);
        Assert.Equal("Ubuntu_64", options.OSTypeId);
        Assert.Equal(new[] { "/Development", "/CI" }, options.Groups);
        Assert.Equal(string.Empty, options.Flags);
        Assert.Null(options.SettingsFile);
    }

    [Fact]
    public void CreateOptionsDefaultToHostAndMapExplicitArchitecturesToTheGeneratedAbi()
    {
        var options = new VirtualBoxMachineCreateOptions("Test", "Other_64");
        Assert.Equal(VirtualBoxPlatformArchitecture.Host, options.PlatformArchitecture);
        Assert.Equal(0, (int)VirtualBox.Interop.V7_2_24.PlatformArchitecture.None);
        Assert.Equal(1, (int)VirtualBox.Interop.V7_2_24.PlatformArchitecture.x86);
        Assert.Equal(2, (int)VirtualBox.Interop.V7_2_24.PlatformArchitecture.ARM);
    }

    [Fact]
    public void CreateOptionsRejectUnknownPlatformArchitecture()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new VirtualBoxMachineCreateOptions("Test", "Other", platformArchitecture: (VirtualBoxPlatformArchitecture)99));
    }

    [Fact]
    public void CreateMachineInteropSignaturesMatchEachReleaseFamily()
    {
        Assert.Equal(6, typeof(VirtualBox.Interop.V6_1_4.IVirtualBox).GetMethod("CreateMachine")!.GetParameters().Length);
        Assert.Equal(9, typeof(VirtualBox.Interop.V7_0_6.IVirtualBox).GetMethod("CreateMachine")!.GetParameters().Length);
        Assert.Equal(10, typeof(VirtualBox.Interop.V7_1_8.IVirtualBox).GetMethod("CreateMachine")!.GetParameters().Length);
        Assert.Equal(10, typeof(VirtualBox.Interop.V7_2_24.IVirtualBox).GetMethod("CreateMachine")!.GetParameters().Length);
        Assert.Equal(1, typeof(VirtualBox.Interop.V6_1_4.IVirtualBox).GetMethod("RegisterMachine")!.GetParameters().Length);
        Assert.Equal(1, typeof(VirtualBox.Interop.V7_0_6.IVirtualBox).GetMethod("RegisterMachine")!.GetParameters().Length);
        Assert.Equal(1, typeof(VirtualBox.Interop.V7_1_8.IVirtualBox).GetMethod("RegisterMachine")!.GetParameters().Length);
        Assert.Equal(1, typeof(VirtualBox.Interop.V7_2_24.IVirtualBox).GetMethod("RegisterMachine")!.GetParameters().Length);
    }

    [Fact]
    public void ConnectionExposesDistinctCreateAndRegisterOperations()
    {
        var methods = typeof(VirtualBoxConnection).GetMethods().Select(method => method.Name).ToArray();
        Assert.Contains("CreateMachine", methods);
        Assert.Contains("RegisterMachine", methods);
        Assert.Equal(typeof(VirtualBoxMachine), typeof(VirtualBoxConnection).GetMethod("CreateMachine")!.ReturnType);
        Assert.Equal(typeof(void), typeof(VirtualBoxConnection).GetMethod("RegisterMachine")!.ReturnType);
    }
}
