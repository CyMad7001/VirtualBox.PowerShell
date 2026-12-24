using System;
using System.IO;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineStorageControllerIntegrationTests
{
    [Fact]
    public void ManagedStorageEnumsMatchAllGeneratedReleaseFamilies()
    {
        foreach (var bus in Enum.GetValues<VirtualBoxStorageBus>())
        {
            Assert.Equal((int)bus, (int)Enum.Parse<VirtualBox.Interop.V6_1_4.StorageBus>(bus.ToString()));
            Assert.Equal((int)bus, (int)Enum.Parse<VirtualBox.Interop.V7_0_6.StorageBus>(bus.ToString()));
            Assert.Equal((int)bus, (int)Enum.Parse<VirtualBox.Interop.V7_1_8.StorageBus>(bus.ToString()));
            Assert.Equal((int)bus, (int)Enum.Parse<VirtualBox.Interop.V7_2_24.StorageBus>(bus.ToString()));
        }

        foreach (var controllerType in Enum.GetValues<VirtualBoxStorageControllerType>())
        {
            Assert.Equal((int)controllerType, (int)Enum.Parse<VirtualBox.Interop.V6_1_4.StorageControllerType>(controllerType.ToString()));
            Assert.Equal((int)controllerType, (int)Enum.Parse<VirtualBox.Interop.V7_0_6.StorageControllerType>(controllerType.ToString()));
            Assert.Equal((int)controllerType, (int)Enum.Parse<VirtualBox.Interop.V7_1_8.StorageControllerType>(controllerType.ToString()));
            Assert.Equal((int)controllerType, (int)Enum.Parse<VirtualBox.Interop.V7_2_24.StorageControllerType>(controllerType.ToString()));
        }
    }

    [RealVirtualBoxIntegrationFact]
    public void AddsConfiguresAndRemovesStorageControllerUsingWriteLockedMachine()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var machineName = "VirtualBox.PowerShell.StorageController." + Guid.NewGuid().ToString("N");
        var settingsFile = Path.Combine(Path.GetTempPath(), machineName + ".vbox");
        using var machine = connection.CreateMachine(new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile));
        var registered = false;

        try
        {
            connection.RegisterMachine(machine);
            registered = true;

            const string controllerName = "SDK SATA Controller";
            machine.AddStorageController(controllerName, VirtualBoxStorageBus.SATA);
            machine.SetStorageControllerType(controllerName, VirtualBoxStorageControllerType.IntelAhci);
            machine.SetStorageControllerPortCount(controllerName, 4);
            machine.SetStorageControllerUseHostIOCache(controllerName, true);
            machine.SetStorageControllerBootable(controllerName, true);

            var controller = Assert.Single(machine.GetStorageControllers().Where(item => item.Name == controllerName));
            Assert.Equal("SATA", controller.Bus);
            Assert.Equal("IntelAhci", controller.ControllerType);
            Assert.Equal(4u, controller.PortCount);
            Assert.True(controller.UseHostIOCache);
            Assert.True(controller.Bootable);

            machine.RemoveStorageController(controllerName);
            Assert.False(machine.GetStorageControllers().Any(item => item.Name == controllerName));
        }
        finally
        {
            if (registered)
            {
                using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                cleanup.WaitForCompletion(120_000);
                Assert.True(cleanup.IsCompleted, "Storage-controller integration VM cleanup should complete.");
                Assert.False(File.Exists(settingsFile), "Storage-controller integration VM settings file should be deleted.");
            }
        }
    }
}
