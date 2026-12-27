using System;
using System.Reflection;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxExtensionPackSurfaceTests
{
    [Fact]
    public void ExtensionPackModelExposesImmutableMetadata()
    {
        var properties = typeof(VirtualBoxExtensionPack).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        Assert.Equal(7, properties.Length);
        Assert.All(properties, property => Assert.False(property.CanWrite));
    }

    [Fact]
    public void ConnectionExposesExtensionPackInventory()
    {
        var method = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetExtensionPacks));
        Assert.NotNull(method);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxExtensionPack>), method!.ReturnType);
        Assert.Empty(method.GetParameters());
    }

    [Fact]
    public void AllSupportedReleaseContractsExposeExtensionPackInventory()
    {
        AssertSurface(typeof(VirtualBox.Interop.V6_1_4.IVirtualBox), typeof(VirtualBox.Interop.V6_1_4.IExtPackManager), typeof(VirtualBox.Interop.V6_1_4.IExtPackBase));
        AssertSurface(typeof(VirtualBox.Interop.V7_0_6.IVirtualBox), typeof(VirtualBox.Interop.V7_0_6.IExtPackManager), typeof(VirtualBox.Interop.V7_0_6.IExtPackBase));
        AssertSurface(typeof(VirtualBox.Interop.V7_1_8.IVirtualBox), typeof(VirtualBox.Interop.V7_1_8.IExtPackManager), typeof(VirtualBox.Interop.V7_1_8.IExtPackBase));
        AssertSurface(typeof(VirtualBox.Interop.V7_2_24.IVirtualBox), typeof(VirtualBox.Interop.V7_2_24.IExtPackManager), typeof(VirtualBox.Interop.V7_2_24.IExtPackBase));
    }

    [Fact]
    public void ExtensionPackModelPreservesValues()
    {
        var pack = new VirtualBoxExtensionPack("Oracle VM VirtualBox Extension Pack", "USB 2.0/3.0 and other features", "7.2.24", 170000, "PUEL", true, string.Empty);
        Assert.Equal("Oracle VM VirtualBox Extension Pack", pack.Name);
        Assert.Equal("7.2.24", pack.Version);
        Assert.Equal((uint)170000, pack.Revision);
        Assert.True(pack.Usable);
        Assert.Equal(string.Empty, pack.WhyUnusable);
    }

    private static void AssertSurface(Type virtualBox, Type manager, Type pack)
    {
        AssertOut(virtualBox, "ExtensionPackManager", typeof(IntPtr));
        AssertOut(manager, "InstalledExtPacks", typeof(IntPtr));
        AssertOut(pack, "Name", typeof(IntPtr));
        AssertOut(pack, "Description", typeof(IntPtr));
        AssertOut(pack, "Version", typeof(IntPtr));
        AssertOut(pack, "Revision", typeof(uint));
        AssertOut(pack, "Edition", typeof(IntPtr));
        AssertOut(pack, "Usable", typeof(int));
        AssertOut(pack, "WhyUnusable", typeof(IntPtr));
    }

    private static void AssertOut(Type declaringType, string name, Type valueType)
    {
        var method = declaringType.GetMethod(name, new[] { valueType.MakeByRefType() });
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }
    [Fact]
    public void ExtensionPackInstallAndUninstallExposeProgressOperations()
    {
        var install = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.InstallExtensionPack));
        Assert.NotNull(install);
        Assert.Equal(typeof(VirtualBoxProgress), install!.ReturnType);
        Assert.Equal(new[] { typeof(string), typeof(bool), typeof(string) }, System.Linq.Enumerable.Select(install.GetParameters(), parameter => parameter.ParameterType));
        var uninstall = typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.UninstallExtensionPack));
        Assert.NotNull(uninstall);
        Assert.Equal(typeof(VirtualBoxProgress), uninstall!.ReturnType);
        Assert.Equal(new[] { typeof(string), typeof(bool), typeof(string) }, System.Linq.Enumerable.Select(uninstall.GetParameters(), parameter => parameter.ParameterType));
    }

    [Fact]
    public void ExtensionPackOperationsRejectBlankIdentifiersBeforeComAccess()
    {
        var connection = (VirtualBoxConnection)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxConnection));
        Assert.Throws<ArgumentException>(() => connection.InstallExtensionPack(" "));
        Assert.Throws<ArgumentException>(() => connection.UninstallExtensionPack(" "));
    }

    [Fact]
    public void ExtensionPackLifecycleAndProgressContractsMatchAcrossReleases()
    {
        AssertLifecycle(typeof(VirtualBox.Interop.V6_1_4.IExtPackManager), typeof(VirtualBox.Interop.V6_1_4.IExtPackFile), typeof(VirtualBox.Interop.V6_1_4.IProgress));
        AssertLifecycle(typeof(VirtualBox.Interop.V7_0_6.IExtPackManager), typeof(VirtualBox.Interop.V7_0_6.IExtPackFile), typeof(VirtualBox.Interop.V7_0_6.IProgress));
        AssertLifecycle(typeof(VirtualBox.Interop.V7_1_8.IExtPackManager), typeof(VirtualBox.Interop.V7_1_8.IExtPackFile), typeof(VirtualBox.Interop.V7_1_8.IProgress));
        AssertLifecycle(typeof(VirtualBox.Interop.V7_2_24.IExtPackManager), typeof(VirtualBox.Interop.V7_2_24.IExtPackFile), typeof(VirtualBox.Interop.V7_2_24.IProgress));
    }

    private static void AssertLifecycle(Type manager, Type file, Type progress)
    {
        AssertMethod(manager, "OpenExtPackFile", typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertMethod(manager, "Uninstall", typeof(IntPtr), typeof(int), typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertMethod(file, "Install", typeof(int), typeof(IntPtr), typeof(IntPtr).MakeByRefType());
        AssertOut(progress, "Completed", typeof(int));
        AssertOut(progress, "Percent", typeof(uint));
        AssertOut(progress, "ResultCode", typeof(int));
        Assert.Equal(typeof(int), progress.GetMethod("WaitForCompletion", new[] { typeof(int) })!.ReturnType);
        Assert.Equal(Guid.Parse("d7b98d2b-30e8-447e-99cb-e31becae6ae4"), progress.GUID);
    }

    private static void AssertMethod(Type declaringType, string name, params Type[] parameterTypes)
    {
        var method = declaringType.GetMethod(name, parameterTypes);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
    }

}
