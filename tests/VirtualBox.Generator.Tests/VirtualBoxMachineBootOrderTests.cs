using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineBootOrderTests
{
    [Fact]
    public void AllSupportedReleaseContractsExposeBootOrderGettersAndSetters()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IMachine),typeof(VirtualBox.Interop.V6_1_4.DeviceType));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IMachine),typeof(VirtualBox.Interop.V7_0_6.DeviceType));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IMachine),typeof(VirtualBox.Interop.V7_1_8.DeviceType));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IMachine),typeof(VirtualBox.Interop.V7_2_24.DeviceType));
    }
    private static void AssertRelease(Type machine,Type device)
    {
        var getter=machine.GetMethod("GetBootOrder",new[]{typeof(uint),device.MakeByRefType()});
        var setter=machine.GetMethod("SetBootOrder",new[]{typeof(uint),device});
        Assert.NotNull(getter);Assert.NotNull(setter);Assert.Equal(typeof(int),getter!.ReturnType);Assert.Equal(typeof(int),setter!.ReturnType);
    }
    [Fact]
    public void MachineExposesBootOrderReadAndWriteMethods()
    {
        Assert.Equal(typeof(string),typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.GetBootOrderDevice))!.ReturnType);
        Assert.Equal(typeof(void),typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetBootOrderDevice))!.ReturnType);
    }
    [Fact]
    public void BootOrderSetterRejectsBlankDeviceBeforeComAccess()
    {
        var machine=(VirtualBoxMachine)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));
        Assert.Throws<ArgumentException>(()=>machine.SetBootOrderDevice(1," "));
    }
}
