using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineMediumAttachmentIntegrationTests
{
    [Fact]
    public void ManagedMediumEnumsMatchAllGeneratedReleaseFamilies()
    {
        foreach (var deviceType in Enum.GetValues<VirtualBoxDeviceType>())
        {
            Assert.Equal((int)deviceType, (int)Enum.Parse<VirtualBox.Interop.V6_1_4.DeviceType>(deviceType.ToString()));
            Assert.Equal((int)deviceType, (int)Enum.Parse<VirtualBox.Interop.V7_0_6.DeviceType>(deviceType.ToString()));
            Assert.Equal((int)deviceType, (int)Enum.Parse<VirtualBox.Interop.V7_1_8.DeviceType>(deviceType.ToString()));
            Assert.Equal((int)deviceType, (int)Enum.Parse<VirtualBox.Interop.V7_2_24.DeviceType>(deviceType.ToString()));
        }

        foreach (var accessMode in Enum.GetValues<VirtualBoxAccessMode>())
        {
            Assert.Equal((int)accessMode, (int)Enum.Parse<VirtualBox.Interop.V6_1_4.AccessMode>(accessMode.ToString()));
            Assert.Equal((int)accessMode, (int)Enum.Parse<VirtualBox.Interop.V7_0_6.AccessMode>(accessMode.ToString()));
            Assert.Equal((int)accessMode, (int)Enum.Parse<VirtualBox.Interop.V7_1_8.AccessMode>(accessMode.ToString()));
            Assert.Equal((int)accessMode, (int)Enum.Parse<VirtualBox.Interop.V7_2_24.AccessMode>(accessMode.ToString()));
        }
    }

    [RealVirtualBoxIntegrationFact]
    public void OpensAttachesAndDetachesMediumUsingWriteLockedMachine()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        var vboxManage = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "Oracle", "VirtualBox", "VBoxManage.exe");
        Assert.True(File.Exists(vboxManage), "The real-runtime harness must install VBoxManage before this test.");

        var id = Guid.NewGuid().ToString("N");
        var machineName = "VirtualBox.PowerShell.MediumAttachment." + id;
        var baseFolder = Path.Combine(Path.GetTempPath(), machineName + ".base");
        var settingsFile = Path.Combine(baseFolder, machineName, machineName + ".vbox");
        var diskPath = Path.Combine(Path.GetTempPath(), machineName + ".vdi");
        Directory.CreateDirectory(baseFolder);

        RunVBoxManage(vboxManage, "createhd", "--filename", diskPath, "--size", "16", "--format", "VDI");

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        using var machine = connection.CreateMachine(new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile));
        VirtualBoxMedium? medium = null;
        var registered = false;
        var attached = false;
        const string controllerName = "SDK SATA Controller";

        try
        {
            connection.RegisterMachine(machine);
            registered = true;
            machine.AddStorageController(controllerName, VirtualBoxStorageBus.SATA);

            medium = connection.OpenMedium(diskPath, VirtualBoxDeviceType.HardDisk, VirtualBoxAccessMode.ReadWrite);
            Assert.True(string.Equals(Path.GetFullPath(diskPath), Path.GetFullPath(medium.Location), StringComparison.OrdinalIgnoreCase));
            Assert.Equal(VirtualBoxDeviceType.HardDisk, medium.DeviceType);
            Assert.NotEqual(VirtualBoxMediumState.Inaccessible, medium.State);
            Assert.Equal(16L * 1024 * 1024, medium.LogicalSize);
            Assert.False(medium.IsReadOnly);

            machine.AttachDevice(controllerName, 0, 0, VirtualBoxDeviceType.HardDisk, medium);
            attached = true;

            var attachment = Assert.Single(machine.GetMediumAttachments().Where(item =>
                item.Controller == controllerName && item.Port == 0 && item.Device == 0));
            Assert.Equal(VirtualBoxDeviceType.HardDisk.ToString(), attachment.DeviceType);
            Assert.True(string.Equals(Path.GetFullPath(diskPath), Path.GetFullPath(attachment.MediumLocation!), StringComparison.OrdinalIgnoreCase));

            machine.DetachDevice(controllerName, 0, 0);
            attached = false;
            Assert.False(machine.GetMediumAttachments().Any(item =>
                item.Controller == controllerName && item.Port == 0 && item.Device == 0));
            machine.RemoveStorageController(controllerName);
        }
        finally
        {
            try
            {
                if (attached)
                    machine.DetachDevice(controllerName, 0, 0);
            }
            finally
            {
                try
                {
                    if (registered)
                    {
                        using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                        cleanup.WaitForCompletion(120_000);
                        Assert.True(cleanup.IsCompleted, "Medium-attachment integration VM cleanup should complete.");
                        Assert.False(File.Exists(settingsFile), "Medium-attachment integration VM settings file should be deleted.");
                    }
                }
                finally
                {
                    try
                    {
                        medium?.Dispose();
                    }
                    finally
                    {
                        if (File.Exists(diskPath))
                            RunVBoxManage(vboxManage, "closemedium", "disk", diskPath, "--delete");
                        if (Directory.Exists(baseFolder) && !File.Exists(settingsFile))
                            Directory.Delete(baseFolder, recursive: true);
                    }
                }
            }
        }
    }

    private static void RunVBoxManage(string executable, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo);
        Assert.NotNull(process);
        var output = process!.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        Assert.True(process.WaitForExit(60_000), "VBoxManage did not complete within one minute.");
        Assert.True(process.ExitCode == 0, "VBoxManage failed. stdout: " + output + " stderr: " + error);
    }
}
