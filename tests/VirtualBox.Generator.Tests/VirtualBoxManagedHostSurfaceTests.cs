using System;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxManagedHostSurfaceTests
{
    [Fact]
    public void ConnectionExposesReleaseNeutralHostAndSystemPropertiesSnapshots()
    {
        Assert.Equal(typeof(VirtualBoxHost), typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetHostInfo))!.ReturnType);
        Assert.Equal(typeof(VirtualBoxSystemProperties), typeof(VirtualBoxConnection).GetMethod(nameof(VirtualBoxConnection.GetSystemPropertiesInfo))!.ReturnType);
    }

    [Fact]
    public void HostSnapshotExposesTheCommonManagedHardwareAndOperatingSystemSurface()
    {
        AssertProperties(typeof(VirtualBoxHost), "ProcessorCount", "ProcessorOnlineCount", "ProcessorCoreCount", "ProcessorOnlineCoreCount",
            "MemorySize", "MemoryAvailable", "OperatingSystem", "OSVersion", "UTCTime");
    }

    [Fact]
    public void SystemPropertiesSnapshotExposesTheCommonManagedLimitsAndDefaults()
    {
        AssertProperties(typeof(VirtualBoxSystemProperties), "MinGuestRAM", "MaxGuestRAM", "MinGuestCPUCount",
            "MaxGuestCPUCount", "MaxGuestMonitors", "DefaultMachineFolder", "DefaultHardDiskFormat");
    }

    private static void AssertProperties(Type type, params string[] names)
    {
        var actual = type.GetProperties().Select(property => property.Name).ToArray();
        foreach (var name in names)
            Assert.Contains(name, actual);
    }
}
