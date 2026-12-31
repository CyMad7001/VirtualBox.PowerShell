using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class RealVirtualBoxIntegrationFactAttribute : FactAttribute
{
    public RealVirtualBoxIntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("VBOX_RUN_REAL_COM_INTEGRATION") != "1")
            Skip = "Runs only in the opt-in Windows workflow with VirtualBox installed.";
    }
}

public sealed class VirtualBoxRuntimeIntegrationTests
{
    [RealVirtualBoxIntegrationFact]
    public void ConnectsAndExercisesTheInstalledVirtualBoxRuntime()
    {
        using var traceListener = new TextWriterTraceListener(Console.Out);
        Trace.Listeners.Add(traceListener);
        Trace.AutoFlush = true;
        Console.WriteLine($"[RuntimeIntegration] Current process={Process.GetCurrentProcess().ProcessName} ({Process.GetCurrentProcess().Id}).");

        var machineName = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_MACHINE_NAME");
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(machineName));
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var hostNetworkInterfaces = connection.GetHostNetworkInterfaces();
        Assert.NotNull(hostNetworkInterfaces);
        Assert.All(hostNetworkInterfaces, networkInterface =>
            Assert.False(string.IsNullOrWhiteSpace(networkInterface.Name)));
        var hostUsbDevices = connection.GetHostUsbDevices();
        Assert.NotNull(hostUsbDevices);
        Assert.All(hostUsbDevices, device => Assert.False(string.IsNullOrWhiteSpace(device.Id)));
        var hostUsbFilters = connection.GetHostUsbDeviceFilters();
        Assert.NotNull(hostUsbFilters);
        Assert.All(hostUsbFilters, filter => Assert.NotNull(filter.Name));


        Assert.StartsWith(apiVersion!, connection.Version);
        Assert.NotNull(connection.RawObject);
        Assert.False(string.IsNullOrWhiteSpace(connection.HomeFolder));

        using var host = connection.GetHostObject();
        using var systemProperties = connection.GetSystemPropertiesObject();
        Assert.NotNull(host.Value);
        Assert.NotNull(systemProperties.Value);

        // Exercise the release-neutral snapshots against the installed COM server.
        var hostInfo = connection.GetHostInfo();
        Assert.True(hostInfo.ProcessorCount > 0);
        Assert.True(hostInfo.ProcessorOnlineCoreCount <= hostInfo.ProcessorCoreCount);
        Assert.True(hostInfo.MemorySize > 0);
        Assert.False(string.IsNullOrWhiteSpace(hostInfo.OperatingSystem));
        Assert.NotNull(hostInfo.NameServers);
        Assert.NotNull(hostInfo.DomainName);
        Assert.NotNull(hostInfo.SearchStrings);
        if (apiVersion!.StartsWith("6.1", StringComparison.Ordinal))
        {
            Assert.Throws<NotSupportedException>(() => connection.GetHostUpdateAgentInfo(VirtualBoxHostUpdateAgentKind.Host));
        }
        else
        {
            var supportedAgentKinds = new System.Collections.Generic.List<VirtualBoxHostUpdateAgentKind>();
            foreach (VirtualBoxHostUpdateAgentKind kind in Enum.GetValues(typeof(VirtualBoxHostUpdateAgentKind)))
            {
                try
                {
                    var updateAgent = connection.GetHostUpdateAgentInfo(kind);
                    supportedAgentKinds.Add(kind);
                    Assert.False(string.IsNullOrWhiteSpace(updateAgent.Name));
                    Assert.NotNull(updateAgent.DependsOn);
                    Assert.NotNull(updateAgent.SupportedChannels);
                    Assert.True(Enum.IsDefined(typeof(VirtualBoxUpdateState), updateAgent.State));
                    Assert.True(Enum.IsDefined(typeof(VirtualBoxUpdateChannel), updateAgent.Channel));
                }
                catch (NotSupportedException ex) when (ex.Message.Contains("is not implemented by this VirtualBox runtime.", StringComparison.Ordinal))
                {
                    // Some VirtualBox builds expose the 7.x interface member but return E_NOTIMPL for an individual agent.
                }
            }
            Assert.Contains(VirtualBoxHostUpdateAgentKind.Host, supportedAgentKinds);
        }
        Assert.NotNull(hostInfo.DVDDrives);
        Assert.NotNull(hostInfo.FloppyDrives);
        if (hostInfo.DVDDrives!.Count > 0)
        {
            var expectedDvd = hostInfo.DVDDrives[0];
            using var foundDvd = connection.FindHostDVDDrive(expectedDvd.Name);
            Assert.Equal(expectedDvd.Id, foundDvd.Id);
        }
        if (hostInfo.FloppyDrives!.Count > 0)
        {
            var expectedFloppy = hostInfo.FloppyDrives[0];
            using var foundFloppy = connection.FindHostFloppyDrive(expectedFloppy.Name);
            Assert.Equal(expectedFloppy.Id, foundFloppy.Id);
        }
        var networkInterfaces = connection.GetHostNetworkInterfaces();
        foreach (var expectedInterface in networkInterfaces)
        {
            var foundByName = connection.FindHostNetworkInterfaceByName(expectedInterface.Name);
            Assert.NotNull(foundByName);
            Assert.Equal(expectedInterface.Id, foundByName!.Id);
            var foundById = connection.FindHostNetworkInterfaceById(expectedInterface.Id);
            Assert.NotNull(foundById);
            Assert.Equal(expectedInterface.Id, foundById!.Id);
        }
        foreach (var interfaceType in new[] { VirtualBoxHostNetworkInterfaceType.Bridged, VirtualBoxHostNetworkInterfaceType.HostOnly })
        {
            var typedInterfaces = connection.FindHostNetworkInterfacesOfType(interfaceType);
            Assert.All(typedInterfaces, item => Assert.Equal(interfaceType, item.InterfaceType));
        }
        foreach (var expectedUsbDevice in connection.GetHostUsbDevices())
        {
            var foundById = connection.FindHostUsbDeviceById(expectedUsbDevice.Id);
            Assert.NotNull(foundById);
            Assert.Equal(expectedUsbDevice.Id, foundById!.Id);
            if (!string.IsNullOrWhiteSpace(expectedUsbDevice.Address))
            {
                var foundByAddress = connection.FindHostUsbDeviceByAddress(expectedUsbDevice.Address);
                Assert.NotNull(foundByAddress);
                Assert.Equal(expectedUsbDevice.Id, foundByAddress!.Id);
            }
        }
        if (apiVersion!.StartsWith("6.1", StringComparison.Ordinal))
        {
            Assert.Null(hostInfo.HostDrives);
            Assert.Null(hostInfo.AudioDevices);
        }
        else
        {
            if (hostInfo.HostDrives is not null)
            foreach (var drive in hostInfo.HostDrives)
            {
                Assert.NotNull(drive.DrivePath);
                Assert.NotNull(drive.Uuid);
                Assert.NotNull(drive.Model);
                Assert.True(Enum.IsDefined(typeof(VirtualBoxHostDrivePartitioningType), drive.PartitioningType));
                Assert.NotNull(drive.Partitions);
                foreach (var partition in drive.Partitions)
                {
                    Assert.True(Enum.IsDefined(typeof(VirtualBoxHostDrivePartitionType), partition.Type));
                    Assert.NotNull(partition.TypeUuid);
                    Assert.NotNull(partition.Uuid);
                    Assert.NotNull(partition.Name);
                }
            }

            if (hostInfo.AudioDevices is not null)
            foreach (var device in hostInfo.AudioDevices)
            {
                Assert.False(string.IsNullOrWhiteSpace(device.Id));
                Assert.NotNull(device.Name);
                Assert.True(Enum.IsDefined(typeof(VirtualBoxHostAudioDeviceType), device.Type));
                Assert.True(Enum.IsDefined(typeof(VirtualBoxHostAudioDirection), device.Usage));
                Assert.True(Enum.IsDefined(typeof(VirtualBoxHostAudioDeviceState), device.State));
            }
        }

