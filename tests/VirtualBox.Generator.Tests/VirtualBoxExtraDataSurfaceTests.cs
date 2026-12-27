using System;
using System.Collections.Generic;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxExtraDataSurfaceTests
{
    [Fact]
    public void ConnectionExposesGlobalAndMachineExtraData()
    {
        AssertReturn(nameof(VirtualBoxConnection.GetGlobalExtraData), typeof(IReadOnlyDictionary<string, string>));
        AssertReturn(nameof(VirtualBoxConnection.GetMachineExtraData), typeof(IReadOnlyDictionary<string, string>), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.SetGlobalExtraData), typeof(string), typeof(string));
        AssertMethod(nameof(VirtualBoxConnection.SetMachineExtraData), typeof(string), typeof(string), typeof(string));
    }

    [Fact]
    public void ExtraDataMutatorsValidateBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.SetGlobalExtraData(" ", "value"));
        Assert.Throws<ArgumentNullException>(() => connection.SetGlobalExtraData("key", null!));
        Assert.Throws<ArgumentException>(() => connection.GetMachineExtraData(" "));
        Assert.Throws<ArgumentException>(() => connection.SetMachineExtraData(" ", "key", "value"));
        Assert.Throws<ArgumentException>(() => connection.SetMachineExtraData("machine", " ", "value"));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGlobalAndMachineExtraData()
    {
        AssertSurface(typeof(VirtualBox.Interop.V6_1_4.IVirtualBox), typeof(VirtualBox.Interop.V6_1_4.IMachine));
        AssertSurface(typeof(VirtualBox.Interop.V7_0_6.IVirtualBox), typeof(VirtualBox.Interop.V7_0_6.IMachine));
        AssertSurface(typeof(VirtualBox.Interop.V7_1_8.IVirtualBox), typeof(VirtualBox.Interop.V7_1_8.IMachine));
        AssertSurface(typeof(VirtualBox.Interop.V7_2_24.IVirtualBox), typeof(VirtualBox.Interop.V7_2_24.IMachine));
    }

    private static void AssertSurface(Type virtualBox, Type machine)
    {
        AssertOut(virtualBox, "GetExtraDataKeys", typeof(IntPtr));
        AssertMethod(virtualBox, "GetExtraData", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertMethod(virtualBox, "SetExtraData", typeof(IntPtr), typeof(IntPtr));
        AssertMethod(virtualBox, "FindMachine", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertOut(machine, "GetExtraDataKeys", typeof(IntPtr));
        AssertMethod(machine, "GetExtraData", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertMethod(machine, "SetExtraData", typeof(IntPtr), typeof(IntPtr));
    }

    private static void AssertOut(Type type, string name, Type valueType)
    {
        var method = type.GetMethod(name, new[] { valueType.MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    private static void AssertMethod(Type type, string name, params Type[] parameters)
    {
        var method = type.GetMethod(name, parameters);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

    private static void AssertReturn(string name, Type returnType, params Type[] parameters)
    {
        var method = typeof(VirtualBoxConnection).GetMethod(name);
        Assert.NotNull(method);
        Assert.Equal(returnType, method!.ReturnType);
        Assert.Equal(parameters, System.Linq.Enumerable.Select(method.GetParameters(), parameter => parameter.ParameterType));
    }

    private static void AssertMethod(string name, params Type[] parameters)
    {
        var method = typeof(VirtualBoxConnection).GetMethod(name);
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(parameters, System.Linq.Enumerable.Select(method.GetParameters(), parameter => parameter.ParameterType));
    }
}
