using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineFirmwareConfigurationTests
{
    [Fact]
    public void FirmwareModelPreservesOptionalReleaseSpecificValues()
    {
        var legacy=new VirtualBoxMachineFirmwareConfiguration(null,"Disabled",true,true,"APIC",-3600,true);
        Assert.Null(legacy.FirmwareType);Assert.Equal("Disabled",legacy.BootMenuMode);Assert.True(legacy.ACPIEnabled);Assert.True(legacy.IOAPICEnabled);
        Assert.Equal("APIC",legacy.APICMode);Assert.Equal(-3600,legacy.TimeOffset);Assert.True(legacy.PXEDebugEnabled);
        var modern=new VirtualBoxMachineFirmwareConfiguration("EFI","MessageAndMenu",true,false,null,null,null);
        Assert.Equal("EFI",modern.FirmwareType);Assert.Null(modern.APICMode);Assert.Null(modern.TimeOffset);Assert.Null(modern.PXEDebugEnabled);
    }

    [Fact]
    public void AllReleaseContractsExposeTheCorrectFirmwareSettingsGetter()
    {
        AssertOut(typeof(VirtualBox.Interop.V6_1_4.IMachine),"BIOSSettings");
        AssertOut(typeof(VirtualBox.Interop.V7_0_6.IMachine),"BIOSSettings");
        AssertOut(typeof(VirtualBox.Interop.V7_1_8.IMachine),"FirmwareSettings");
        AssertOut(typeof(VirtualBox.Interop.V7_2_24.IMachine),"FirmwareSettings");
        AssertLegacy(typeof(VirtualBox.Interop.V6_1_4.IBIOSSettings),typeof(VirtualBox.Interop.V6_1_4.BIOSBootMenuMode),typeof(VirtualBox.Interop.V6_1_4.APICMode));
        AssertLegacy(typeof(VirtualBox.Interop.V7_0_6.IBIOSSettings),typeof(VirtualBox.Interop.V7_0_6.BIOSBootMenuMode),typeof(VirtualBox.Interop.V7_0_6.APICMode));
        AssertModern(typeof(VirtualBox.Interop.V7_1_8.IFirmwareSettings),typeof(VirtualBox.Interop.V7_1_8.FirmwareType),typeof(VirtualBox.Interop.V7_1_8.FirmwareBootMenuMode));
        AssertModern(typeof(VirtualBox.Interop.V7_2_24.IFirmwareSettings),typeof(VirtualBox.Interop.V7_2_24.FirmwareType),typeof(VirtualBox.Interop.V7_2_24.FirmwareBootMenuMode));
    }

    private static void AssertOut(Type type,string name)
    {var method=type.GetMethod(name,new[]{typeof(IntPtr).MakeByRefType()});Assert.NotNull(method);Assert.Equal(typeof(int),method!.ReturnType);}
    private static void AssertProperty(Type type,string name,Type valueType)
    {var get=type.GetMethod(name,new[]{valueType.MakeByRefType()});var set=type.GetMethod(name,new[]{valueType});Assert.NotNull(get);Assert.NotNull(set);Assert.Equal(typeof(int),get!.ReturnType);Assert.Equal(typeof(int),set!.ReturnType);}
    private static void AssertLegacy(Type type,Type menu,Type apic)
    {AssertProperty(type,"BootMenuMode",menu);AssertProperty(type,"ACPIEnabled",typeof(int));AssertProperty(type,"IOAPICEnabled",typeof(int));AssertProperty(type,"APICMode",apic);AssertProperty(type,"TimeOffset",typeof(long));AssertProperty(type,"PXEDebugEnabled",typeof(int));}
    private static void AssertModern(Type type,Type firmware,Type menu)
    {AssertProperty(type,"FirmwareType",firmware);AssertProperty(type,"BootMenuMode",menu);AssertProperty(type,"ACPIEnabled",typeof(int));AssertProperty(type,"IOAPICEnabled",typeof(int));}

    [Fact]
    public void MachineExposesFirmwareSnapshotAndSetter()
    {Assert.Equal(typeof(VirtualBoxMachineFirmwareConfiguration),typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.GetFirmwareConfiguration))!.ReturnType);Assert.Equal(typeof(void),typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetFirmwareConfiguration))!.ReturnType);}

    [Fact]
    public void FirmwareSetterRejectsEmptyUpdateBeforeComAccess()
    {var machine=(VirtualBoxMachine)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));Assert.Throws<ArgumentException>(()=>machine.SetFirmwareConfiguration());}
}
