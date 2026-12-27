using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxHostSystemPropertiesContractTests
{
    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void HostContract_ExposesTheCommonReadOnlyHardwareAndOperatingSystemMembers(string release)
    {
        var (host, _) = GetContracts(release);

        Assert.True(host.IsInterface);
        Assert.NotEqual(Guid.Empty, host.GUID);
        Assert.NotNull(host.GetCustomAttribute<ComImportAttribute>());

        AssertOutParameter(host, "ProcessorCount", typeof(uint));
        AssertOutParameter(host, "ProcessorCoreCount", typeof(uint));
        AssertOutParameter(host, "ProcessorOnlineCount", typeof(uint));
        AssertOutParameter(host, "MemorySize", typeof(uint));
        AssertOutParameter(host, "MemoryAvailable", typeof(uint));
        AssertOutParameter(host, "OperatingSystem", typeof(IntPtr));
        AssertOutParameter(host, "OSVersion", typeof(IntPtr));
        AssertOutParameter(host, "UTCTime", typeof(long));
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void SystemPropertiesContract_ExposesTheCommonGuestLimitsAndDefaults(string release)
    {
        var (_, properties) = GetContracts(release);

        Assert.True(properties.IsInterface);
        Assert.NotEqual(Guid.Empty, properties.GUID);
        Assert.NotNull(properties.GetCustomAttribute<ComImportAttribute>());

        AssertOutParameter(properties, "MinGuestRAM", typeof(uint));
        AssertOutParameter(properties, "MaxGuestRAM", typeof(uint));
        AssertOutParameter(properties, "MinGuestVRAM", typeof(uint));
        AssertOutParameter(properties, "MaxGuestVRAM", typeof(uint));
        AssertOutParameter(properties, "InfoVDSize", typeof(long));
        AssertOutParameter(properties, "FreeDiskSpaceWarning", typeof(long));
        AssertOutParameter(properties, "FreeDiskSpacePercentWarning", typeof(uint));
        AssertOutParameter(properties, "FreeDiskSpaceError", typeof(long));
        AssertOutParameter(properties, "FreeDiskSpacePercentError", typeof(uint));
        AssertOutParameter(properties, "LogHistoryCount", typeof(uint));
        AssertOutParameter(properties, "LoggingLevel", typeof(IntPtr));
        AssertOutParameter(properties, "VRDEAuthLibrary", typeof(IntPtr));
        AssertOutParameter(properties, "WebServiceAuthLibrary", typeof(IntPtr));
        AssertOutParameter(properties, "DefaultVRDEExtPack", typeof(IntPtr));
        AssertOutParameter(properties, "AutostartDatabasePath", typeof(IntPtr));
        AssertOutParameter(properties, "DefaultAdditionsISO", typeof(IntPtr));
        AssertOutParameter(properties, "DefaultFrontend", typeof(IntPtr));
        AssertOutParameter(properties, "ProxyURL", typeof(IntPtr));
        AssertOutParameter(properties, "MinGuestCPUCount", typeof(uint));
        AssertOutParameter(properties, "MaxGuestCPUCount", typeof(uint));
        AssertOutParameter(properties, "MaxGuestMonitors", typeof(uint));
        AssertOutParameter(properties, "DefaultMachineFolder", typeof(IntPtr));
        AssertOutParameter(properties, "DefaultHardDiskFormat", typeof(IntPtr));
    }

    [Fact]
    public void UnsupportedDiskThresholdsAreRepresentedAsNullableValues()
    {
        Assert.Equal(typeof(long?), typeof(VirtualBox.Runtime.VirtualBoxSystemProperties).GetProperty("FreeDiskSpaceWarning")!.PropertyType);
        Assert.Equal(typeof(uint?), typeof(VirtualBox.Runtime.VirtualBoxSystemProperties).GetProperty("FreeDiskSpacePercentWarning")!.PropertyType);
        Assert.Equal(typeof(long?), typeof(VirtualBox.Runtime.VirtualBoxSystemProperties).GetProperty("FreeDiskSpaceError")!.PropertyType);
        Assert.Equal(typeof(uint?), typeof(VirtualBox.Runtime.VirtualBoxSystemProperties).GetProperty("FreeDiskSpacePercentError")!.PropertyType);
    }

    private static (Type Host, Type SystemProperties) GetContracts(string release) => release switch
    {
        "6.1.4" => (typeof(VirtualBox.Interop.V6_1_4.IHost), typeof(VirtualBox.Interop.V6_1_4.ISystemProperties)),
        "7.0.6" => (typeof(VirtualBox.Interop.V7_0_6.IHost), typeof(VirtualBox.Interop.V7_0_6.ISystemProperties)),
        "7.1.8" => (typeof(VirtualBox.Interop.V7_1_8.IHost), typeof(VirtualBox.Interop.V7_1_8.ISystemProperties)),
        "7.2.24" => (typeof(VirtualBox.Interop.V7_2_24.IHost), typeof(VirtualBox.Interop.V7_2_24.ISystemProperties)),
        _ => throw new ArgumentOutOfRangeException(nameof(release), release, "Unknown test release.")
    };

    private static void AssertOutParameter(Type contract, string methodName, Type parameterType)
    {
        var method = contract.GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.Public,
            binder: null,
            types: new[] { parameterType.MakeByRefType() },
            modifiers: null);

        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
        var parameter = Assert.Single(method.GetParameters());
        Assert.True(parameter.IsOut);
        Assert.Equal(parameterType.MakeByRefType(), parameter.ParameterType);
    }
}
