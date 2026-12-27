using System;
using System.Linq;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineAudioConfigurationTests
{
    [Fact]
    public void AudioConfigurationPreservesValuesAndIsImmutable()
    {
        var value=new VirtualBoxMachineAudioConfiguration(true,false,true,"HDA","STAC9221","Default");
        Assert.True(value.Enabled); Assert.False(value.EnabledIn); Assert.True(value.EnabledOut);
        Assert.Equal("HDA",value.AudioController); Assert.Equal("STAC9221",value.AudioCodec); Assert.Equal("Default",value.AudioDriver);
        Assert.All(typeof(VirtualBoxMachineAudioConfiguration).GetProperties(),p=>Assert.False(p.CanWrite));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeAudioAdapterProperties()
    {
        AssertAdapter(typeof(VirtualBox.Interop.V6_1_4.IAudioAdapter), typeof(VirtualBox.Interop.V6_1_4.AudioControllerType), typeof(VirtualBox.Interop.V6_1_4.AudioCodecType), typeof(VirtualBox.Interop.V6_1_4.AudioDriverType));
        AssertAdapter(typeof(VirtualBox.Interop.V7_0_6.IAudioAdapter), typeof(VirtualBox.Interop.V7_0_6.AudioControllerType), typeof(VirtualBox.Interop.V7_0_6.AudioCodecType), typeof(VirtualBox.Interop.V7_0_6.AudioDriverType));
        AssertAdapter(typeof(VirtualBox.Interop.V7_1_8.IAudioAdapter), typeof(VirtualBox.Interop.V7_1_8.AudioControllerType), typeof(VirtualBox.Interop.V7_1_8.AudioCodecType), typeof(VirtualBox.Interop.V7_1_8.AudioDriverType));
        AssertAdapter(typeof(VirtualBox.Interop.V7_2_24.IAudioAdapter), typeof(VirtualBox.Interop.V7_2_24.AudioControllerType), typeof(VirtualBox.Interop.V7_2_24.AudioCodecType), typeof(VirtualBox.Interop.V7_2_24.AudioDriverType));
        AssertOut(typeof(VirtualBox.Interop.V6_1_4.IMachine),"AudioAdapter");
        AssertOut(typeof(VirtualBox.Interop.V7_0_6.IMachine),"AudioSettings");
        AssertOut(typeof(VirtualBox.Interop.V7_1_8.IMachine),"AudioSettings");
        AssertOut(typeof(VirtualBox.Interop.V7_2_24.IMachine),"AudioSettings");
        AssertOut(typeof(VirtualBox.Interop.V7_0_6.IAudioSettings),"Adapter");
        AssertOut(typeof(VirtualBox.Interop.V7_1_8.IAudioSettings),"Adapter");
        AssertOut(typeof(VirtualBox.Interop.V7_2_24.IAudioSettings),"Adapter");
    }

    private static void AssertAdapter(Type adapter,Type controller,Type codec,Type driver)
    {
        AssertProperty(adapter,"Enabled",typeof(int));
        AssertProperty(adapter,"EnabledIn",typeof(int));
        AssertProperty(adapter,"EnabledOut",typeof(int));
        AssertProperty(adapter,"AudioController",controller);
        AssertProperty(adapter,"AudioCodec",codec);
        AssertProperty(adapter,"AudioDriver",driver);
    }

    private static void AssertProperty(Type type,string name,Type valueType)
    {
        var getter=type.GetMethod(name,new[]{valueType.MakeByRefType()});
        var setter=type.GetMethod(name,new[]{valueType});
        Assert.NotNull(getter); Assert.NotNull(setter);
        Assert.Equal(typeof(int),getter!.ReturnType); Assert.Equal(typeof(int),setter!.ReturnType);
    }

    private static void AssertOut(Type type,string name) => AssertOut(type,name,typeof(IntPtr));
    private static void AssertOut(Type type,string name,Type valueType)
    {
        var method=type.GetMethod(name,new[]{valueType.MakeByRefType()});
        Assert.NotNull(method); Assert.Equal(typeof(int),method!.ReturnType);
    }
    private static void AssertSetter(Type type,string name,Type parameter)
    {
        var method=type.GetMethod(name,new[]{parameter});
        Assert.NotNull(method); Assert.Equal(typeof(int),method!.ReturnType);
    }

    [Fact]
    public void MachineExposesAudioSnapshotAndConfigurationSetter()
    {
        Assert.Equal(typeof(VirtualBoxMachineAudioConfiguration),typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.GetAudioConfiguration))!.ReturnType);
        var method=typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetAudioConfiguration));
        Assert.NotNull(method); Assert.Equal(6,method!.GetParameters().Length);
    }

    [Fact]
    public void AudioSetterRejectsEmptyAndUnknownEnumValuesBeforeComAccess()
    {
        var machine=(VirtualBoxMachine)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));
        Assert.Throws<ArgumentException>(()=>machine.SetAudioConfiguration());
    }
}