        Assert.NotNull(hostInfo.VideoInputDevices);
        foreach (var device in hostInfo.VideoInputDevices)
        {
            Assert.NotNull(device.Name);
            Assert.NotNull(device.Path);
            Assert.NotNull(device.Alias);
        }

        _ = connection.GetHostProcessorSpeed(0);
        Assert.False(string.IsNullOrWhiteSpace(connection.GetHostProcessorDescription(0)));
        _ = connection.IsHostProcessorFeatureSupported(VirtualBoxProcessorFeature.HWVirtEx);
        Assert.False(string.IsNullOrWhiteSpace(connection.GenerateHostMacAddress()));
        var hostUtcTime = connection.GetHostUtcTime();
        Assert.InRange(Math.Abs((DateTimeOffset.UtcNow - hostUtcTime).TotalMinutes), 0, 10);
        var hostArchitecture = connection.GetHostArchitecture();
        Assert.True(Enum.IsDefined(typeof(VirtualBoxHostPlatformArchitecture), hostArchitecture));
        _ = connection.IsHostExecutionEngineSupported(VirtualBoxCpuArchitecture.Any, VirtualBoxVmExecutionEngine.Default);
        if (hostArchitecture == VirtualBoxHostPlatformArchitecture.X86)
        {
            var cpuid = connection.GetHostProcessorCpuidLeaf(0, 0, 0);
            Assert.True(cpuid.Eax > 0);
            Assert.Equal(0u, cpuid.Leaf);
            Assert.Equal(0u, cpuid.SubLeaf);
        }

