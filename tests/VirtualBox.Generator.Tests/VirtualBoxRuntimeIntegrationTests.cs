using System;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class RealVirtualBoxIntegrationFactAttribute : FactAttribute
{
    public RealVirtualBoxIntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("VBOX_RUN_REAL_COM_INTEGRATION") != "1")
            Skip = "Runs only in the opt-in Windows workflow with VirtualBox installed.";
    }
}

public sealed class VirtualBoxRuntimeIntegrationTests
{
    [RealVirtualBoxIntegrationFact]
    public void ConnectsAndExercisesTheInstalledVirtualBoxRuntime()
    {
        var machineName = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_MACHINE_NAME");
        Assert.False(string.IsNullOrWhiteSpace(machineName));

        using var connection = VirtualBoxConnection.Connect("7.2.24");

        Assert.StartsWith("7.2.24", connection.Version);
        Assert.IsAssignableFrom<VirtualBox.Interop.V7_2_24.IVirtualBox>(connection.RawObject);
        Assert.False(string.IsNullOrWhiteSpace(connection.HomeFolder));

        using var host = connection.GetHostObject();
        using var systemProperties = connection.GetSystemPropertiesObject();
        Assert.NotNull(host.Value);
        Assert.NotNull(systemProperties.Value);

        using var machine = connection.FindMachine(machineName!);
        Assert.Equal(machineName, machine.Name);
        Assert.False(string.IsNullOrWhiteSpace(machine.Id));
        Assert.Equal(VirtualBox.Interop.V7_2_24.MachineState.PoweredOff, machine.State);
        Assert.True(machine.CPUCount > 0);
        Assert.True(machine.MemorySize > 0);
        machine.SaveSettings();
    }
}
