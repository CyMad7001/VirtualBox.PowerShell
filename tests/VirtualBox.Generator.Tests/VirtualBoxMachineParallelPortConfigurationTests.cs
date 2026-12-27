using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineParallelPortConfigurationTests
{
    [Fact]
    public void ParallelPortModelIsImmutableAndPreservesValues()
    {
        var value=new VirtualBoxMachineParallelPortConfiguration(0,true,0x378,7,"LPT1");
        Assert.Equal((uint)0,value.Slot);Assert.True(value.Enabled);Assert.Equal((uint)0x378,value.IOBase);Assert.Equal((uint)7,value.IRQ);Assert.Equal("LPT1",value.Path);
        Assert.All(typeof(VirtualBoxMachineParallelPortConfiguration).GetProperties(),p=>Assert.False(p.CanWrite));
    }

    [Fact]
    public void AllReleaseContractsExposeParallelPortAccessAndProperties()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IMachine),typeof(VirtualBox.Interop.V6_1_4.IParallelPort));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IMachine),typeof(VirtualBox.Interop.V7_0_6.IParallelPort));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IMachine),typeof(VirtualBox.Interop.V7_1_8.IParallelPort));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IMachine),typeof(VirtualBox.Interop.V7_2_24.IParallelPort));
    }
    private static void AssertRelease(Type machine,Type port)
    {
        var get=machine.GetMethod("GetParallelPort",new[]{typeof(uint),typeof(IntPtr).MakeByRefType()});Assert.NotNull(get);Assert.Equal(typeof(int),get!.ReturnType);
        AssertProperty(port,"Slot",typeof(uint),false);AssertProperty(port,"Enabled",typeof(int),true);AssertProperty(port,"IOBase",typeof(uint),true);AssertProperty(port,"IRQ",typeof(uint),true);AssertProperty(port,"Path",typeof(IntPtr),true);
    }
    private static void AssertProperty(Type type,string name,Type valueType,bool setter)
    {
        var getter=type.GetMethod(name,new[]{valueType.MakeByRefType()});Assert.NotNull(getter);Assert.Equal(typeof(int),getter!.ReturnType);
        if(setter){var method=type.GetMethod(name,new[]{valueType});Assert.NotNull(method);Assert.Equal(typeof(int),method!.ReturnType);}
    }

    [Fact]
    public void MachineExposesParallelPortConfigurationApi()
    {
        Assert.Equal(typeof(VirtualBoxMachineParallelPortConfiguration),typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.GetParallelPortConfiguration))!.ReturnType);
        Assert.Equal(typeof(void),typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetParallelPortConfiguration))!.ReturnType);
    }

    [Fact]
    public void ParallelPortSetterRejectsEmptyUpdatesBeforeComAccess()
    {
        var machine=(VirtualBoxMachine)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));
        Assert.Throws<ArgumentException>(()=>machine.SetParallelPortConfiguration(0));
    }
}