        var systemPropertiesInfo = connection.GetSystemPropertiesInfo();
        Assert.True(systemPropertiesInfo.MinGuestRAM > 0);
        Assert.True(systemPropertiesInfo.MaxGuestRAM >= systemPropertiesInfo.MinGuestRAM);
        Assert.True(systemPropertiesInfo.MinGuestCPUCount > 0);
        Assert.True(systemPropertiesInfo.MaxGuestCPUCount >= systemPropertiesInfo.MinGuestCPUCount);
        Assert.False(string.IsNullOrWhiteSpace(systemPropertiesInfo.DefaultMachineFolder));
        Assert.False(string.IsNullOrWhiteSpace(systemPropertiesInfo.DefaultHardDiskFormat));
        if (apiVersion!.StartsWith("7.1", StringComparison.Ordinal) || apiVersion.StartsWith("7.2", StringComparison.Ordinal))
            Assert.NotNull(systemPropertiesInfo.SupportedPlatformArchitectures);
        Assert.NotNull(systemPropertiesInfo.SupportedPointingHIDTypes);
        Assert.NotNull(systemPropertiesInfo.SupportedKeyboardHIDTypes);
        Assert.NotNull(systemPropertiesInfo.SupportedVFSTypes);
        Assert.NotNull(systemPropertiesInfo.SupportedImportOptions);
        Assert.NotNull(systemPropertiesInfo.SupportedExportOptions);
        Assert.NotNull(systemPropertiesInfo.SupportedRecordingAudioCodecs);
        Assert.NotNull(systemPropertiesInfo.SupportedRecordingVideoCodecs);
        Assert.Null(systemPropertiesInfo.SupportedParavirtProviders);
        Assert.Null(systemPropertiesInfo.SupportedNetworkAdapterTypes);
        Assert.NotNull(systemPropertiesInfo.SupportedNetworkAttachmentTypes);
        Assert.NotNull(systemPropertiesInfo.ScreenShotFormats);
        Assert.NotNull(systemPropertiesInfo.SupportedRecordingVideoScalingModes);
        Assert.NotNull(systemPropertiesInfo.SupportedRecordingVideoRateControlModes);
        Assert.NotNull(systemPropertiesInfo.SupportedRecordingAudioRateControlModes);
        Assert.Null(systemPropertiesInfo.SupportedGraphicsControllerTypes);
        Assert.NotNull(systemPropertiesInfo.SupportedCloneOptions);
        Assert.NotNull(systemPropertiesInfo.SupportedAutostopTypes);
        Assert.NotNull(systemPropertiesInfo.SupportedVMProcPriorities);
        Assert.NotNull(systemPropertiesInfo.SupportedPortModes);
        Assert.NotNull(systemPropertiesInfo.SupportedAudioDriverTypes);
        Assert.NotNull(systemPropertiesInfo.MediumFormats);
        Assert.NotEmpty(systemPropertiesInfo.MediumFormats!);
        Assert.All(systemPropertiesInfo.MediumFormats!, format =>
        {
            Assert.False(string.IsNullOrWhiteSpace(format.Id));
            Assert.False(string.IsNullOrWhiteSpace(format.Name));
            Assert.NotNull(format.Capabilities);
        });
        Assert.True(connection.GetMaxNetworkAdapters(VirtualBoxChipsetType.ICH9) > 0);
        Assert.True(connection.GetMaxNetworkAdaptersOfType(VirtualBoxChipsetType.ICH9, VirtualBoxNetworkAttachmentType.NAT) > 0);
        Assert.True(connection.GetMaxInstancesOfUsbControllerType(VirtualBoxChipsetType.ICH9, VirtualBoxUsbControllerType.XHCI) > 0);
        Assert.True(connection.GetMaxDevicesPerPortForStorageBus(VirtualBoxStorageBus.SATA) > 0);
        var minimumSataPorts = connection.GetMinPortCountForStorageBus(VirtualBoxStorageBus.SATA);
        var maximumSataPorts = connection.GetMaxPortCountForStorageBus(VirtualBoxStorageBus.SATA);
        Assert.True(minimumSataPorts <= maximumSataPorts);
        Assert.True(connection.GetMaxInstancesOfStorageBus(VirtualBoxChipsetType.ICH9, VirtualBoxStorageBus.SATA) > 0);
        Assert.Contains(VirtualBoxDeviceType.HardDisk, connection.GetDeviceTypesForStorageBus(VirtualBoxStorageBus.SATA));
        _ = connection.GetDefaultIoCacheSettingForStorageController(VirtualBoxStorageControllerType.IntelAhci);
        _ = connection.GetStorageControllerHotplugCapable(VirtualBoxStorageControllerType.IntelAhci);
        Assert.Throws<NotSupportedException>(() => connection.GetStorageBusForStorageControllerType(VirtualBoxStorageControllerType.IntelAhci));
        Assert.Throws<NotSupportedException>(() => connection.GetStorageControllerTypesForStorageBus(VirtualBoxStorageBus.SATA));
        var cpuProfiles = connection.GetCpuProfiles(VirtualBoxCpuArchitecture.AMD64);
        Assert.NotEmpty(cpuProfiles);
        Assert.All(cpuProfiles, profile =>
        {
            Assert.False(string.IsNullOrWhiteSpace(profile.Name));
            Assert.False(string.IsNullOrWhiteSpace(profile.FullName));
            Assert.Equal(VirtualBoxCpuArchitecture.AMD64, profile.Architecture);
        });
        Assert.NotEmpty(connection.GetExecutionEnginesForVmCpuArchitecture(VirtualBoxCpuArchitecture.AMD64));
        Assert.Null(systemPropertiesInfo.RawModeSupported);
        Assert.Null(systemPropertiesInfo.ExclusiveHwVirt);
        Assert.Null(systemPropertiesInfo.SerialPortCount);
        Assert.Null(systemPropertiesInfo.ParallelPortCount);
        Assert.Null(systemPropertiesInfo.MaxBootPosition);
        Assert.Null(systemPropertiesInfo.SupportedFirmwareTypes);
        Assert.Null(systemPropertiesInfo.SupportedUartTypes);
        Assert.Null(systemPropertiesInfo.SupportedUSBControllerTypes);
        Assert.Null(systemPropertiesInfo.SupportedAudioControllerTypes);
        Assert.Null(systemPropertiesInfo.SupportedStorageBuses);
        Assert.Null(systemPropertiesInfo.SupportedStorageControllerTypes);
        Assert.Null(systemPropertiesInfo.SupportedChipsetTypes);
        Assert.Null(systemPropertiesInfo.SupportedIommuTypes);
        Assert.Null(systemPropertiesInfo.SupportedTpmTypes);
        if (apiVersion!.StartsWith("7.1", StringComparison.Ordinal) || apiVersion.StartsWith("7.2", StringComparison.Ordinal))
        {
            var platform = Assert.IsType<VirtualBoxPlatformProperties>(systemPropertiesInfo.Platform);
            Assert.NotNull(platform.SupportedParavirtProviders);
            Assert.NotNull(platform.SupportedFirmwareTypes);
            Assert.NotNull(platform.SupportedGfxControllerTypes);
            Assert.NotNull(platform.SupportedNetAdpPromiscModePols);
            Assert.NotNull(platform.SupportedNetworkAdapterTypes);
            Assert.NotNull(platform.SupportedUartTypes);
            Assert.NotNull(platform.SupportedUSBControllerTypes);
            Assert.NotNull(platform.SupportedAudioControllerTypes);
            Assert.NotNull(platform.SupportedBootDevices);
            Assert.NotNull(platform.SupportedStorageBuses);
            Assert.NotNull(platform.SupportedStorageControllerTypes);
            Assert.NotNull(platform.SupportedChipsetTypes);
            Assert.NotNull(platform.SupportedIommuTypes);
            Assert.NotNull(platform.SupportedTpmTypes);
            Assert.NotEmpty(platform.SupportedGuestOSTypes);
            Assert.All(platform.SupportedGuestOSTypes, guestOsType => Assert.False(string.IsNullOrWhiteSpace(guestOsType.Id)));
            if (apiVersion.StartsWith("7.1", StringComparison.Ordinal))
                Assert.NotNull(platform.SupportedGuestOSTypes[0].Recommended2DVideoAcceleration);
            else
                Assert.Null(platform.SupportedGuestOSTypes[0].Recommended2DVideoAcceleration);
        }
        else
        {
            Assert.Null(systemPropertiesInfo.Platform);
        }
        if (apiVersion!.StartsWith("7.0", StringComparison.Ordinal) || apiVersion.StartsWith("7.1", StringComparison.Ordinal) || apiVersion.StartsWith("7.2", StringComparison.Ordinal))
            Assert.NotNull(systemPropertiesInfo.SupportedRecordingFeatures);
        if (apiVersion.StartsWith("7.1", StringComparison.Ordinal) || apiVersion.StartsWith("7.2", StringComparison.Ordinal))
            Assert.NotNull(systemPropertiesInfo.SupportedGraphicsFeatures);

