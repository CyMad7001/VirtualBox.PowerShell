using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineOpenIntegrationTests
{
    [RealVirtualBoxIntegrationFact]
    public void OpensAndRegistersUnregisteredMachineSettingsFile()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        var vboxManage = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Oracle", "VirtualBox", "VBoxManage.exe");
        Assert.True(File.Exists(vboxManage), "The real-runtime harness must install VBoxManage before this test.");

        var machineName = "VirtualBox.PowerShell.OpenMachine." + Guid.NewGuid().ToString("N");
        var baseFolder = Path.Combine(Path.GetTempPath(), machineName + ".base");
        var machineFolder = Path.Combine(baseFolder, machineName);
        var settingsFile = Path.Combine(machineFolder, machineName + ".vbox");
        Directory.CreateDirectory(baseFolder);

        var startInfo = new ProcessStartInfo(vboxManage)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("createvm");
        startInfo.ArgumentList.Add("--name");
        startInfo.ArgumentList.Add(machineName);
        startInfo.ArgumentList.Add("--basefolder");
        startInfo.ArgumentList.Add(baseFolder);

        using var process = Process.Start(startInfo);
        Assert.NotNull(process);
        var standardOutput = process!.StandardOutput.ReadToEnd();
        var standardError = process.StandardError.ReadToEnd();
        Assert.True(process.WaitForExit(60_000), "VBoxManage createvm did not complete within one minute.");
        Assert.True(process.ExitCode == 0,
            "VBoxManage createvm failed. stdout: " + standardOutput + " stderr: " + standardError);
        Assert.True(File.Exists(settingsFile), "VBoxManage createvm should create an unregistered .vbox settings file.");

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        VirtualBoxMachine? machine = null;
        var registered = false;
        try
        {
            machine = connection.OpenMachine(settingsFile);
            Assert.Equal(machineName, machine.Name);
            Assert.False(string.IsNullOrWhiteSpace(machine.Id));
            Assert.Equal(settingsFile, machine.SettingsFilePath);

            connection.RegisterMachine(machine);
            registered = true;
            using var found = connection.FindMachine(machine.Id);
            Assert.Equal(machine.Id, found.Id);
            Assert.Equal(machineName, found.Name);
        }
        finally
        {
            try
            {
                if (registered && machine is not null)
                {
                    using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                    cleanup.WaitForCompletion(120_000);
                    Assert.True(cleanup.IsCompleted, "OpenMachine integration VM cleanup should complete.");
                    Assert.False(File.Exists(settingsFile), "OpenMachine integration cleanup should remove the .vbox file.");
                }
            }
            finally
            {
                machine?.Dispose();
                if (!registered && Directory.Exists(baseFolder))
                    Directory.Delete(baseFolder, recursive: true);
            }
        }
    }
}
