using System.Collections.Generic;
using System;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxManagedHostSurfaceTests
{
    [Fact]
    public void HostDnsConfigurationIsCopiedIntoImmutableSnapshots()
    {
        var nameServers = new List<string> { "1.1.1.1", "8.8.8.8" };
        var searchStrings = new List<string> { "corp.example", "example.test" };
        var host = new VirtualBoxHost(8, 8, 4, 4, 16384, 8192, "Linux", "6.8", 0,
            Array.Empty<VirtualBoxHostPhysicalDrive>(), Array.Empty<VirtualBoxHostAudioDevice>(), Array.Empty<VirtualBoxHostVideoInputDevice>(), Array.Empty<VirtualBoxHostDrive>(), Array.Empty<VirtualBoxHostDrive>(),
            nameServers, "example.test", searchStrings);

        nameServers.Add("9.9.9.9");
        searchStrings.Clear();

        Assert.NotNull(host.NameServers);
        Assert.NotNull(host.SearchStrings);
        Assert.Equal(new[] { "1.1.1.1", "8.8.8.8" }, host.NameServers!);
        Assert.Equal("example.test", host.DomainName);
        Assert.Equal(new[] { "corp.example", "example.test" }, host.SearchStrings!);

        var serverList = Assert.IsAssignableFrom<IList<string>>(host.NameServers!);
        var searchList = Assert.IsAssignableFrom<IList<string>>(host.SearchStrings!);
        Assert.True(serverList.IsReadOnly);
        Assert.True(searchList.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => serverList.Add("9.9.9.9"));
        Assert.Throws<NotSupportedException>(() => searchList.Clear());

        var emptyHost = new VirtualBoxHost(2, 2, 1, 1, 4096, 2048, "Windows", "10", 0,
            Array.Empty<VirtualBoxHostPhysicalDrive>(), Array.Empty<VirtualBoxHostAudioDevice>(), Array.Empty<VirtualBoxHostVideoInputDevice>(), Array.Empty<VirtualBoxHostDrive>(), Array.Empty<VirtualBoxHostDrive>(),
            Array.Empty<string>(), string.Empty, Array.Empty<string>());
        Assert.Empty(emptyHost.NameServers);
        Assert.Equal(string.Empty, emptyHost.DomainName);
        Assert.Empty(emptyHost.SearchStrings);
    }

    [Fact]
    public void HostDriveSnapshotsAreCopiedAndImmutable()
    {
        var dvdDrive = new VirtualBoxHostDrive("dvd-id", "D:\\", "DVD drive", "RAW",
            default, default, default, 0, 0, true);
        var floppyDrive = new VirtualBoxHostDrive("floppy-id", "A:\\", "Floppy drive", "RAW",
            default, default, default, 0, 0, true);
        var dvdDrives = new List<VirtualBoxHostDrive> { dvdDrive };
        var floppyDrives = new List<VirtualBoxHostDrive> { floppyDrive };
        var host = new VirtualBoxHost(8, 8, 4, 4, 16384, 8192, "Linux", "6.8", 0,
            Array.Empty<VirtualBoxHostPhysicalDrive>(), Array.Empty<VirtualBoxHostAudioDevice>(), Array.Empty<VirtualBoxHostVideoInputDevice>(), dvdDrives, floppyDrives,
            Array.Empty<string>(), string.Empty, Array.Empty<string>());

        dvdDrives.Clear();
        floppyDrives.Clear();

        Assert.Single(host.DVDDrives);
        Assert.Same(dvdDrive, host.DVDDrives[0]);
        Assert.Equal("dvd-id", host.DVDDrives[0].Id);
        Assert.Equal("D:\\", host.DVDDrives[0].Location);
        Assert.Equal("DVD drive", host.DVDDrives[0].Name);
        Assert.Equal("RAW", host.DVDDrives[0].Format);
        Assert.True(host.DVDDrives[0].IsReadOnly);
        Assert.Single(host.FloppyDrives);
        Assert.Same(floppyDrive, host.FloppyDrives[0]);
        Assert.Equal("floppy-id", host.FloppyDrives[0].Id);
        Assert.Equal("A:\\", host.FloppyDrives[0].Location);

        var dvdList = Assert.IsAssignableFrom<IList<VirtualBoxHostDrive>>(host.DVDDrives);
        var floppyList = Assert.IsAssignableFrom<IList<VirtualBoxHostDrive>>(host.FloppyDrives);
        Assert.True(dvdList.IsReadOnly);
        Assert.True(floppyList.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => dvdList.Add(floppyDrive));
        Assert.Throws<NotSupportedException>(() => floppyList.Clear());
    }

    [Fact]
    public void HostPhysicalDriveAndPartitionSnapshotsAreCopiedAndImmutable()
    {
        var partition = new VirtualBoxHostDrivePartition(1, 1024 * 1024, 2048,
            VirtualBoxHostDrivePartitionType.Linux, true, 0x83, 1, 2, 3, 4, 5, 6,
            "type-guid", "partition-guid", "root");
        var partitions = new List<VirtualBoxHostDrivePartition> { partition };
        var drive = new VirtualBoxHostPhysicalDrive("\\Device\\Harddisk0",
            VirtualBoxHostDrivePartitioningType.GPT, "drive-guid", 512, 1024L * 1024 * 1024,
            "NVMe model", partitions);
        var drives = new List<VirtualBoxHostPhysicalDrive> { drive };
        var host = new VirtualBoxHost(8, 8, 4, 4, 16384, 8192, "Linux", "6.8", 0,
            drives, Array.Empty<VirtualBoxHostAudioDevice>(), Array.Empty<VirtualBoxHostVideoInputDevice>(),
            Array.Empty<VirtualBoxHostDrive>(), Array.Empty<VirtualBoxHostDrive>(),
            Array.Empty<string>(), string.Empty, Array.Empty<string>());

        partitions.Clear();
        drives.Clear();

        Assert.Single(host.HostDrives!);
        Assert.Same(drive, host.HostDrives![0]);
        Assert.Equal("\\Device\\Harddisk0", drive.DrivePath);
        Assert.Equal(VirtualBoxHostDrivePartitioningType.GPT, drive.PartitioningType);
        Assert.Equal("drive-guid", drive.Uuid);
        Assert.Equal(512u, drive.SectorSize);
        Assert.Equal(1024L * 1024 * 1024, drive.Size);
        Assert.Equal("NVMe model", drive.Model);
        Assert.Single(drive.Partitions);
        Assert.Equal(VirtualBoxHostDrivePartitionType.Linux, drive.Partitions[0].Type);
        Assert.True(drive.Partitions[0].Active);
        Assert.Equal(0x83u, drive.Partitions[0].TypeMBR);
        Assert.Equal("type-guid", drive.Partitions[0].TypeUuid);
        Assert.Equal("partition-guid", drive.Partitions[0].Uuid);
        Assert.Equal("root", drive.Partitions[0].Name);

        var hostList = Assert.IsAssignableFrom<IList<VirtualBoxHostPhysicalDrive>>(host.HostDrives);
        var partitionList = Assert.IsAssignableFrom<IList<VirtualBoxHostDrivePartition>>(drive.Partitions);
        Assert.True(hostList.IsReadOnly);
        Assert.True(partitionList.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => hostList.Clear());
        Assert.Throws<NotSupportedException>(() => partitionList.Clear());

        var unsupportedHost = new VirtualBoxHost(2, 2, 1, 1, 4096, 2048, "Windows", "10", 0,
            null, null, Array.Empty<VirtualBoxHostVideoInputDevice>(), Array.Empty<VirtualBoxHostDrive>(), Array.Empty<VirtualBoxHostDrive>(),
            Array.Empty<string>(), string.Empty, Array.Empty<string>());
        Assert.Null(unsupportedHost.HostDrives);
    }

    [Fact]
    public void HostAudioDeviceSnapshotsAreCopiedAndPreserveReleaseAbsence()
    {
        var device = new VirtualBoxHostAudioDevice("audio-id", "USB headset",
            VirtualBoxHostAudioDeviceType.ExternalUSB, VirtualBoxHostAudioDirection.Duplex,
            true, false, true, VirtualBoxHostAudioDeviceState.Active);
        var devices = new List<VirtualBoxHostAudioDevice> { device };
        var host = new VirtualBoxHost(8, 8, 4, 4, 16384, 8192, "Linux", "6.8", 0,
            Array.Empty<VirtualBoxHostPhysicalDrive>(), devices, Array.Empty<VirtualBoxHostVideoInputDevice>(), Array.Empty<VirtualBoxHostDrive>(), Array.Empty<VirtualBoxHostDrive>(),
            Array.Empty<string>(), string.Empty, Array.Empty<string>());

        devices.Clear();

        Assert.Single(host.AudioDevices!);
        Assert.Same(device, host.AudioDevices![0]);
        Assert.Equal("audio-id", host.AudioDevices[0].Id);
        Assert.Equal("USB headset", host.AudioDevices[0].Name);
        Assert.Equal(VirtualBoxHostAudioDeviceType.ExternalUSB, host.AudioDevices[0].Type);
        Assert.Equal(VirtualBoxHostAudioDirection.Duplex, host.AudioDevices[0].Usage);
        Assert.True(host.AudioDevices[0].DefaultIn);
        Assert.False(host.AudioDevices[0].DefaultOut);
        Assert.True(host.AudioDevices[0].IsHotPlug);
        Assert.Equal(VirtualBoxHostAudioDeviceState.Active, host.AudioDevices[0].State);

        var deviceList = Assert.IsAssignableFrom<IList<VirtualBoxHostAudioDevice>>(host.AudioDevices);
        Assert.True(deviceList.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => deviceList.Clear());

        var unsupportedHost = new VirtualBoxHost(2, 2, 1, 1, 4096, 2048, "Windows", "10", 0,
            null, null, Array.Empty<VirtualBoxHostVideoInputDevice>(), Array.Empty<VirtualBoxHostDrive>(), Array.Empty<VirtualBoxHostDrive>(),
            Array.Empty<string>(), string.Empty, Array.Empty<string>());
        Assert.Null(unsupportedHost.AudioDevices);
    }

    [Fact]
    public void HostVideoInputDeviceSnapshotsAreCopiedAndImmutable()
    {
        var device = new VirtualBoxHostVideoInputDevice("USB camera", "\\Device\\Video0", "front-camera");
        var devices = new List<VirtualBoxHostVideoInputDevice> { device };
        var host = new VirtualBoxHost(8, 8, 4, 4, 16384, 8192, "Linux", "6.8", 0,
            Array.Empty<VirtualBoxHostPhysicalDrive>(), Array.Empty<VirtualBoxHostAudioDevice>(), devices, Array.Empty<VirtualBoxHostDrive>(), Array.Empty<VirtualBoxHostDrive>(),
            Array.Empty<string>(), string.Empty, Array.Empty<string>());

        devices.Clear();

        Assert.Single(host.VideoInputDevices);
        Assert.Same(device, host.VideoInputDevices[0]);
        Assert.Equal("USB camera", host.VideoInputDevices[0].Name);
        Assert.Equal("\\Device\\Video0", host.VideoInputDevices[0].Path);
        Assert.Equal("front-camera", host.VideoInputDevices[0].Alias);
        var deviceList = Assert.IsAssignableFrom<IList<VirtualBoxHostVideoInputDevice>>(host.VideoInputDevices);
        Assert.True(deviceList.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => deviceList.Clear());
    }

    [Fact]
    public void MachineExposesHostAndMachineInventorySurfaces()
    {
        var properties = typeof(VirtualBoxMachine).GetProperties().Select(property => property.Name).ToArray();
        var hostProperties = typeof(VirtualBoxHost).GetProperties().Select(property => property.Name).ToArray();
        Assert.Contains("NameServers", hostProperties);
        Assert.Contains("DomainName", hostProperties);
        Assert.Contains("SearchStrings", hostProperties);
        Assert.Contains("DVDDrives", hostProperties);
        Assert.Contains("FloppyDrives", hostProperties);
        Assert.Contains("VideoInputDevices", hostProperties);
        Assert.Contains("AudioDevices", hostProperties);
        Assert.Contains("SettingsFilePath", properties);
        Assert.Contains("SnapshotFolder", properties);
        Assert.Contains("CPUExecutionCap", properties);
        var methods = typeof(VirtualBoxMachine).GetMethods().Select(method => method.Name).ToArray();
        Assert.Contains("GetConfigurationInfo", methods);
        Assert.Contains("GetExtraData", methods);
        Assert.Contains("GetExtraDataKeys", methods);
        Assert.Contains("GetGroups", methods);
        Assert.Contains("GetCurrentSnapshotInfo", methods);
        Assert.Contains("FindSnapshotInfo", methods);
        Assert.Contains("RestoreSnapshot", methods);
        Assert.Contains("GetGuestProperty", methods);
        Assert.Contains("GetSharedFolders", methods);
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxHostUsbDevice>), typeof(VirtualBoxConnection).GetMethod("GetHostUsbDevices")!.ReturnType);
        Assert.Equal(new[] { "Id", "VendorId", "ProductId", "Revision", "Manufacturer", "Product", "SerialNumber", "Address", "Port", "PortPath", "Version", "Speed", "Remote", "DeviceInfo", "Backend", "State" }, typeof(VirtualBoxHostUsbDevice).GetProperties().Select(property => property.Name).ToArray());
        Assert.Contains("GetUsbControllers", methods);
        Assert.Contains("GetNetworkAdapter", methods);
        Assert.Contains("GetNetworkAdapterProperty", methods);
        Assert.Contains("SetNetworkAdapterProperty", methods);
        Assert.Contains("GetNetworkAdapterNatEngine", methods);
        Assert.Contains("SetNetworkAdapterNatEngineConfiguration", methods);
        Assert.Contains("AddNetworkAdapterNatRedirect", methods);
        Assert.Contains("RemoveNetworkAdapterNatRedirect", methods);
        Assert.Equal(typeof(VirtualBoxNatEngine), typeof(VirtualBoxMachine).GetMethod("GetNetworkAdapterNatEngine")!.ReturnType);
        Assert.Equal(typeof(void), typeof(VirtualBoxMachine).GetMethod("SetNetworkAdapterNatEngineConfiguration")!.ReturnType);
        Assert.Equal(typeof(void), typeof(VirtualBoxMachine).GetMethod("AddNetworkAdapterNatRedirect")!.ReturnType);
        Assert.Equal(typeof(void), typeof(VirtualBoxMachine).GetMethod("RemoveNetworkAdapterNatRedirect")!.ReturnType);
        Assert.Equal(typeof(string), typeof(VirtualBoxMachine).GetMethod("GetNetworkAdapterProperty")!.ReturnType);
        Assert.Equal(typeof(void), typeof(VirtualBoxMachine).GetMethod("SetNetworkAdapterProperty")!.ReturnType);
        Assert.Contains("GetUsbDeviceFilters", methods);
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxUsbDeviceFilter>), typeof(VirtualBoxMachine).GetMethod("GetUsbDeviceFilters")!.ReturnType);
        Assert.Contains("AddUsbDeviceFilter", methods);
        Assert.Contains("UpdateUsbDeviceFilter", methods);
        Assert.Contains("RemoveUsbDeviceFilter", methods);
        Assert.Equal(typeof(void), typeof(VirtualBoxMachine).GetMethod("AddUsbDeviceFilter")!.ReturnType);
        Assert.Equal(typeof(void), typeof(VirtualBoxMachine).GetMethod("UpdateUsbDeviceFilter")!.ReturnType);
        Assert.Equal(typeof(void), typeof(VirtualBoxMachine).GetMethod("RemoveUsbDeviceFilter")!.ReturnType);
        Assert.Equal(new[] { "Name", "Active", "VendorId", "ProductId", "Revision", "Manufacturer", "Product", "SerialNumber", "Port", "Remote", "MaskedInterfaces" }, typeof(VirtualBoxMachineUsbDeviceFilterOptions).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxUsbDeviceFilter>), typeof(VirtualBoxConnection).GetMethod("GetHostUsbDeviceFilters")!.ReturnType);
        Assert.Equal(new[] { "Name", "Active", "VendorId", "ProductId", "Revision", "Manufacturer", "Product", "SerialNumber", "Port", "Remote", "MaskedInterfaces", "Action" }, typeof(VirtualBoxUsbDeviceFilter).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(typeof(VirtualBoxNetworkAdapter), typeof(VirtualBoxMachine).GetMethod("GetNetworkAdapter")!.ReturnType);
        Assert.Equal(new[] { "AdapterType", "Slot", "Enabled", "MACAddress", "AttachmentType", "BridgedInterface", "HostOnlyInterface", "InternalNetwork", "NATNetwork", "GenericDriver", "CableConnected", "PromiscuousModePolicy", "TraceEnabled", "TraceFile", "BootPriority", "BandwidthGroup", "CloudNetwork", "HostOnlyNetwork", "LineSpeed" }, typeof(VirtualBoxNetworkAdapter).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(new[] { "Network", "HostIP", "TFTPPrefix", "TFTPBootFile", "TFTPNextServer", "AliasMode", "DNSPassDomain", "DNSProxy", "DNSUseHostResolver", "Redirects", "NetworkSettings", "LocalhostReachable", "ForwardBroadcast", "EnableTFTP", "NatMRU", "IPv6Enabled", "IPv6Prefix" }, typeof(VirtualBoxNatEngine).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(new[] { "Network", "HostIP", "TFTPPrefix", "TFTPBootFile", "TFTPNextServer", "AliasMode", "DNSPassDomain", "DNSProxy", "DNSUseHostResolver", "NetworkSettings", "LocalhostReachable", "ForwardBroadcast", "EnableTFTP", "NatMRU", "IPv6Enabled", "IPv6Prefix" }, typeof(VirtualBoxNatEngineConfiguration).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(new[] { "Mtu", "SocketSend", "SocketReceive", "TcpWindowSend", "TcpWindowReceive" }, typeof(VirtualBoxNatNetworkSettings).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(new[] { "Name", "Protocol", "HostIP", "HostPort", "GuestIP", "GuestPort" }, typeof(VirtualBoxNatRedirect).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(0, (int)VirtualBoxNatProtocol.Udp);
        Assert.Equal(1, (int)VirtualBoxNatProtocol.Tcp);
        Assert.Equal(1u, (uint)VirtualBoxNatAliasMode.Log);
        Assert.Equal(2u, (uint)VirtualBoxNatAliasMode.ProxyOnly);
        Assert.Equal(4u, (uint)VirtualBoxNatAliasMode.UseSamePorts);
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxUsbController>), typeof(VirtualBoxMachine).GetMethod("GetUsbControllers")!.ReturnType);
        Assert.Equal(new[] { "Name", "Type", "UsbStandard" }, typeof(VirtualBoxUsbController).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxSharedFolder>), typeof(VirtualBoxMachine).GetMethod("GetSharedFolders")!.ReturnType);
        Assert.Equal(new[] { "Name", "HostPath", "Accessible", "Writable", "AutoMount", "AutoMountPoint", "LastAccessError", "SymlinkPolicy" }, typeof(VirtualBoxSharedFolder).GetProperties().Select(property => property.Name).ToArray());
        Assert.Contains("GetGuestProperties", methods);
        Assert.Contains("SetGuestProperty", methods);
        Assert.Contains("DeleteGuestProperty", methods);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<VirtualBoxGuestProperty>), typeof(VirtualBoxMachine).GetMethod("GetGuestProperties")!.ReturnType);
        Assert.Equal(typeof(VirtualBoxGuestProperty), typeof(VirtualBoxMachine).GetMethod("GetGuestProperty")!.ReturnType);
        Assert.Equal(new[] { "Name", "Value", "TimeStamp", "Flags" }, typeof(VirtualBoxGuestProperty).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(typeof(VirtualBoxProgress), typeof(VirtualBoxMachine).GetMethod("RestoreSnapshot")!.ReturnType);
        Assert.Equal(typeof(VirtualBoxSnapshot), typeof(VirtualBoxMachine).GetMethod("FindSnapshotInfo")!.ReturnType);
        Assert.Equal(typeof(VirtualBoxSnapshot), typeof(VirtualBoxMachine).GetMethod("GetCurrentSnapshotInfo")!.ReturnType);
        Assert.Equal(new[] { "Id", "Name", "Description", "TimeStamp", "ChildrenCount", "IsOnline", "Children" }, typeof(VirtualBoxSnapshot).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(new[] { "Id", "Name", "Description", "TimeStamp", "ChildrenCount", "IsOnline" }, typeof(VirtualBoxSnapshotInfo).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(typeof(string), typeof(VirtualBoxMachine).GetMethod("GetExtraData")!.ReturnType);
        Assert.Equal(typeof(System.Collections.Generic.IReadOnlyList<string>), typeof(VirtualBoxMachine).GetMethod("GetExtraDataKeys")!.ReturnType);
        Assert.Equal(new[] { "HardwareVersion", "HardwareUUID", "MemoryBalloonSize", "CPUHotPlugEnabled", "PageFusionEnabled", "CPUIDPortabilityLevel", "SnapshotCount", "LastStateChange", "StateFilePath", "LogFolder" },
            typeof(VirtualBoxMachineConfiguration).GetProperties().Select(property => property.Name).ToArray());
    }
}