        var machines = connection.GetMachines();
        try
        {
            Assert.Contains(machines, item => item.Name == machineName);
        }
        finally
        {
            foreach (var item in machines)
                item.Dispose();
        }

        using var machine = connection.FindMachine(machineName!);
        Assert.Equal(machineName, machine.Name);
        Assert.False(string.IsNullOrWhiteSpace(machine.Id));
        Assert.Equal("PoweredOff", machine.State.ToString());
        Assert.True(machine.CPUCount > 0);
        Assert.True(machine.MemorySize > 0);
        Assert.False(string.IsNullOrWhiteSpace(machine.SettingsFilePath));
        Assert.False(string.IsNullOrWhiteSpace(machine.SnapshotFolder));
        Assert.InRange(machine.CPUExecutionCap, 1u, 100u);

        var configuration = machine.GetConfigurationInfo();
        Assert.False(string.IsNullOrWhiteSpace(configuration.HardwareVersion));
        Assert.False(string.IsNullOrWhiteSpace(configuration.HardwareUUID));
        Assert.False(string.IsNullOrWhiteSpace(configuration.LogFolder));

        var extraDataKeys = machine.GetExtraDataKeys();
        Assert.NotNull(extraDataKeys);
        Assert.NotNull(machine.GetGroups());
        var sharedFolders = machine.GetSharedFolders();
        Assert.NotNull(sharedFolders);
        Assert.All(sharedFolders, folder =>
        {
            Assert.False(string.IsNullOrWhiteSpace(folder.Name));
            Assert.False(string.IsNullOrWhiteSpace(folder.HostPath));
        });
        var usbControllers = machine.GetUsbControllers();
        Assert.NotNull(usbControllers);
        Assert.All(usbControllers, controller =>
        {
            Assert.False(string.IsNullOrWhiteSpace(controller.Name));
            Assert.False(string.IsNullOrWhiteSpace(controller.Type));
            Assert.True(controller.UsbStandard > 0);
        });
        Console.WriteLine($"[RuntimeIntegration] Machine USB controller count={usbControllers.Count}.");
        if (usbControllers.Count > 0)
        {
            var machineUsbFilters = machine.GetUsbDeviceFilters();
            Assert.NotNull(machineUsbFilters);
            Assert.All(machineUsbFilters, filter => Assert.NotNull(filter.Name));
        }
        else
        {
            Console.WriteLine("[RuntimeIntegration] Skipping machine USB filter enumeration because this VM has no USB controller configured.");
        }
        var networkAdapter = machine.GetNetworkAdapter(0);
        Assert.Equal((uint)0, networkAdapter.Slot);
        Assert.False(string.IsNullOrWhiteSpace(networkAdapter.AdapterType));
        Assert.NotNull(networkAdapter.MACAddress);
        Assert.False(string.IsNullOrWhiteSpace(networkAdapter.AttachmentType));
        const string missingGuestPropertyName = "__virtualbox_ps_missing_guest_property_20261223__";
        var missingGuestProperty = machine.GetGuestProperty(missingGuestPropertyName);
        Assert.Equal(missingGuestPropertyName, missingGuestProperty.Name);
        Assert.Equal(string.Empty, missingGuestProperty.Value);
        Assert.Equal(string.Empty, missingGuestProperty.Flags);
        const string defaultFlagsGuestPropertyName = "/PowerShellSDK/IntegrationTest/GuestPropertyDefaultFlags";
        machine.SetGuestProperty(defaultFlagsGuestPropertyName, "runtime-test-value");
        var storedGuestProperty = machine.GetGuestProperty(defaultFlagsGuestPropertyName);
        Assert.Equal("runtime-test-value", storedGuestProperty.Value);
        Assert.True(storedGuestProperty.TimeStamp > 0);
        Assert.Equal(string.Empty, storedGuestProperty.Flags);

        const string explicitFlagsGuestPropertyName = "/PowerShellSDK/IntegrationTest/GuestPropertyExplicitFlags";
        machine.SetGuestProperty(explicitFlagsGuestPropertyName, "runtime-test-value-with-flags", "RDONLYGUEST");
        var storedGuestPropertyWithFlags = machine.GetGuestProperty(explicitFlagsGuestPropertyName);
        Assert.Equal("runtime-test-value-with-flags", storedGuestPropertyWithFlags.Value);
        Assert.True(storedGuestPropertyWithFlags.Flags.Contains("RDONLYGUEST", StringComparison.OrdinalIgnoreCase));

        var guestProperties = machine.GetGuestProperties("/PowerShellSDK/IntegrationTest/GuestProperty*");
        Assert.NotNull(guestProperties);
        Assert.All(guestProperties, property => Assert.False(string.IsNullOrWhiteSpace(property.Name)));
        Assert.Contains(guestProperties, property => property.Name == defaultFlagsGuestPropertyName && property.Value == "runtime-test-value");
        Assert.Contains(guestProperties, property => property.Name == explicitFlagsGuestPropertyName && property.Value == "runtime-test-value-with-flags");

        machine.DeleteGuestProperty(defaultFlagsGuestPropertyName);
        machine.DeleteGuestProperty(explicitFlagsGuestPropertyName);
        Assert.Equal(string.Empty, machine.GetGuestProperty(defaultFlagsGuestPropertyName).Value);
        Assert.Equal(string.Empty, machine.GetGuestProperty(explicitFlagsGuestPropertyName).Value);
        Assert.Null(machine.GetCurrentSnapshotInfo());
        Assert.Equal(extraDataKeys.Count, extraDataKeys.Distinct(StringComparer.Ordinal).Count());
        Assert.NotNull(machine.GetExtraData("GUI/LastCloseAction"));
        if (extraDataKeys.Count > 0 && !string.IsNullOrWhiteSpace(extraDataKeys[0])) _ = machine.GetExtraData(extraDataKeys[0]);

