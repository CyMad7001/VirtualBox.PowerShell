using System;
using System.IO;
using System.Runtime.CompilerServices;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineSnapshotFolderTests
{
    [Fact]
    public void MachineExposesSnapshotFolderSetter()
    {
        var method = typeof(VirtualBoxMachine).GetMethod(nameof(VirtualBoxMachine.SetSnapshotFolder));

        Assert.NotNull(method);
        Assert.Equal(typeof(void), method!.ReturnType);
        Assert.Equal(typeof(string), method.GetParameters()[0].ParameterType);
    }

    [Fact]
    public void RejectsNullSnapshotFolderBeforeAccessingComObject()
    {
        var machine = (VirtualBoxMachine)RuntimeHelpers.GetUninitializedObject(typeof(VirtualBoxMachine));

        Assert.Throws<ArgumentNullException>(() => machine.SetSnapshotFolder(null!));
    }

    [RealVirtualBoxIntegrationFact]
    public void SetsAndReadsSnapshotFolderOnInstalledVirtualBox()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var machineName = "VirtualBox.PowerShell.SnapshotFolder." + Guid.NewGuid().ToString("N");
        var settingsFile = Path.Combine(Path.GetTempPath(), machineName + ".vbox");
        var snapshotFolder = Path.Combine(Path.GetTempPath(), machineName + ".Snapshots");
        var options = new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile);
        using var machine = connection.CreateMachine(options);
        var registered = false;

        try
        {
            connection.RegisterMachine(machine);
            registered = true;

            Directory.CreateDirectory(snapshotFolder);
            machine.SetSnapshotFolder(snapshotFolder);
            machine.SaveSettings();

            Assert.Equal(
                Path.GetFullPath(snapshotFolder),
                Path.GetFullPath(machine.SnapshotFolder));
        }
        finally
        {
            try
            {
                if (registered)
                {
                    using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                    cleanup.WaitForCompletion(120_000);
                    Assert.True(cleanup.IsCompleted, "Snapshot-folder integration VM cleanup should complete.");
                    Assert.False(File.Exists(settingsFile), "Snapshot-folder integration VM settings file should be deleted.");
                }
            }
            finally
            {
                if (Directory.Exists(snapshotFolder))
                    Directory.Delete(snapshotFolder, recursive: true);
            }
        }
    }
}
