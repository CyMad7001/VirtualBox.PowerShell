using System;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineSerialPortConfigurationTests
{
    [Fact]
    public void SerialPortModelPreservesValuesAndIsImmutable()
    {
        var value=new VirtualBoxMachineSerialPortConfiguration(1,true,0x3F8,4,"HostPipe",true,"COM1","16550A");
        Assert.Equal((uint)1,value.Slot);Assert.True(value.Enabled);Assert.Equal((uint)0x3F8,value.IOAddress);Assert.Equal((uint)4,value.IRQ);
        Assert.Equal("HostPipe",value.HostMode);Assert.True(value.Server);Assert.Equal("COM1",value.Path);Assert.Equal("16550A",value.UartType);
        Assert.All(typeof(VirtualBoxMachineSerialPortConfiguration).GetProperties(),p=>Assert.False(p.CanWrite));
    }

    [Fact]
    public void AllReleaseContractsExposeSerialPortAccessAndConfiguration()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IMachine),typeof(VirtualBox.Interop.V6_1_4.ISerialPort),typeof(VirtualBox.Interop.V6_1_4.PortMode),typeof(VirtualBox.Interop.V6_1_4.UartType),"IOBase");
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IMachine),typeof(VirtualBox.Interop.V7_0_6.ISerialPort),typeof(VirtualBox.Interop.V7_0_6.PortMode),typeof(VirtualBox.Interop.V7_0_6.UartType),"IOAddress");
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IMachine),typeof(VirtualBox.Interop.V7_1_8.ISerialPort),typeof(VirtualBox.Interop.V7_1_8.PortMode),typeof(VirtualBox.Interop.V7_1_8.UartType),"IOAddress");
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IMachine),typeof(VirtualBox.Interop.V7_2_24.ISerialPort),typeof(VirtualBox.Interop.V7_2_24.PortMode),typeof(VirtualBox.Interop.V7_2_24.UartType),"IOAddress");
    }

    private static void AssertRelease(Type machine,Type port,Type mode,Type uart,string addressName)
    {
        var get=machine.GetMethod("GetSerialPort",new[]{typeof(uint),typeof(IntPtr).MakeByRefType()});
        Assert.NotNull(get);Assert.Equal(typeof(int),get!.ReturnType);
        AssertOut(port,"Slot",typeof(uint));AssertProperty(port,"Enabled",typeof(int));AssertProperty(port,addressName,typeof(uint));
        AssertProperty(port,"IRQ",typeof(uint));AssertProperty(port,"HostMode",mode);AssertProperty(port,"Server",typeof(int));
        AssertProperty(port,"Path",typeof(IntPtr));AssertProperty(port,"UartType",uart);
    }
    private static void AssertOut(Type type,string name,Type valueType)
    {var method=type.GetMethod(name,new[]{valueType.MakeByRefType()});Assert.NotNull(method);Assert.Equal(typeof(int),method!.ReturnType);}
    private static void AssertProperty(Type type,string name,Type valueType)
    {AssertOut(type,name,valueType);var setter=type.GetMethod(name,new[]{valueType});Assert.NotNull(setter);Assert.Equal(typeof(int),setter!.ReturnType);}

    [Fact]
    public void MachineExposesSerialPortConfigurationApi()
    {
        Assert.Equal(typeof(VirtualBoxMachineSerialPortConfiguration),typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.GetSerialPortConfiguration))!.ReturnType);
        Assert.Equal(typeof(void),typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetSerialPortConfiguration))!.ReturnType);
    }

    [Fact]
    public void SerialPortSetterRejectsEmptyUpdatesBeforeComAccess()
    {
        var machine=(VirtualBoxMachine)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));
        Assert.Throws<ArgumentException>(()=>machine.SetSerialPortConfiguration(0));
    }
}
