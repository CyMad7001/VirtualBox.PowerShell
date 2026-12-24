using System;
using System.Linq;
using VirtualBox.Runtime;
using Xunit;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxManagedHostSurfaceTests
{
    [Fact]
    public void MachineExposesHostAndMachineInventorySurfaces()
    {
        var properties = typeof(VirtualBoxMachine).GetProperties().Select(property => property.Name).ToArray();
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
        Assert.Equal(typeof(string), typeof(VirtualBoxMachine).GetMethod("GetNetworkAdapterProperty")!.ReturnType);
        Assert.Equal(typeof(void), typeof(VirtualBoxMachine).GetMethod("SetNetworkAdapterProperty")!.ReturnType);
        Assert.Contains("GetUsbDeviceFilters", methods);
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxUsbDeviceFilter>), typeof(VirtualBoxMachine).GetMethod("GetUsbDeviceFilters")!.ReturnType);
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxUsbDeviceFilter>), typeof(VirtualBoxConnection).GetMethod("GetHostUsbDeviceFilters")!.ReturnType);
        Assert.Equal(new[] { "Name", "Active", "VendorId", "ProductId", "Revision", "Manufacturer", "Product", "SerialNumber", "Port", "Remote", "MaskedInterfaces" }, typeof(VirtualBoxUsbDeviceFilter).GetProperties().Select(property => property.Name).ToArray());
        Assert.Equal(typeof(VirtualBoxNetworkAdapter), typeof(VirtualBoxMachine).GetMethod("GetNetworkAdapter")!.ReturnType);
        Assert.Equal(new[] { "AdapterType", "Slot", "Enabled", "MACAddress", "AttachmentType", "BridgedInterface", "HostOnlyInterface", "InternalNetwork", "NATNetwork", "GenericDriver", "CableConnected", "PromiscuousModePolicy", "TraceEnabled", "TraceFile", "BootPriority", "BandwidthGroup", "CloudNetwork", "HostOnlyNetwork", "LineSpeed" }, typeof(VirtualBoxNetworkAdapter).GetProperties().Select(property => property.Name).ToArray());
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
