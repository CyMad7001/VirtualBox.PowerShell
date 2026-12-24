using System;
using System.IO;
using System.Runtime.CompilerServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineCpuExecutionCapTests
{
    [Fact]
    public void MachineExposesCpuExecutionCapSetter()
    {
        var method = typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetCPUExecutionCap));

        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(new[] { typeof(uint) }, Array.ConvertAll(method.GetParameters(), parameter => parameter.ParameterType));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(101u)]
    public void RejectsCpuExecutionCapOutsideVirtualBoxRange(uint value)
    {
        var machine = (VirtualBoxMachine)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));

        Assert.Throws<ArgumentOutOfRangeException>(() => machine.SetCPUExecutionCap(value));
    }

    [RealVirtualBoxIntegrationFact]
    public void SetsAndReadsCpuExecutionCapOnInstalledVirtualBox()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var machineName = "VirtualBox.PowerShell.CpuCap." + Guid.NewGuid().ToString("N");
        var settingsFile = Path.Combine(Path.GetTempPath(), machineName + ".vbox");
        var options = new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile);
        using var machine = connection.CreateMachine(options);
        var registered = false;
        uint? originalCap = null;

        try
        {
            connection.RegisterMachine(machine);
            registered = true;

            originalCap = machine.CPUExecutionCap;
            machine.SetCPUExecutionCap(65);
            machine.SaveSettings();

            Assert.Equal(65u, machine.CPUExecutionCap);
        }
        finally
        {
            if (registered)
            {
                try
                {
                    if (originalCap.HasValue)
                    {
                        machine.SetCPUExecutionCap(originalCap.Value);
                        machine.SaveSettings();
                    }
                }
                finally
                {
                    using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                    cleanup.WaitForCompletion(120_000);
                    Assert.True(cleanup.IsCompleted, "CPU execution-cap integration VM cleanup should complete.");
                    Assert.False(File.Exists(settingsFile), "CPU execution-cap integration VM settings file should be deleted.");
                }
            }
        }
    }
}
