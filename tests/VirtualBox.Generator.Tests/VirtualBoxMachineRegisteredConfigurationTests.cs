using System;
using System.IO;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineRegisteredConfigurationTests
{
    [RealVirtualBoxIntegrationFact]
    public void UpdatesRegisteredMachineConfigurationThroughWriteLockedProxy()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var machineName = "VirtualBox.PowerShell.RegisteredConfig." + Guid.NewGuid().ToString("N");
        var settingsFile = Path.Combine(Path.GetTempPath(), machineName + ".vbox");
        var options = new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile);
        using var machine = connection.CreateMachine(options);
        var registered = false;

        try
        {
            connection.RegisterMachine(machine);
            registered = true;

            var originalName = machine.Name;
            var originalDescription = machine.Description;
            var originalOsTypeId = machine.OSTypeId;
            var originalCpuCount = machine.CPUCount;
            var originalMemorySize = machine.MemorySize;
            var originalVramSize = machine.VRAMSize;
            var originalGroups = machine.GetGroups();

            try
            {
                var updatedName = machineName + ".Updated";
                const string updatedDescription = "Updated through a write-locked mutable machine proxy";
                var updatedGroups = new[] { "/VirtualBox.PowerShell.Integration" };

                machine.SetName(updatedName);
                machine.SetDescription(updatedDescription);
                machine.SetOSTypeId("Other_64");
                machine.SetGroups(updatedGroups);
                machine.SetCPUCount(2);
                machine.SetMemorySize(1024);
                machine.SetVRAMSize(32);

                Assert.Equal(updatedName, machine.Name);
                Assert.Equal(updatedDescription, machine.Description);
                Assert.Equal("Other_64", machine.OSTypeId);
                Assert.Equal(updatedGroups, machine.GetGroups());
                Assert.Equal(2u, machine.CPUCount);
                Assert.Equal(1024u, machine.MemorySize);
                Assert.Equal(32u, machine.VRAMSize);
            }
            finally
            {
                machine.SetName(originalName);
                machine.SetDescription(originalDescription);
                machine.SetOSTypeId(originalOsTypeId);
                machine.SetGroups(originalGroups);
                machine.SetCPUCount(originalCpuCount);
                machine.SetMemorySize(originalMemorySize);
                machine.SetVRAMSize(originalVramSize);
            }
        }
        finally
        {
            if (registered)
            {
                using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                cleanup.WaitForCompletion(120_000);
                Assert.True(cleanup.IsCompleted, "Registered configuration integration VM cleanup should complete.");
                Assert.False(File.Exists(settingsFile), "Registered configuration integration VM settings file should be deleted.");
            }
        }
    }
}
