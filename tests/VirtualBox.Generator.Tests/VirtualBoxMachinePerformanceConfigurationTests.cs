using System;
using System.Linq;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachinePerformanceConfigurationTests
{
    [Fact]
    public void PerformanceConfigurationIsImmutableAndPreservesValues()
    {
        var value = new VirtualBoxMachinePerformanceConfiguration(true, 75, 512, false, true, 64);
        Assert.True(value.CPUHotPlugEnabled);
        Assert.Equal((uint)75, value.CPUExecutionCap);
        Assert.Equal((uint)512, value.MemoryBalloonSize);
        Assert.False(value.PageFusionEnabled);
        Assert.True(value.IOCacheEnabled);
        Assert.Equal((uint)64, value.IOCacheSize);
        Assert.All(typeof(VirtualBoxMachinePerformanceConfiguration).GetProperties(), p => Assert.False(p.CanWrite));
    }

    [Fact]
    public void MachineExposesPerformanceSnapshotAndAllSixSetters()
    {
        var machine = typeof(VirtualBoxMachine);
        Assert.Equal(typeof(VirtualBoxMachinePerformanceConfiguration), machine.GetMethod(nameof(VirtualBoxMachine.GetPerformanceConfiguration))!.ReturnType);
        AssertSetter(nameof(VirtualBoxMachine.SetCPUHotPlugEnabled), typeof(bool));
        AssertSetter(nameof(VirtualBoxMachine.SetCPUExecutionCap), typeof(uint));
        AssertSetter(nameof(VirtualBoxMachine.SetMemoryBalloonSize), typeof(uint));
        AssertSetter(nameof(VirtualBoxMachine.SetPageFusionEnabled), typeof(bool));
        AssertSetter(nameof(VirtualBoxMachine.SetIOCacheEnabled), typeof(bool));
        AssertSetter(nameof(VirtualBoxMachine.SetIOCacheSize), typeof(uint));
    }

    [Fact]
    public void CpuExecutionCapRejectsValuesOutsideVirtualBoxRangeBeforeComAccess()
    {
        var machine = (VirtualBoxMachine)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));
        Assert.Throws<ArgumentOutOfRangeException>(() => machine.SetCPUExecutionCap(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => machine.SetCPUExecutionCap(101));
    }

    private static void AssertSetter(string name, Type parameterType)
    {
        var method = typeof(VirtualBoxMachine).GetMethod(name);
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(parameterType, Assert.Single(method.GetParameters()).ParameterType);
    }
    [Fact]
    public void AllSupportedReleaseContractsExposePerformanceGettersAndSetters()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IMachine));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IMachine));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IMachine));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IMachine));
    }

    private static void AssertRelease(Type machine)
    {
        AssertProperty(machine, "CPUHotPlugEnabled", typeof(int));
        AssertProperty(machine, "CPUExecutionCap", typeof(uint));
        AssertProperty(machine, "MemoryBalloonSize", typeof(uint));
        AssertProperty(machine, "PageFusionEnabled", typeof(int));
        AssertProperty(machine, "IOCacheEnabled", typeof(int));
        AssertProperty(machine, "IOCacheSize", typeof(uint));
    }

    private static void AssertProperty(Type machine, string name, Type valueType)
    {
        var getter = machine.GetMethod(name, new[] { valueType.MakeByRefType() });
        var setter = machine.GetMethod(name, new[] { valueType });
        Assert.NotNull(getter);
        Assert.NotNull(setter);
        Assert.Equal(typeof(int), getter!.ReturnType);
        Assert.Equal(typeof(int), setter!.ReturnType);
    }

}
