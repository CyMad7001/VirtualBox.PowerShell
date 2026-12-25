using System;
using System.IO;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxMachineNatEngineIntegrationTests
{
    [RealVirtualBoxIntegrationFact]
    public void ReadsConfiguresAndManagesNatEngineRedirectsAcrossReleaseFamilies()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        var id = Guid.NewGuid().ToString("N");
        var machineName = "VirtualBox.PowerShell.NatEngine." + id;
        var baseFolder = Path.Combine(Path.GetTempPath(), machineName + ".base");
        var settingsFile = Path.Combine(baseFolder, machineName, machineName + ".vbox");
        Directory.CreateDirectory(baseFolder);

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        using var machine = connection.CreateMachine(new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile));
        var registered = false;
        var redirectAdded = false;
        var redirectName = "SDK_" + id.Substring(0, 12);

        try
        {
            machine.SetNetworkAdapterConfiguration(0, new VirtualBoxNetworkAdapterConfiguration
            {
                Enabled = true,
                CableConnected = true,
                AttachmentType = "NAT"
            });
            machine.SaveSettings();
            connection.RegisterMachine(machine);
            registered = true;

            var initial = machine.GetNetworkAdapterNatEngine(0);
            Assert.NotNull(initial.NetworkSettings);
            Assert.NotNull(initial.Redirects);

            machine.SetNetworkAdapterNatEngineConfiguration(0, new VirtualBoxNatEngineConfiguration
            {
                Network = initial.Network,
                HostIP = initial.HostIP,
                TFTPPrefix = initial.TFTPPrefix,
                TFTPBootFile = initial.TFTPBootFile,
                TFTPNextServer = initial.TFTPNextServer,
                AliasMode = initial.AliasMode,
                DNSPassDomain = initial.DNSPassDomain,
                DNSProxy = initial.DNSProxy,
                DNSUseHostResolver = initial.DNSUseHostResolver,
                NetworkSettings = new VirtualBoxNatNetworkSettings
                {
                    Mtu = initial.NetworkSettings.Mtu,
                    SocketSend = initial.NetworkSettings.SocketSend,
                    SocketReceive = initial.NetworkSettings.SocketReceive,
                    TcpWindowSend = initial.NetworkSettings.TcpWindowSend,
                    TcpWindowReceive = initial.NetworkSettings.TcpWindowReceive
                }
            });
            machine.SaveSettings();

            var configured = machine.GetNetworkAdapterNatEngine(0);
            Assert.Equal(initial.Network, configured.Network);
            Assert.Equal(initial.HostIP, configured.HostIP);
            Assert.Equal(initial.AliasMode, configured.AliasMode);
            Assert.Equal(initial.DNSPassDomain, configured.DNSPassDomain);
            Assert.Equal(initial.DNSProxy, configured.DNSProxy);
            Assert.Equal(initial.DNSUseHostResolver, configured.DNSUseHostResolver);

            if (apiVersion!.StartsWith("6.1", StringComparison.OrdinalIgnoreCase))
            {
                Assert.Null(configured.LocalhostReachable);
                Assert.Null(configured.ForwardBroadcast);
                Assert.Null(configured.EnableTFTP);
                Assert.Throws<NotSupportedException>(() => machine.SetNetworkAdapterNatEngineConfiguration(0,
                    new VirtualBoxNatEngineConfiguration { LocalhostReachable = false }));
            }
            else if (apiVersion.StartsWith("7.0", StringComparison.OrdinalIgnoreCase))
            {
                Assert.Throws<NotSupportedException>(() => machine.SetNetworkAdapterNatEngineConfiguration(0,
                    new VirtualBoxNatEngineConfiguration { ForwardBroadcast = false }));
            }
            else if (apiVersion.StartsWith("7.1", StringComparison.OrdinalIgnoreCase))
            {
                Assert.Throws<NotSupportedException>(() => machine.SetNetworkAdapterNatEngineConfiguration(0,
                    new VirtualBoxNatEngineConfiguration { EnableTFTP = false }));
            }

            if (configured.LocalhostReachable.HasValue)
                TrySetOptionalNatProperty(machine, new VirtualBoxNatEngineConfiguration { LocalhostReachable = configured.LocalhostReachable });
            if (configured.ForwardBroadcast.HasValue)
                TrySetOptionalNatProperty(machine, new VirtualBoxNatEngineConfiguration { ForwardBroadcast = configured.ForwardBroadcast });
            if (configured.EnableTFTP.HasValue)
                TrySetOptionalNatProperty(machine, new VirtualBoxNatEngineConfiguration { EnableTFTP = configured.EnableTFTP });
            if (configured.NatMRU.HasValue)
                TrySetOptionalNatProperty(machine, new VirtualBoxNatEngineConfiguration { NatMRU = configured.NatMRU });
            if (configured.IPv6Enabled.HasValue)
                TrySetOptionalNatProperty(machine, new VirtualBoxNatEngineConfiguration { IPv6Enabled = configured.IPv6Enabled });
            if (configured.IPv6Prefix is not null)
                TrySetOptionalNatProperty(machine, new VirtualBoxNatEngineConfiguration { IPv6Prefix = configured.IPv6Prefix });

            machine.AddNetworkAdapterNatRedirect(0, new VirtualBoxNatRedirect(
                redirectName,
                VirtualBoxNatProtocol.Tcp,
                "127.0.0.1",
                60000,
                "10.0.2.15",
                22));
            redirectAdded = true;
            machine.SaveSettings();

            var withRedirect = machine.GetNetworkAdapterNatEngine(0);
            Assert.Contains(withRedirect.Redirects, value => value.StartsWith(redirectName + ",", StringComparison.Ordinal));

            machine.RemoveNetworkAdapterNatRedirect(0, redirectName);
            redirectAdded = false;
            machine.SaveSettings();

            var withoutRedirect = machine.GetNetworkAdapterNatEngine(0);
            Assert.DoesNotContain(withoutRedirect.Redirects, value => value.StartsWith(redirectName + ",", StringComparison.Ordinal));
        }
        finally
        {
            try
            {
                if (registered && redirectAdded)
                {
                    machine.RemoveNetworkAdapterNatRedirect(0, redirectName);
                    machine.SaveSettings();
                }
            }
            finally
            {
                if (registered)
                {
                    using var cleanup = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                    cleanup.WaitForCompletion(120_000);
                    Assert.True(cleanup.IsCompleted, "NAT-engine integration VM cleanup should complete.");
                    Assert.False(File.Exists(settingsFile), "NAT-engine integration VM settings file should be deleted.");
                }

                if (Directory.Exists(baseFolder) && !File.Exists(settingsFile))
                    Directory.Delete(baseFolder, recursive: true);
            }
        }
    }

    private static void TrySetOptionalNatProperty(VirtualBoxMachine machine, VirtualBoxNatEngineConfiguration configuration)
    {
        try
        {
            machine.SetNetworkAdapterNatEngineConfiguration(0, configuration);
            machine.SaveSettings();
        }
        catch (NotSupportedException)
        {
            // The API member exists in this release, but the installed COM server may report E_NOTIMPL.
        }
    }
}
