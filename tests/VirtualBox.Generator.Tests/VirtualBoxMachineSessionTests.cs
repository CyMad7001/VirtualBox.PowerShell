using System;
using System.Reflection;
using System.Runtime.InteropServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineSessionTests
{
    [Fact]
    public void GuestInformationModelIsImmutable()
    {
        var value=new VirtualBoxGuestInformation("Ubuntu_64","7.2.4",123456,"Userland");
        Assert.Equal("Ubuntu_64",value.OSTypeId);Assert.Equal("7.2.4",value.AdditionsVersion);Assert.Equal((uint)123456,value.AdditionsRevision);Assert.Equal("Userland",value.AdditionsRunLevel);
        Assert.All(typeof(VirtualBoxGuestInformation).GetProperties(),p=>Assert.False(p.CanWrite));
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeGuestSessionPath()
    {
        AssertRelease(typeof(VirtualBox.Interop.V6_1_4.IVirtualBoxClient),typeof(VirtualBox.Interop.V6_1_4.IMachine),typeof(VirtualBox.Interop.V6_1_4.ISession),typeof(VirtualBox.Interop.V6_1_4.IConsole),typeof(VirtualBox.Interop.V6_1_4.IGuest),typeof(VirtualBox.Interop.V6_1_4.LockType),typeof(VirtualBox.Interop.V6_1_4.AdditionsRunLevelType));
        AssertRelease(typeof(VirtualBox.Interop.V7_0_6.IVirtualBoxClient),typeof(VirtualBox.Interop.V7_0_6.IMachine),typeof(VirtualBox.Interop.V7_0_6.ISession),typeof(VirtualBox.Interop.V7_0_6.IConsole),typeof(VirtualBox.Interop.V7_0_6.IGuest),typeof(VirtualBox.Interop.V7_0_6.LockType),typeof(VirtualBox.Interop.V7_0_6.AdditionsRunLevelType));
        AssertRelease(typeof(VirtualBox.Interop.V7_1_8.IVirtualBoxClient),typeof(VirtualBox.Interop.V7_1_8.IMachine),typeof(VirtualBox.Interop.V7_1_8.ISession),typeof(VirtualBox.Interop.V7_1_8.IConsole),typeof(VirtualBox.Interop.V7_1_8.IGuest),typeof(VirtualBox.Interop.V7_1_8.LockType),typeof(VirtualBox.Interop.V7_1_8.AdditionsRunLevelType));
        AssertRelease(typeof(VirtualBox.Interop.V7_2_24.IVirtualBoxClient),typeof(VirtualBox.Interop.V7_2_24.IMachine),typeof(VirtualBox.Interop.V7_2_24.ISession),typeof(VirtualBox.Interop.V7_2_24.IConsole),typeof(VirtualBox.Interop.V7_2_24.IGuest),typeof(VirtualBox.Interop.V7_2_24.LockType),typeof(VirtualBox.Interop.V7_2_24.AdditionsRunLevelType));
    }

    private static void AssertRelease(Type client,Type machine,Type session,Type console,Type guest,Type lockType,Type runLevel)
    {
        AssertOut(client,"Session",typeof(IntPtr));
        var lockMethod=machine.GetMethod("LockMachine",new[]{typeof(IntPtr),lockType});Assert.NotNull(lockMethod);Assert.Equal(typeof(int),lockMethod!.ReturnType);
        AssertOut(session,"Console",typeof(IntPtr));var unlock=session.GetMethod("UnlockMachine",Type.EmptyTypes);Assert.NotNull(unlock);Assert.Equal(typeof(int),unlock!.ReturnType);
        AssertOut(console,"Guest",typeof(IntPtr));
        AssertOut(guest,"OSTypeId",typeof(IntPtr));AssertOut(guest,"AdditionsVersion",typeof(IntPtr));AssertOut(guest,"AdditionsRevision",typeof(uint));AssertOut(guest,"AdditionsRunLevel",runLevel);
    }
    private static void AssertOut(Type type,string name,Type valueType)
    {var method=type.GetMethod(name,new[]{valueType.MakeByRefType()});Assert.NotNull(method);Assert.Equal(typeof(int),method!.ReturnType);}

    [Fact]
    public void MachineExposesSessionFactory()
    {var method=typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.OpenSession));Assert.NotNull(method);Assert.Equal(typeof(VirtualBoxMachineSession),method!.ReturnType);}

    [Fact]
    public void SessionDisposalUnlocksAndReleasesOwnedLeasesExactlyOnce()
    {
        var lease=new DisposableProbe();var unlocked=0;
        var session=new VirtualBoxMachineSession(new IDisposable[]{lease},()=>unlocked++,()=>new VirtualBoxGuestInformation("x","y",1,"z"));
        session.Dispose();session.Dispose();Assert.Equal(1,unlocked);Assert.Equal(1,lease.DisposeCount);
        Assert.Throws<ObjectDisposedException>(()=>session.GetGuestInformation());
    }

    [Fact]
    public void ClientActivationRejectsNonWindowsPlatforms()
    {
        if(RuntimeInformation.IsOSPlatform(OSPlatform.Windows))return;
        Assert.Throws<PlatformNotSupportedException>(()=>VirtualBoxComActivation.CreateVirtualBoxClient("7.2.24"));
    }

    private sealed class DisposableProbe:IDisposable{public int DisposeCount{get;private set;}public void Dispose()=>DisposeCount++;}
}