        var storageControllers = machine.GetStorageControllers();
        var sataController = Assert.Single(storageControllers.Where(controller => controller.Name == "SATA Controller"));
        Assert.False(string.IsNullOrWhiteSpace(sataController.Bus));
        Assert.False(string.IsNullOrWhiteSpace(sataController.ControllerType));
        Assert.True(sataController.PortCount > 0);
        Assert.True(sataController.MaxPortCount >= sataController.PortCount);
        var mediumAttachments = machine.GetMediumAttachments();
        var systemDisk = Assert.Single(mediumAttachments.Where(attachment =>
            attachment.Controller == "SATA Controller" && attachment.Port == 0 && attachment.Device == 0));
        Assert.False(string.IsNullOrWhiteSpace(systemDisk.DeviceType));
        Assert.False(string.IsNullOrWhiteSpace(systemDisk.MediumId));
        Assert.False(string.IsNullOrWhiteSpace(systemDisk.MediumLocation));
        Assert.False(string.IsNullOrWhiteSpace(systemDisk.MediumName));
        Assert.False(string.IsNullOrWhiteSpace(systemDisk.MediumFormat));
        Assert.False(string.IsNullOrWhiteSpace(systemDisk.MediumState));
        Assert.False(string.IsNullOrWhiteSpace(systemDisk.MediumType));
        Assert.True(systemDisk.MediumLocation!.EndsWith(".vdi", StringComparison.OrdinalIgnoreCase));

        Assert.False(string.IsNullOrWhiteSpace(machine.SessionState));
        Assert.Equal(0u, machine.SessionProcessId);
        machine.SaveSettings();

        string snapshotId;
        string childSnapshotId;
        using (var snapshot = machine.TakeSnapshot(
            "Runtime integration snapshot",
            "Created by the VirtualBox.PowerShell runtime integration test."))
        {
            snapshot.Progress.WaitForCompletion(120_000);
            snapshotId = snapshot.SnapshotId;
            Assert.False(string.IsNullOrWhiteSpace(snapshotId));
        }

        using (var childSnapshot = machine.TakeSnapshot(
            "Runtime child integration snapshot",
            "A child snapshot used to verify the snapshot SAFEARRAY metadata."))
        {
            childSnapshot.Progress.WaitForCompletion(120_000);
            childSnapshotId = childSnapshot.SnapshotId;
            Assert.False(string.IsNullOrWhiteSpace(childSnapshotId));
        }

        var currentSnapshot = machine.GetCurrentSnapshotInfo();
        Assert.NotNull(currentSnapshot);
        Assert.Equal(childSnapshotId, currentSnapshot!.Id);
        Assert.Equal("Runtime child integration snapshot", currentSnapshot.Name);
        Assert.True(currentSnapshot.TimeStamp > 0);
        Assert.Equal(0u, currentSnapshot.ChildrenCount);
        Assert.False(currentSnapshot.IsOnline);
        Assert.Empty(currentSnapshot.Children);

        var parentSnapshot = machine.FindSnapshotInfo(snapshotId);
        Assert.NotNull(parentSnapshot);
        Assert.Equal(snapshotId, parentSnapshot!.Id);
        Assert.Equal("Runtime integration snapshot", parentSnapshot.Name);
        Assert.Equal(1u, parentSnapshot.ChildrenCount);
        var childInfo = Assert.Single(parentSnapshot.Children);
        Assert.Equal(childSnapshotId, childInfo.Id);
        Assert.Equal("Runtime child integration snapshot", childInfo.Name);
        Assert.False(childInfo.IsOnline);
        Assert.Throws<VirtualBoxComException>(() => machine.FindSnapshotInfo("__virtualbox_ps_missing_snapshot_20261223__"));

        using (var restoreProgress = machine.RestoreSnapshot(snapshotId))
            restoreProgress.WaitForCompletion(120_000);
        var restoredSnapshot = machine.GetCurrentSnapshotInfo();
        Assert.NotNull(restoredSnapshot);
        Assert.Equal(snapshotId, restoredSnapshot!.Id);
        Assert.Equal(1u, restoredSnapshot.ChildrenCount);
        Assert.Equal(childSnapshotId, Assert.Single(restoredSnapshot.Children).Id);
        var rootSnapshot = machine.FindSnapshotInfo(null);
        Assert.Equal(snapshotId, rootSnapshot.Id);
        Assert.Equal(1u, rootSnapshot.ChildrenCount);

        using (var deleteChildProgress = machine.DeleteSnapshot(childSnapshotId))
            deleteChildProgress.WaitForCompletion(120_000);
        var parentAfterChildDelete = machine.FindSnapshotInfo(snapshotId);
        Assert.NotNull(parentAfterChildDelete);
        Assert.Equal(0u, parentAfterChildDelete!.ChildrenCount);
        Assert.Empty(parentAfterChildDelete.Children);
        Assert.Equal(snapshotId, machine.GetCurrentSnapshotInfo()!.Id);

        using (var deleteParentProgress = machine.DeleteSnapshot(snapshotId))
            deleteParentProgress.WaitForCompletion(120_000);
        Assert.Null(machine.GetCurrentSnapshotInfo());
        Assert.Throws<VirtualBoxComException>(() => machine.FindSnapshotInfo(snapshotId));

        var vmExecutionSkipReason = Environment.GetEnvironmentVariable("VBOX_SKIP_VM_EXECUTION_REASON");
        if (!string.IsNullOrWhiteSpace(vmExecutionSkipReason))
        {
            Console.WriteLine($"[RuntimeIntegration] Skipping VM launch, pause/resume, ACPI and SaveState checks: {vmExecutionSkipReason}");
            return;
        }

