using System;
using System.IO;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineNetworkAdapterIntegrationTests
{
    [RealVirtualBoxIntegrationFact]
    public void ConfiguresNetworkAdapterBeforeAndAfterMachineRegistration()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        var id = Guid.NewGuid().ToString("N");
        var machineName = "VirtualBox.PowerShell.NetworkAdapter." + id;
        var baseFolder = Path.Combine(Path.GetTempPath(), machineName + ".base");
        var settingsFile = Path.Combine(baseFolder, machineName, machineName + ".vbox");
        Directory.CreateDirectory(baseFolder);

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        using var machine = connection.CreateMachine(new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile));
        var registered = false;
        var macAddress = "080027" + id.Substring(0, 6).ToUpperInvariant();

        try
        {
            machine.SetNetworkAdapterConfiguration(0, new VirtualBoxNetworkAdapterConfiguration
            {
                AdapterType = "Am79C973",
                AttachmentType = "Internal",
                MACAddress = macAddress,
                InternalNetwork = "SDKInternal",
                CloudNetwork = string.Empty
            });
            machine.SaveSettings();
            if (apiVersion!.StartsWith("6.1", StringComparison.OrdinalIgnoreCase))
            {
                Assert.Throws<NotSupportedException>(() => machine.SetNetworkAdapterConfiguration(0, new VirtualBoxNetworkAdapterConfiguration
                {
                    HostOnlyNetwork = string.Empty
                }));
            }

            connection.RegisterMachine(machine);
            registered = true;

            machine.SetNetworkAdapterConfiguration(0, new VirtualBoxNetworkAdapterConfiguration
            {
                Enabled = true,
                CableConnected = true,
                PromiscuousModePolicy = "Deny",
                TraceEnabled = false,
                BootPriority = 1,
                LineSpeed = 1000
            });
            var hostOnlyNetworkSupported = !apiVersion!.StartsWith("6.1", StringComparison.OrdinalIgnoreCase);
            if (hostOnlyNetworkSupported)
            {
                try
                {
                    machine.SetNetworkAdapterConfiguration(0, new VirtualBoxNetworkAdapterConfiguration
                    {
                        HostOnlyNetwork = string.Empty
                    });
                }
                catch (NotSupportedException)
                {
                    hostOnlyNetworkSupported = false;
                }
            }

            var adapter = machine.GetNetworkAdapter(0);
            hostOnlyNetworkSupported = hostOnlyNetworkSupported && adapter.HostOnlyNetwork is not null;
            Assert.True(adapter.Enabled);
            Assert.Equal(macAddress.ToUpperInvariant(), adapter.MACAddress.ToUpperInvariant());
            Assert.Equal("Am79C973", adapter.AdapterType);
            Assert.Equal("Internal", adapter.AttachmentType);
            Assert.Equal("SDKInternal", adapter.InternalNetwork);
            Assert.Equal(string.Empty, adapter.CloudNetwork);
            if (hostOnlyNetworkSupported)
                Assert.Equal(string.Empty, adapter.HostOnlyNetwork);
            else
                Assert.Null(adapter.HostOnlyNetwork);
            Assert.Equal((uint)1000, adapter.LineSpeed);
            Assert.False(adapter.TraceEnabled);
            Assert.True(adapter.CableConnected);
            Assert.Equal("Deny", adapter.PromiscuousModePolicy);
            Assert.Equal((uint)1, adapter.BootPriority);

            if (apiVersion!.StartsWith("6.1", StringComparison.OrdinalIgnoreCase))
                AssertTypedNetworkAdapter<VirtualBox.Interop.V6_1_4.INetworkAdapter>(machine, value => ReadEnabled(value, "6.1"));
            else if (apiVersion!.StartsWith("7.0", StringComparison.OrdinalIgnoreCase))
                AssertTypedNetworkAdapter<VirtualBox.Interop.V7_0_6.INetworkAdapter>(machine, value => ReadEnabled(value, "7.0"));
            else if (apiVersion!.StartsWith("7.1", StringComparison.OrdinalIgnoreCase))
                AssertTypedNetworkAdapter<VirtualBox.Interop.V7_1_8.INetworkAdapter>(machine, value => ReadEnabled(value, "7.1"));
            else if (apiVersion!.StartsWith("7.2", StringComparison.OrdinalIgnoreCase))
                AssertTypedNetworkAdapter<VirtualBox.Interop.V7_2_24.INetworkAdapter>(machine, value => ReadEnabled(value, "7.2"));
        }
        finally
        {
            if (registered)
            {
                using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                cleanup.WaitForCompletion(120_000);
                Assert.True(cleanup.IsCompleted, "Network-adapter integration VM cleanup should complete.");
                Assert.False(File.Exists(settingsFile), "Network-adapter integration VM settings file should be deleted.");
            }
            if (Directory.Exists(baseFolder) && !File.Exists(settingsFile))
                Directory.Delete(baseFolder, recursive: true);
        }
    }

    private static void AssertTypedNetworkAdapter<TInterface>(VirtualBoxMachine machine, Func<TInterface, int> readEnabled)
        where TInterface : class
    {
        using var lease = machine.GetNetworkAdapterInterface<TInterface>(0);
        Assert.Equal(1, readEnabled(lease.Value));
    }

    private static int ReadEnabled(VirtualBox.Interop.V6_1_4.INetworkAdapter adapter, string release)
    {
        var result = adapter.Enabled(out var enabled);
        Assert.True(result >= 0, "INetworkAdapter.Enabled (" + release + ") failed: 0x" + result.ToString("X8"));
        return enabled;
    }

    private static int ReadEnabled(VirtualBox.Interop.V7_0_6.INetworkAdapter adapter, string release)
    {
        var result = adapter.Enabled(out var enabled);
        Assert.True(result >= 0, "INetworkAdapter.Enabled (" + release + ") failed: 0x" + result.ToString("X8"));
        return enabled;
    }

    private static int ReadEnabled(VirtualBox.Interop.V7_1_8.INetworkAdapter adapter, string release)
    {
        var result = adapter.Enabled(out var enabled);
        Assert.True(result >= 0, "INetworkAdapter.Enabled (" + release + ") failed: 0x" + result.ToString("X8"));
        return enabled;
    }

    private static int ReadEnabled(VirtualBox.Interop.V7_2_24.INetworkAdapter adapter, string release)
    {
        var result = adapter.Enabled(out var enabled);
        Assert.True(result >= 0, "INetworkAdapter.Enabled (" + release + ") failed: 0x" + result.ToString("X8"));
        return enabled;
    }
}
