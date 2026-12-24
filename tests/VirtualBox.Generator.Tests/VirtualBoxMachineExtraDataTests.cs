using System;
using System.IO;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineExtraDataTests
{
    [Fact]
    public void MachineExposesValidatedExtraDataSetter()
    {
        var method = typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetExtraData));
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        var parameters = method.GetParameters();
        Assert.Equal(2, parameters.Length);
        Assert.Equal(typeof(string), parameters[0].ParameterType);
        Assert.Equal(typeof(string), parameters[1].ParameterType);
    }

    [RealVirtualBoxIntegrationFact]
    public void SetsReadsAndRemovesMachineExtraDataOnInstalledVirtualBox()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var machineName = "VirtualBox.PowerShell.ExtraData." + Guid.NewGuid().ToString("N");
        var settingsFile = Path.Combine(Path.GetTempPath(), machineName + ".vbox");
        var key = "org.virtualbox.powershell.integration." + Guid.NewGuid().ToString("N");
        const string value = "managed-sdk-value-π";
        var options = new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile);
        using var machine = connection.CreateMachine(options);
        var registered = false;

        try
        {
            connection.RegisterMachine(machine);
            registered = true;

            machine.SetExtraData(key, value);
            machine.SaveSettings();
            Assert.Equal(value, machine.GetExtraData(key));

            machine.SetExtraData(key, string.Empty);
            machine.SaveSettings();
            Assert.Equal(string.Empty, machine.GetExtraData(key));
        }
        finally
        {
            if (registered)
            {
                using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                cleanup.WaitForCompletion(120_000);
                Assert.True(cleanup.IsCompleted, "Extra-data integration VM cleanup should complete.");
                Assert.False(File.Exists(settingsFile), "Extra-data integration VM settings file should be deleted.");
            }
        }
    }
}
