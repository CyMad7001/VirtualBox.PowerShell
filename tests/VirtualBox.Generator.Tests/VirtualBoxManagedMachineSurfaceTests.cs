using System;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxManagedMachineSurfaceTests
{
    [Fact]
    public void MachineExposesCommonManagedConfigurationProperties()
    {
        var properties = typeof(VirtualBoxMachine).GetProperties().Select(property => property.Name).ToArray();
        Assert.Contains("SettingsFilePath", properties);
        Assert.Contains("SnapshotFolder", properties);
        Assert.Contains("CPUExecutionCap", properties);
    }
}
