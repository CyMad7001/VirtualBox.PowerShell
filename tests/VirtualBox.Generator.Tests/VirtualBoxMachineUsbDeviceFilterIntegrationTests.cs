using System;
using System.IO;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineUsbDeviceFilterIntegrationTests
{
    [RealVirtualBoxIntegrationFact]
    public void CreatesReadsUpdatesAndRemovesMachineUsbDeviceFilterUsingWriteLockedMachine()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));
        var id = Guid.NewGuid().ToString("N");
        var machineName = "VirtualBox.PowerShell.MachineUsbFilter." + id;
        var baseFolder = Path.Combine(Path.GetTempPath(), machineName + ".base");
        var settingsFile = Path.Combine(baseFolder, machineName, machineName + ".vbox");
        Directory.CreateDirectory(baseFolder);

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        using var machine = connection.CreateMachine(new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile));
        var registered = false;
        var created = false;
        var filterName = "SDKMachineFilter." + id;

        try
        {
            connection.RegisterMachine(machine);
            registered = true;
            var position = checked((uint)machine.GetUsbDeviceFilters().Count);
            machine.AddUsbDeviceFilter(new VirtualBoxMachineUsbDeviceFilterOptions
            {
                Name = filterName,
                Active = true,
                VendorId = "FFFF",
                ProductId = "FFFF",
                Revision = "0001",
                Manufacturer = "VirtualBox.PowerShell SDK",
                Product = "Machine filter integration test",
                SerialNumber = "SDK-" + id,
                Port = "1",
                Remote = "no",
                MaskedInterfaces = 0
            }, position);
            created = true;

            var actual = Assert.Single(machine.GetUsbDeviceFilters(), item => item.Name == filterName);
            Assert.True(actual.Active);
            Assert.Null(actual.Action);
            Assert.Equal("ffff", actual.VendorId);
            Assert.Equal("ffff", actual.ProductId);
            Assert.Equal("0001", actual.Revision);
            Assert.Equal("VirtualBox.PowerShell SDK", actual.Manufacturer);
            Assert.Equal("Machine filter integration test", actual.Product);
            Assert.Equal("SDK-" + id, actual.SerialNumber);
            Assert.Contains(actual.Port, new[] { "1", "0001" });
            Assert.Equal("no", actual.Remote);
            Assert.Equal(0u, actual.MaskedInterfaces);

            machine.UpdateUsbDeviceFilter(position, new VirtualBoxMachineUsbDeviceFilterOptions
            {
                Name = filterName,
                Active = false,
                Manufacturer = "Updated machine filter manufacturer",
                MaskedInterfaces = 1
            });

            var updated = Assert.Single(machine.GetUsbDeviceFilters(), item => item.Name == filterName);
            Assert.False(updated.Active);
            Assert.Null(updated.Action);
            Assert.Equal("Updated machine filter manufacturer", updated.Manufacturer);
            Assert.Equal("ffff", updated.VendorId);
            Assert.Equal("ffff", updated.ProductId);
            Assert.Equal("no", updated.Remote);
            Assert.Equal(actual.Port, updated.Port);
            Assert.Equal(1u, updated.MaskedInterfaces);

            machine.RemoveUsbDeviceFilter(position);
            created = false;
            Assert.DoesNotContain(machine.GetUsbDeviceFilters(), item => item.Name == filterName);
        }
        finally
        {
            try
            {
                if (created)
                {
                    var current = machine.GetUsbDeviceFilters();
                    var index = current.Select((item, itemIndex) => new { item, itemIndex })
                        .Where(entry => entry.item.Name == filterName)
                        .Select(entry => (uint)entry.itemIndex)
                        .FirstOrDefault(uint.MaxValue);
                    if (index != uint.MaxValue)
                        machine.RemoveUsbDeviceFilter(index);
                }
            }
            finally
            {
                try
                {
                    if (registered)
                    {
                        using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                        cleanup.WaitForCompletion(120_000);
                        Assert.True(cleanup.IsCompleted, "Machine USB filter integration VM cleanup should complete.");
                        Assert.False(File.Exists(settingsFile), "Machine USB filter integration VM settings file should be deleted.");
                    }
                }
                finally
                {
                    if (Directory.Exists(baseFolder) && !File.Exists(settingsFile))
                        Directory.Delete(baseFolder, recursive: true);
                }
            }
        }
    }
}
