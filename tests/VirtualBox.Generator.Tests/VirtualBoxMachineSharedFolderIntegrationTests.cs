using System;
using System.IO;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineSharedFolderIntegrationTests
{
    [RealVirtualBoxIntegrationFact]
    public void CreatesListsAndRemovesMachineSharedFolderUsingWriteLockedMachine()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));
        var id = Guid.NewGuid().ToString("N");
        var machineName = "VirtualBox.PowerShell.SharedFolder." + id;
        var baseFolder = Path.Combine(Path.GetTempPath(), machineName + ".base");
        var settingsFile = Path.Combine(baseFolder, machineName, machineName + ".vbox");
        var sharedPath = Path.Combine(Path.GetTempPath(), machineName + ".share");
        Directory.CreateDirectory(baseFolder);
        Directory.CreateDirectory(sharedPath);

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        using var machine = connection.CreateMachine(new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile));
        var registered = false;
        var created = false;
        const string shareName = "SDKSharedFolder";
        try
        {
            connection.RegisterMachine(machine);
            registered = true;
            machine.CreateSharedFolder(shareName, sharedPath, writable: true, autoMount: true, autoMountPoint: "sdk-share");
            created = true;

            var sharedFolder = Assert.Single(machine.GetSharedFolders().Where(item => item.Name == shareName));
            Assert.True(string.Equals(Path.GetFullPath(sharedPath), Path.GetFullPath(sharedFolder.HostPath), StringComparison.OrdinalIgnoreCase));
            Assert.True(sharedFolder.Writable);
            Assert.True(sharedFolder.AutoMount);
            Assert.Equal("sdk-share", sharedFolder.AutoMountPoint);

            machine.RemoveSharedFolder(shareName);
            created = false;
            Assert.DoesNotContain(machine.GetSharedFolders(), item => item.Name == shareName);
        }
        finally
        {
            try
            {
                if (created) machine.RemoveSharedFolder(shareName);
            }
            finally
            {
                try
                {
                    if (registered)
                    {
                        using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                        cleanup.WaitForCompletion(120_000);
                        Assert.True(cleanup.IsCompleted, "Shared-folder integration VM cleanup should complete.");
                        Assert.False(File.Exists(settingsFile), "Shared-folder integration VM settings file should be deleted.");
                    }
                }
                finally
                {
                    if (Directory.Exists(sharedPath)) Directory.Delete(sharedPath, recursive: true);
                    if (Directory.Exists(baseFolder) && !File.Exists(settingsFile)) Directory.Delete(baseFolder, recursive: true);
                }
            }
        }
    }
}
