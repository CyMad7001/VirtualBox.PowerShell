using System;
using System.Linq;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineGraphicsConfigurationTests
{
    [Fact]
    public void GraphicsConfigurationPreservesValuesAndIsImmutable()
    {
        var value = new VirtualBoxMachineGraphicsConfiguration(128, 3);
        Assert.Equal((uint)128, value.VRAMSize);
        Assert.Equal((uint)3, value.MonitorCount);
        Assert.All(typeof(VirtualBoxMachineGraphicsConfiguration).GetProperties(), property => Assert.False(property.CanWrite));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeMonitorCountGetterAndSetter()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IGraphicsAdapter));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IGraphicsAdapter));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IGraphicsAdapter));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IGraphicsAdapter));
    }

    private static void AssertRelease(Type graphics)
    {
        Assert.NotNull(graphics.GetMethod("MonitorCount", new[] { typeof(uint).MakeByRefType() }));
        Assert.NotNull(graphics.GetMethod("MonitorCount", new[] { typeof(uint) }));
        Assert.Equal(typeof(int), graphics.GetMethod("MonitorCount", new[] { typeof(uint).MakeByRefType() })!.ReturnType);
        Assert.Equal(typeof(int), graphics.GetMethod("MonitorCount", new[] { typeof(uint) })!.ReturnType);
    }

    [Fact]
    public void MachineExposesGraphicsConfigurationAndMonitorSetter()
    {
        Assert.Equal(typeof(VirtualBoxMachineGraphicsConfiguration), typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.GetGraphicsConfiguration))!.ReturnType);
        var setter = typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetMonitorCount));
        Assert.NotNull(setter);
        Assert.Equal(typeof(void), setter!.ReturnType);
        Assert.Equal(typeof(uint), Assert.Single(setter.GetParameters()).ParameterType);
    }

    [Fact]
    public void MonitorCountRejectsZeroBeforeComAccess()
    {
        var machine = (VirtualBoxMachine)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));
        Assert.Throws<ArgumentOutOfRangeException>(() => machine.SetMonitorCount(0));
    }
}
