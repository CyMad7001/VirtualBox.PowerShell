using System;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxHostUsbDeviceFilterIntegrationTests
{
    [RealVirtualBoxIntegrationFact]
    public void CreatesEnumeratesAndRemovesHostUsbDeviceFilter()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var name = "VirtualBox.PowerShell.Integration." + Guid.NewGuid().ToString("N");
        var before = connection.GetHostUsbDeviceFilters();
        var position = checked((uint)before.Count);
        var inserted = false;

        try
        {
            connection.AddHostUsbDeviceFilter(new VirtualBoxUsbDeviceFilterOptions
            {
                Name = name,
                Active = true,
                Action = VirtualBoxUsbDeviceFilterAction.Hold,
                VendorId = "FFFF",
                ProductId = "FFFF",
                Revision = "0001",
                Manufacturer = "VirtualBox.PowerShell SDK",
                Product = "Host filter integration test",
                SerialNumber = "SDK-" + Guid.NewGuid().ToString("N"),
                Port = "65535",
                Remote = "no",
                MaskedInterfaces = 0
            }, position);
            inserted = true;

            var actual = Assert.Single(connection.GetHostUsbDeviceFilters().Where(item => item.Name == name));
            Assert.True(actual.Active);
            Assert.Equal(VirtualBoxUsbDeviceFilterAction.Hold, actual.Action);
            Assert.Equal("FFFF", actual.VendorId);
            Assert.Equal("FFFF", actual.ProductId);
            Assert.Equal("0001", actual.Revision);
            Assert.Equal("VirtualBox.PowerShell SDK", actual.Manufacturer);
            Assert.Equal("Host filter integration test", actual.Product);
            Assert.True(actual.SerialNumber.StartsWith("SDK-", StringComparison.Ordinal));
            Assert.Equal("65535", actual.Port);
            Assert.Equal("no", actual.Remote);
            Assert.Equal(0u, actual.MaskedInterfaces);
        }
        finally
        {
            if (inserted)
            {
                var current = connection.GetHostUsbDeviceFilters();
                var index = current.Select((item, itemIndex) => new { item, itemIndex })
                    .Where(entry => entry.item.Name == name)
                    .Select(entry => (uint)entry.itemIndex)
                    .FirstOrDefault(uint.MaxValue);
                if (index != uint.MaxValue)
                    connection.RemoveHostUsbDeviceFilter(index);
            }
        }

        Assert.DoesNotContain(connection.GetHostUsbDeviceFilters(), item => item.Name == name);
    }
}