        Console.WriteLine($"[RuntimeIntegration] Launch starting; {GetMachineSessionDiagnostics(machine, apiVersion!)}");
        using (var launch = machine.Launch("headless"))
        {
            Console.WriteLine("[RuntimeIntegration] LaunchVMProcess returned; waiting for launch progress.");
            launch.WaitForCompletion(120_000);
            Console.WriteLine($"[RuntimeIntegration] Launch progress completed; {GetMachineSessionDiagnostics(machine, apiVersion!)}");
        }
        Assert.Equal("Running", machine.State.ToString());
        Assert.False(string.IsNullOrWhiteSpace(machine.SessionState));
        Assert.True(machine.SessionProcessId > 0);
        WaitForHeadlessEventLoop();
        Console.WriteLine("[RuntimeIntegration] VBoxHeadless event loop is ready.");
        Assert.False(machine.GuestEnteredAcpiMode);
        Assert.False(machine.PowerButtonHandled);

        machine.Pause();
        Assert.Equal("Paused", machine.State.ToString());
        machine.Resume();
        Assert.Equal("Running", machine.State.ToString());
        Console.WriteLine($"[RuntimeIntegration] SaveState starting; {GetMachineSessionDiagnostics(machine, apiVersion!)}");
        using (var saveState = machine.SaveState())
        {
            Console.WriteLine("[RuntimeIntegration] SaveState returned; waiting for progress.");
            saveState.WaitForCompletion(120_000);
            Console.WriteLine($"[RuntimeIntegration] SaveState progress completed; state={machine.State}; {GetMachineSessionDiagnostics(machine, apiVersion!)}");
            Assert.Equal("Saved", machine.State.ToString());
        }

