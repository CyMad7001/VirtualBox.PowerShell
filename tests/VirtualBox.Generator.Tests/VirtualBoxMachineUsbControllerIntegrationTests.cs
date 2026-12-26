using System;
using System.IO;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineUsbControllerIntegrationTests
{
    [Fact]
    public void ManagedUsbControllerEnumsMatchAllGeneratedReleaseFamilies()
    {
        foreach (var controllerType in Enum.GetValues<VirtualBoxUsbControllerType>())
        {
            Assert.Equal((int)controllerType, (int)Enum.Parse<VirtualBox.Interop.V6_1_4.USBControllerType>(controllerType.ToString()));
            Assert.Equal((int)controllerType, (int)Enum.Parse<VirtualBox.Interop.V7_0_6.USBControllerType>(controllerType.ToString()));
            Assert.Equal((int)controllerType, (int)Enum.Parse<VirtualBox.Interop.V7_1_8.USBControllerType>(controllerType.ToString()));
            Assert.Equal((int)controllerType, (int)Enum.Parse<VirtualBox.Interop.V7_2_24.USBControllerType>(controllerType.ToString()));
        }
    }

    [RealVirtualBoxIntegrationFact]
    public void AddsQueriesAndRemovesUsbControllerWithTypedComLeases()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var machineName = "VirtualBox.PowerShell.UsbController." + Guid.NewGuid().ToString("N");
        var settingsFile = Path.Combine(Path.GetTempPath(), machineName + ".vbox");
        using var machine = connection.CreateMachine(new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile));
        var registered = false;

        try
        {
            connection.RegisterMachine(machine);
            registered = true;

            const string controllerName = "SDK USB Controller";
            if (apiVersion!.StartsWith("6.1", StringComparison.OrdinalIgnoreCase))
                AssertTypedUsbController<VirtualBox.Interop.V6_1_4.IUSBController>(machine, controllerName, value => ReadControllerType(value, "6.1"));
            else if (apiVersion!.StartsWith("7.0", StringComparison.OrdinalIgnoreCase))
                AssertTypedUsbController<VirtualBox.Interop.V7_0_6.IUSBController>(machine, controllerName, value => ReadControllerType(value, "7.0"));
            else if (apiVersion!.StartsWith("7.1", StringComparison.OrdinalIgnoreCase))
                AssertTypedUsbController<VirtualBox.Interop.V7_1_8.IUSBController>(machine, controllerName, value => ReadControllerType(value, "7.1"));
            else if (apiVersion!.StartsWith("7.2", StringComparison.OrdinalIgnoreCase))
                AssertTypedUsbController<VirtualBox.Interop.V7_2_24.IUSBController>(machine, controllerName, value => ReadControllerType(value, "7.2"));
            else
                throw new NotSupportedException("The USB controller integration test does not recognize this VirtualBox release.");

            var snapshot = Assert.Single(machine.GetUsbControllers().Where(item => item.Name == controllerName));
            Assert.Equal("XHCI", snapshot.Type);
            Assert.Equal((uint)1, machine.GetUsbControllerCountByType(VirtualBoxUsbControllerType.XHCI));

            machine.RemoveUsbController(controllerName);
            Assert.DoesNotContain(machine.GetUsbControllers(), item => item.Name == controllerName);
            Assert.Equal((uint)0, machine.GetUsbControllerCountByType(VirtualBoxUsbControllerType.XHCI));
        }
        finally
        {
            if (registered)
            {
                using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                cleanup.WaitForCompletion(120_000);
                Assert.True(cleanup.IsCompleted, "USB-controller integration VM cleanup should complete.");
                Assert.False(File.Exists(settingsFile), "USB-controller integration VM settings file should be deleted.");
            }
        }
    }

    private static void AssertTypedUsbController<TInterface>(
        VirtualBoxMachine machine,
        string name,
        Func<TInterface, int> readType)
        where TInterface : class
    {
        using (var added = machine.AddUsbControllerInterface<TInterface>(name, VirtualBoxUsbControllerType.XHCI))
            Assert.Equal((int)VirtualBoxUsbControllerType.XHCI, readType(added.Value));

        using var queried = machine.GetUsbControllerInterface<TInterface>(name);
        Assert.Equal((int)VirtualBoxUsbControllerType.XHCI, readType(queried.Value));
    }

    private static int ReadControllerType(VirtualBox.Interop.V6_1_4.IUSBController controller, string release)
    {
        var result = controller.Type(out var type);
        Assert.True(result >= 0, "IUSBController.Type (" + release + ") failed: 0x" + result.ToString("X8"));
        return (int)type;
    }

    private static int ReadControllerType(VirtualBox.Interop.V7_0_6.IUSBController controller, string release)
    {
        var result = controller.Type(out var type);
        Assert.True(result >= 0, "IUSBController.Type (" + release + ") failed: 0x" + result.ToString("X8"));
        return (int)type;
    }

    private static int ReadControllerType(VirtualBox.Interop.V7_1_8.IUSBController controller, string release)
    {
        var result = controller.Type(out var type);
        Assert.True(result >= 0, "IUSBController.Type (" + release + ") failed: 0x" + result.ToString("X8"));
        return (int)type;
    }

    private static int ReadControllerType(VirtualBox.Interop.V7_2_24.IUSBController controller, string release)
    {
        var result = controller.Type(out var type);
        Assert.True(result >= 0, "IUSBController.Type (" + release + ") failed: 0x" + result.ToString("X8"));
        return (int)type;
    }
}