        // VBoxHeadless must be pumping its event queue before SaveState is issued.
        // Otherwise the VM can reach Saved before the frontend processes its state
        // change event, leaving the headless process alive and the next launch blocked.
        // Keep a bounded retry for asynchronous frontend shutdown and retain diagnostics.
        var resumeTimeout = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            try
            {
                using (var resume = machine.Launch("headless"))
                {
                    resume.WaitForCompletion(120_000);
                }

                WaitForHeadlessEventLoop();
                break;
            }
            catch (Exception exception) when (exception.HResult == unchecked((int)0x80BB0007))
            {
                if (resumeTimeout.Elapsed >= TimeSpan.FromSeconds(60))
                {
                    var diagnostic = GetMachineSessionDiagnostics(machine, apiVersion!);
                    throw new InvalidOperationException(
                        $"The VM remained locked after SaveState for {resumeTimeout.Elapsed}. {diagnostic}",
                        exception);
                }

                System.Threading.Thread.Sleep(250);
            }
        }
        Assert.Equal("Running", machine.State.ToString());

        // Exercise Reset before creating a live snapshot. VirtualBox 7.2 can
        // tear down the headless RPC channel when console commands immediately
        // follow a live snapshot, which would conflate snapshot frontend behavior
        // with the independent IConsole.Reset contract.
        var resetDiagnostics = GetMachineSessionDiagnostics(machine, apiVersion!);
        Console.WriteLine($"[RuntimeIntegration] Reset starting; state={machine.State}; {resetDiagnostics}");
        try
        {
            machine.Reset();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"IConsole.Reset failed while the VM was in state {machine.State}. Initial session diagnostics: {resetDiagnostics}",
                exception);
        }
        Console.WriteLine($"[RuntimeIntegration] Reset completed; state={machine.State}; {GetMachineSessionDiagnostics(machine, apiVersion!)}");
        Assert.Equal("Running", machine.State.ToString());

        using (var powerDown = machine.PowerDown())
            powerDown.WaitForCompletion(120_000);
        Assert.Equal("PoweredOff", machine.State.ToString());

        // PowerDown completion is not the same as the out-of-process VBoxHeadless
        // session having released its machine lock. Wait for both signals before
        // requesting an exclusive write session for offline snapshot deletion.
        var sessionReleaseTimeout = Stopwatch.StartNew();
        while (machine.SessionState is "Locked" or "Unlocking" || machine.SessionProcessId != 0)
        {
            if (sessionReleaseTimeout.Elapsed >= TimeSpan.FromSeconds(60))
            {
                throw new TimeoutException(
                    $"The VM powered off but its owning session did not release within {sessionReleaseTimeout.Elapsed}. " +
                    GetMachineSessionDiagnostics(machine, apiVersion!));
            }

            System.Threading.Thread.Sleep(250);
        }

        Console.WriteLine($"[RuntimeIntegration] Machine session released after power-down in {sessionReleaseTimeout.Elapsed}.");

        // The hosted Windows/Hyper-V VirtualBox 7.2.24 runner can crash VBoxHeadless
        // (0xc0000005) when an online snapshot is immediately followed by PowerDown.
        // Exercise snapshot creation/deletion offline after the owning session releases.
        string offlineSnapshotId;
        using (var snapshot = machine.TakeSnapshot(
            "Runtime integration snapshot",
            "Created after the disposable integration VM is powered off.",
            pause: false))
        {
            snapshot.Progress.WaitForCompletion(120_000);
            offlineSnapshotId = snapshot.SnapshotId;
        }
        Assert.False(string.IsNullOrWhiteSpace(offlineSnapshotId));
        Assert.Equal(offlineSnapshotId, machine.FindSnapshotInfo(offlineSnapshotId).Id);
        Assert.Equal("PoweredOff", machine.State.ToString());
        using (var deleteSnapshotProgress = machine.DeleteSnapshot(offlineSnapshotId))
            deleteSnapshotProgress.WaitForCompletion(120_000);
        Assert.Throws<VirtualBoxComException>(() => machine.FindSnapshotInfo(offlineSnapshotId));
    }


    private static void WaitForHeadlessEventLoop()
    {
        var logFolder = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_LOG_FOLDER");
        Assert.False(string.IsNullOrWhiteSpace(logFolder));

        var logPath = Path.Combine(logFolder!, "VBox.log");
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(30))
        {
            try
            {
                if (File.Exists(logPath))
                {
                    using var stream = new FileStream(
                        logPath,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    using var reader = new StreamReader(stream);
                    if (reader.ReadToEnd().Contains("VBoxHeadless: starting event loop", StringComparison.Ordinal))
                        return;
                }
            }
            catch (IOException)
            {
                // VBoxHeadless is still writing its log; retry until the readiness deadline.
            }

            System.Threading.Thread.Sleep(100);
        }

        throw new TimeoutException(
            $"VBoxHeadless did not enter its event loop within {timeout.Elapsed}. Log: {logPath}");
    }

    private static string DescribeSessionProcess(uint processId)
    {
        using var current = Process.GetCurrentProcess();
        var currentDescription = $"current={current.ProcessName} ({current.Id})";
        if (processId > int.MaxValue)
            return $"owner PID {processId} is outside the platform process-ID range; {currentDescription}";
        try
        {
            using var owner = Process.GetProcessById((int)processId);
            return $"owner={owner.ProcessName} ({owner.Id}); {currentDescription}";
        }
        catch (Exception exception)
        {
            return $"owner process unavailable ({exception.GetType().Name}); {currentDescription}";
        }
    }

    private static string GetMachineSessionDiagnostics(VirtualBoxMachine machine, string apiVersion)
    {
        if (apiVersion.StartsWith("6.1", StringComparison.Ordinal))
        {
            var raw = (VirtualBox.Interop.V6_1_4.IMachine)machine.RawObject;
            var stateResult = raw.SessionState(out var state);
            var pidResult = raw.SessionPID(out var processId);
            return $"VirtualBox 6.1 IMachine.SessionState HRESULT=0x{stateResult:X8}, state={state}; " +
                   $"SessionPID HRESULT=0x{pidResult:X8}, pid={processId}; {DescribeSessionProcess(processId)}.";
        }

        if (apiVersion.StartsWith("7.0", StringComparison.Ordinal))
        {
            var raw = (VirtualBox.Interop.V7_0_6.IMachine)machine.RawObject;
            var stateResult = raw.SessionState(out var state);
            var pidResult = raw.SessionPID(out var processId);
            return $"VirtualBox 7.0 IMachine.SessionState HRESULT=0x{stateResult:X8}, state={state}; " +
                   $"SessionPID HRESULT=0x{pidResult:X8}, pid={processId}; {DescribeSessionProcess(processId)}.";
        }

        if (apiVersion.StartsWith("7.1", StringComparison.Ordinal))
        {
            var raw = (VirtualBox.Interop.V7_1_8.IMachine)machine.RawObject;
            var stateResult = raw.SessionState(out var state);
            var pidResult = raw.SessionPID(out var processId);
            return $"VirtualBox 7.1 IMachine.SessionState HRESULT=0x{stateResult:X8}, state={state}; " +
                   $"SessionPID HRESULT=0x{pidResult:X8}, pid={processId}; {DescribeSessionProcess(processId)}.";
        }

        var latest = (VirtualBox.Interop.V7_2_24.IMachine)machine.RawObject;
        var latestStateResult = latest.SessionState(out var latestState);
        var latestPidResult = latest.SessionPID(out var latestProcessId);
        return $"VirtualBox 7.2 IMachine.SessionState HRESULT=0x{latestStateResult:X8}, state={latestState}; " +
               $"SessionPID HRESULT=0x{latestPidResult:X8}, pid={latestProcessId}; {DescribeSessionProcess(latestProcessId)}.";
    }
    [RealVirtualBoxIntegrationFact]
    public void CreatesAndRegistersMachineUsingManagedApi()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));

        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var machineName = "VirtualBox.PowerShell.CreateRegister." + Guid.NewGuid().ToString("N");
        var settingsFile = Path.Combine(Path.GetTempPath(), machineName + ".vbox");
        var options = new VirtualBoxMachineCreateOptions(machineName, "Other_64", settingsFile);
        using var machine = connection.CreateMachine(options);
        var registered = false;

        try
        {
            Assert.Equal(machineName, machine.Name);
            Assert.Equal("Other_64", machine.OSTypeId);
            Assert.False(string.IsNullOrWhiteSpace(machine.Id));

            machine.SetName(machineName);
            machine.SetDescription("Managed API integration test");
            machine.SetOSTypeId("Other_64");
            machine.SetCPUCount(2);
            machine.SetMemorySize(512);
            machine.SetGroups(new[] { "/sdk-managed" });

            connection.RegisterMachine(machine);
            registered = true;
            machine.SaveSettings();

            Assert.Equal("Managed API integration test", machine.Description);
            Assert.Equal(2u, machine.CPUCount);
            Assert.Equal(512u, machine.MemorySize);
            Assert.Contains("/sdk-managed", machine.GetGroups());

            using var found = connection.FindMachine(machine.Id);
            Assert.Equal(machine.Id, found.Id);
            Assert.Equal(machineName, found.Name);
            Assert.Equal("Managed API integration test", found.Description);
            Assert.Equal("Other_64", found.OSTypeId);
            Assert.Equal(2u, found.CPUCount);
            Assert.Equal(512u, found.MemorySize);
            Assert.Contains("/sdk-managed", found.GetGroups());
            Assert.Equal(settingsFile, found.SettingsFilePath);
        }
        finally
        {
            if (registered)
            {
                using var cleanupProgress = machine.UnregisterAndDeleteConfig(VirtualBoxMachineCleanupMode.Full);
                cleanupProgress.WaitForCompletion(120_000);
                Assert.True(cleanupProgress.IsCompleted, "DeleteConfig progress should complete.");
                Assert.False(File.Exists(settingsFile), "DeleteConfig should remove the temporary machine settings file.");
            }
        }
    }


    [RealVirtualBoxIntegrationFact]
    public void CreatesDeletesAndClonesBaseAndDifferencingStorageWithEnumSafeArrays()
    {
        var apiVersion = Environment.GetEnvironmentVariable("VBOX_INTEGRATION_API_VERSION");
        Assert.False(string.IsNullOrWhiteSpace(apiVersion));
        using var connection = VirtualBoxConnection.Connect(apiVersion!);
        var suffix = Guid.NewGuid().ToString("N");
        var parentLocation = Path.Combine(Path.GetTempPath(), $"VBoxMediumParent-{suffix}.vdi");
        var targetLocation = Path.Combine(Path.GetTempPath(), $"VBoxMediumDiff-{suffix}.vdi");
        var cloneBaseLocation = Path.Combine(Path.GetTempPath(), $"VBoxMediumCloneBase-{suffix}.vdi");
        var cloneDiffLocation = Path.Combine(Path.GetTempPath(), $"VBoxMediumCloneDiff-{suffix}.vdi");
        var resizeCloneLocation = Path.Combine(Path.GetTempPath(), $"VBoxMediumResizeClone-{suffix}.vdi");
        VirtualBoxMedium? parent = null;
        VirtualBoxMedium? target = null;
        VirtualBoxMedium? cloneBaseTarget = null;
        VirtualBoxMedium? cloneDiffTarget = null;
        VirtualBoxMedium? resizeCloneTarget = null;
        try
        {
            parent = connection.CreateMedium("VDI", parentLocation, VirtualBoxAccessMode.ReadWrite, VirtualBoxDeviceType.HardDisk);
            using (var createBase = parent.CreateBaseStorage(8L * 1024 * 1024, new[] { "Standard" }))
                createBase.WaitForCompletion(120_000);
            Assert.Equal(VirtualBoxMediumState.Created, parent.RefreshState());

            var readLock = parent.LockRead();
            try
            {
                Assert.Equal(VirtualBoxMediumState.LockedRead, parent.RefreshState());
                Assert.Throws<InvalidOperationException>(() => parent!.Dispose());
            }
            finally
            {
                readLock.Dispose();
            }
            Assert.Equal(VirtualBoxMediumState.Created, parent.RefreshState());

            using (var writeLock = parent.LockWrite())
                Assert.Equal(VirtualBoxMediumState.LockedWrite, parent.RefreshState());
            Assert.Equal(VirtualBoxMediumState.Created, parent.RefreshState());

            target = connection.CreateMedium("VDI", targetLocation, VirtualBoxAccessMode.ReadWrite, VirtualBoxDeviceType.HardDisk);
            using (var createDiff = parent.CreateDiffStorage(target, new[] { "Standard" }))
                createDiff.WaitForCompletion(120_000);
            Assert.Equal(VirtualBoxMediumState.Created, target.RefreshState());
            Assert.Equal(VirtualBoxMediumState.Created, parent.RefreshState());

            cloneBaseTarget = connection.CreateMedium("VDI", cloneBaseLocation, VirtualBoxAccessMode.ReadWrite, VirtualBoxDeviceType.HardDisk);
            using (var cloneBase = parent.CloneToBase(cloneBaseTarget, new[] { "Standard" }))
                cloneBase.WaitForCompletion(120_000);
            Assert.Equal(VirtualBoxMediumState.Created, cloneBaseTarget.RefreshState());

            cloneDiffTarget = connection.CreateMedium("VDI", cloneDiffLocation, VirtualBoxAccessMode.ReadWrite, VirtualBoxDeviceType.HardDisk);
            using (var cloneDiff = target.CloneTo(cloneDiffTarget, new[] { "Standard" }, parent))
                cloneDiff.WaitForCompletion(120_000);
            Assert.Equal(VirtualBoxMediumState.Created, cloneDiffTarget.RefreshState());

            resizeCloneTarget = connection.CreateMedium("VDI", resizeCloneLocation, VirtualBoxAccessMode.ReadWrite, VirtualBoxDeviceType.HardDisk);
            if (apiVersion!.StartsWith("6.1", StringComparison.OrdinalIgnoreCase))
            {
                Assert.Throws<NotSupportedException>(() => parent!.ResizeAndCloneTo(resizeCloneTarget!, 16L * 1024 * 1024));
                Assert.Equal(VirtualBoxMediumState.NotCreated, resizeCloneTarget.RefreshState());
            }
            else
            {
                using (var resizeClone = parent.ResizeAndCloneTo(resizeCloneTarget, 16L * 1024 * 1024, new[] { "Standard" }))
                    resizeClone.WaitForCompletion(120_000);
                Assert.Equal(VirtualBoxMediumState.Created, resizeCloneTarget.RefreshState());
            }

            using (var deleteCloneDiff = cloneDiffTarget.DeleteStorage())
                deleteCloneDiff.WaitForCompletion(120_000);
            Assert.Equal(VirtualBoxMediumState.NotCreated, cloneDiffTarget.RefreshState());
            using (var deleteCloneBase = cloneBaseTarget.DeleteStorage())
                deleteCloneBase.WaitForCompletion(120_000);
            Assert.Equal(VirtualBoxMediumState.NotCreated, cloneBaseTarget.RefreshState());
            if (resizeCloneTarget.RefreshState() == VirtualBoxMediumState.Created)
            {
                using var deleteResizeClone = resizeCloneTarget.DeleteStorage();
                deleteResizeClone.WaitForCompletion(120_000);
                Assert.Equal(VirtualBoxMediumState.NotCreated, resizeCloneTarget.RefreshState());
            }

            using (var deleteDiff = target.DeleteStorage())
                deleteDiff.WaitForCompletion(120_000);
            Assert.Equal(VirtualBoxMediumState.NotCreated, target.RefreshState());
            using (var deleteBase = parent.DeleteStorage())
                deleteBase.WaitForCompletion(120_000);
            Assert.Equal(VirtualBoxMediumState.NotCreated, parent.RefreshState());
        }
        finally
        {
            try { CleanupMediumStorage(resizeCloneTarget); }
            finally
            {
                try { CleanupMediumStorage(cloneDiffTarget); }
                finally
                {
                    try { CleanupMediumStorage(cloneBaseTarget); }
                    finally
                    {
                        try { CleanupMediumStorage(target); }
                        finally { CleanupMediumStorage(parent); }
                    }
                }
            }
            foreach (var location in new[] { resizeCloneLocation, cloneDiffLocation, cloneBaseLocation, targetLocation, parentLocation })
                if (File.Exists(location)) File.Delete(location);
        }
    }

    private static void CleanupMediumStorage(VirtualBoxMedium? medium)
    {
        if (medium is null) return;
        try
        {
            if (medium.RefreshState() == VirtualBoxMediumState.Created)
            {
                using var cleanup = medium.DeleteStorage();
                cleanup.WaitForCompletion(120_000);
            }
        }
        finally { medium.Dispose(); }
    }

}
