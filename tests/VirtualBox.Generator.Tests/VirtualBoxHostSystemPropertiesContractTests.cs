using System.Collections.Generic;
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using Xunit;
using VirtualBox.Runtime;

namespace VirtualBox.Generator.Tests;

public sealed class VirtualBoxHostSystemPropertiesContractTests
{
    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void HostContract_ExposesTheCommonReadOnlyHardwareAndOperatingSystemMembers(string release)
    {
        var (host, _) = GetContracts(release);

        Assert.True(host.IsInterface);
        Assert.NotEqual(Guid.Empty, host.GUID);
        Assert.NotNull(host.GetCustomAttribute<ComImportAttribute>());

        AssertOutParameter(host, "ProcessorCount", typeof(uint));
        AssertOutParameter(host, "ProcessorCoreCount", typeof(uint));
        AssertOutParameter(host, "ProcessorOnlineCount", typeof(uint));
        AssertOutParameter(host, "MemorySize", typeof(uint));
        AssertOutParameter(host, "MemoryAvailable", typeof(uint));
        AssertOutParameter(host, "OperatingSystem", typeof(IntPtr));
        AssertOutParameter(host, "OSVersion", typeof(IntPtr));
        AssertOutParameter(host, "UTCTime", typeof(long));
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void HostOnlyNetworkLifecycleMethodsMatchTheReleaseSpecificComAbi(string release)
    {
        var (host, _) = GetContracts(release);
        AssertMethodParameters(host, "CreateHostOnlyNetworkInterface", typeof(IntPtr).MakeByRefType(), typeof(IntPtr).MakeByRefType());
        AssertMethodParameters(host, "RemoveHostOnlyNetworkInterface", typeof(IntPtr), typeof(IntPtr).MakeByRefType());

        var networkInterface = host.Assembly.GetType(host.Namespace + ".IHostNetworkInterface", throwOnError: true)!;
        AssertMethodParameters(networkInterface, "EnableStaticIPConfig", typeof(IntPtr), typeof(IntPtr));
        AssertMethodParameters(networkInterface, "EnableDynamicIPConfig");
        AssertMethodParameters(networkInterface, "DHCPRediscover");
        AssertMethodParameters(networkInterface, "EnableStaticIPConfigV6", typeof(IntPtr), typeof(uint));
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void SystemPropertiesContract_ExposesTheCommonGuestLimitsAndDefaults(string release)
    {
        var (_, properties) = GetContracts(release);

        Assert.True(properties.IsInterface);
        Assert.NotEqual(Guid.Empty, properties.GUID);
        Assert.NotNull(properties.GetCustomAttribute<ComImportAttribute>());

        AssertOutParameter(properties, "MinGuestRAM", typeof(uint));
        AssertOutParameter(properties, "MaxGuestRAM", typeof(uint));
        AssertOutParameter(properties, "MinGuestVRAM", typeof(uint));
        AssertOutParameter(properties, "MaxGuestVRAM", typeof(uint));
        AssertOutParameter(properties, "InfoVDSize", typeof(long));
        AssertOutParameter(properties, "FreeDiskSpaceWarning", typeof(long));
        AssertOutParameter(properties, "FreeDiskSpacePercentWarning", typeof(uint));
        AssertOutParameter(properties, "FreeDiskSpaceError", typeof(long));
        AssertOutParameter(properties, "FreeDiskSpacePercentError", typeof(uint));
        AssertOutParameter(properties, "LogHistoryCount", typeof(uint));
        AssertOutParameter(properties, "LoggingLevel", typeof(IntPtr));
        AssertOutParameter(properties, "MediumFormats", typeof(IntPtr));
        AssertOutParameter(properties, "VRDEAuthLibrary", typeof(IntPtr));
        AssertOutParameter(properties, "WebServiceAuthLibrary", typeof(IntPtr));
        AssertOutParameter(properties, "DefaultVRDEExtPack", typeof(IntPtr));
        AssertOutParameter(properties, "AutostartDatabasePath", typeof(IntPtr));
        AssertOutParameter(properties, "DefaultAdditionsISO", typeof(IntPtr));
        AssertOutParameter(properties, "DefaultFrontend", typeof(IntPtr));
        AssertOutParameter(properties, "ProxyURL", typeof(IntPtr));
        AssertOutParameter(properties, "MinGuestCPUCount", typeof(uint));
        AssertOutParameter(properties, "MaxGuestCPUCount", typeof(uint));
        AssertOutParameter(properties, "MaxGuestMonitors", typeof(uint));
        AssertOutParameter(properties, "DefaultMachineFolder", typeof(IntPtr));
        AssertOutParameter(properties, "DefaultHardDiskFormat", typeof(IntPtr));
        AssertOutParameter(properties, "DefaultAudioDriver", properties.Assembly.GetType(properties.Namespace + ".AudioDriverType", throwOnError: true)!);
        AssertOutParameter(properties, "ProxyMode", properties.Assembly.GetType(properties.Namespace + ".ProxyMode", throwOnError: true)!);
        AssertOutParameter(properties, "SupportedClipboardModes", typeof(IntPtr));
        AssertOutParameter(properties, "SupportedDnDModes", typeof(IntPtr));
        AssertOutParameter(properties, "SupportedPointingHIDTypes", typeof(IntPtr));
        AssertOutParameter(properties, "SupportedKeyboardHIDTypes", typeof(IntPtr));
        AssertOutParameter(properties, "SupportedVFSTypes", typeof(IntPtr));
        AssertOutParameter(properties, "SupportedImportOptions", typeof(IntPtr));
        AssertOutParameter(properties, "SupportedExportOptions", typeof(IntPtr));
        AssertOutParameter(properties, "SupportedRecordingAudioCodecs", typeof(IntPtr));
        AssertOutParameter(properties, "SupportedRecordingVideoCodecs", typeof(IntPtr));
        AssertOutParameter(properties, "SupportedNetworkAttachmentTypes", typeof(IntPtr));
        var networkAttachment = properties.Assembly.GetType(properties.Namespace + ".NetworkAttachmentType", throwOnError: true)!;
        AssertEnumValue(networkAttachment, "Null", 0);
        AssertEnumValue(networkAttachment, "NAT", 1);
        AssertEnumValue(networkAttachment, "Bridged", 2);
        AssertEnumValue(networkAttachment, "Internal", 3);
        AssertEnumValue(networkAttachment, "HostOnly", 4);
        AssertEnumValue(networkAttachment, "Generic", 5);
        AssertEnumValue(networkAttachment, "NATNetwork", 6);
        AssertEnumValue(networkAttachment, "Cloud", 7);
        if (release == "6.1.4")
            Assert.DoesNotContain("HostOnlyNetwork", Enum.GetNames(networkAttachment));
        else
            AssertEnumValue(networkAttachment, "HostOnlyNetwork", 8);

        if (release == "6.1.4" || release == "7.0.6")
        {
            AssertOutParameter(properties, "SupportedParavirtProviders", typeof(IntPtr));
            AssertOutParameter(properties, "SupportedNetworkAdapterTypes", typeof(IntPtr));
            var paravirt = properties.Assembly.GetType(properties.Namespace + ".ParavirtProvider", throwOnError: true)!;
            var networkAdapter = properties.Assembly.GetType(properties.Namespace + ".NetworkAdapterType", throwOnError: true)!;
            AssertEnumValue(paravirt, "None", 0);
            AssertEnumValue(paravirt, "Default", 1);
            AssertEnumValue(paravirt, "Legacy", 2);
            AssertEnumValue(paravirt, "Minimal", 3);
            AssertEnumValue(paravirt, "HyperV", 4);
            AssertEnumValue(paravirt, "KVM", 5);
            AssertEnumValue(networkAdapter, "Null", 0);
            AssertEnumValue(networkAdapter, "Am79C970A", 1);
            AssertEnumValue(networkAdapter, "Am79C973", 2);
            AssertEnumValue(networkAdapter, "I82540EM", 3);
            AssertEnumValue(networkAdapter, "I82543GC", 4);
            AssertEnumValue(networkAdapter, "I82545EM", 5);
            AssertEnumValue(networkAdapter, "Virtio", 6);
            AssertEnumValue(networkAdapter, "Am79C960", 7);
            if (release == "6.1.4")
            {
                AssertEnumValue(networkAdapter, "Virtio_1_0", 8);
                Assert.DoesNotContain("NE2000", Enum.GetNames(networkAdapter));
            }
            else
            {
                AssertEnumValue(networkAdapter, "NE2000", 8);
                AssertEnumValue(networkAdapter, "NE1000", 9);
                AssertEnumValue(networkAdapter, "WD8013", 10);
                AssertEnumValue(networkAdapter, "WD8003", 11);
                AssertEnumValue(networkAdapter, "ELNK2", 12);
                AssertEnumValue(networkAdapter, "ELNK1", 13);
            }
        }
        else
        {
            // These properties moved from ISystemProperties to IPlatformProperties in 7.1.
            Assert.Null(properties.GetMethod("SupportedParavirtProviders"));
            Assert.Null(properties.GetMethod("SupportedNetworkAdapterTypes"));
        }
        if (release == "6.1.4")
        {
            Assert.Null(properties.GetMethod("SupportedRecordingFeatures"));
        }
        else
        {
            AssertOutParameter(properties, "SupportedRecordingFeatures", typeof(IntPtr));
            var recordingFeature = properties.Assembly.GetType(properties.Namespace + ".RecordingFeature", throwOnError: true)!;
            AssertEnumValue(recordingFeature, "None", 0);
            AssertEnumValue(recordingFeature, "Video", 1);
            AssertEnumValue(recordingFeature, "Audio", 2);
        }
        if (release == "6.1.4" || release == "7.0.6")
        {
            Assert.Null(properties.GetMethod("SupportedGraphicsFeatures"));
        }
        else
        {
            AssertOutParameter(properties, "SupportedGraphicsFeatures", typeof(IntPtr));
            var graphicsFeature = properties.Assembly.GetType(properties.Namespace + ".GraphicsFeature", throwOnError: true)!;
            AssertEnumValue(graphicsFeature, "None", 0);
            AssertEnumValue(graphicsFeature, "Acceleration3D", 2);
            if (release == "7.1.8")
                AssertEnumValue(graphicsFeature, "Acceleration2DVideo", 1);
            else
                Assert.DoesNotContain("Acceleration2DVideo", Enum.GetNames(graphicsFeature));
        }
        var recordingAudio = properties.Assembly.GetType(properties.Namespace + ".RecordingAudioCodec", throwOnError: true)!;
        var recordingVideo = properties.Assembly.GetType(properties.Namespace + ".RecordingVideoCodec", throwOnError: true)!;
        AssertEnumValue(recordingAudio, "None", 0);
        AssertEnumValue(recordingAudio, "WavPCM", 1);
        AssertEnumValue(recordingVideo, "None", 0);
        if (release == "6.1.4")
        {
            AssertEnumValue(recordingAudio, "Opus", 2);
            Assert.DoesNotContain("MP3", Enum.GetNames(recordingAudio));
            AssertEnumValue(recordingVideo, "VP8", 1);
            AssertEnumValue(recordingVideo, "VP9", 2);
            AssertEnumValue(recordingVideo, "AV1", 3);
            Assert.DoesNotContain("MJPEG", Enum.GetNames(recordingVideo));
        }
        else
        {
            AssertEnumValue(recordingAudio, "MP3", 2);
            AssertEnumValue(recordingAudio, "OggVorbis", 3);
            AssertEnumValue(recordingAudio, "Opus", 4);
            AssertEnumValue(recordingAudio, "Other", 5);
            AssertEnumValue(recordingVideo, "MJPEG", 1);
            AssertEnumValue(recordingVideo, "H262", 2);
            AssertEnumValue(recordingVideo, "H264", 3);
            AssertEnumValue(recordingVideo, "H265", 4);
            AssertEnumValue(recordingVideo, "H266", 5);
            AssertEnumValue(recordingVideo, "VP8", 6);
            AssertEnumValue(recordingVideo, "VP9", 7);
            AssertEnumValue(recordingVideo, "AV1", 8);
            AssertEnumValue(recordingVideo, "Other", 9);
        }
        var importOptions = properties.Assembly.GetType(properties.Namespace + ".ImportOptions", throwOnError: true)!;
        var exportOptions = properties.Assembly.GetType(properties.Namespace + ".ExportOptions", throwOnError: true)!;
        AssertEnumValue(importOptions, "KeepAllMACs", 1);
        AssertEnumValue(importOptions, "KeepNATMACs", 2);
        AssertEnumValue(importOptions, "ImportToVDI", 3);
        AssertEnumValue(exportOptions, "CreateManifest", 1);
        AssertEnumValue(exportOptions, "ExportDVDImages", 2);
        AssertEnumValue(exportOptions, "StripAllMACs", 3);
        AssertEnumValue(exportOptions, "StripAllNonNATMACs", 4);
        if (release == "7.2.24")
            AssertEnumValue(importOptions, "KeepExtraData", 4);
        else
            Assert.DoesNotContain("KeepExtraData", Enum.GetNames(importOptions));
        var vfsType = properties.Assembly.GetType(properties.Namespace + ".VFSType", throwOnError: true)!;
        AssertEnumValue(vfsType, "File", 1);
        AssertEnumValue(vfsType, "Cloud", 2);
        AssertEnumValue(vfsType, "S3", 3);
        AssertEnumValue(vfsType, "WebDav", 4);
        var pointingHidType = properties.Assembly.GetType(properties.Namespace + ".PointingHIDType", throwOnError: true)!;
        var keyboardHidType = properties.Assembly.GetType(properties.Namespace + ".KeyboardHIDType", throwOnError: true)!;
        AssertEnumValue(pointingHidType, "None", 1);
        AssertEnumValue(pointingHidType, "PS2Mouse", 2);
        AssertEnumValue(pointingHidType, "USBMouse", 3);
        AssertEnumValue(pointingHidType, "USBTablet", 4);
        AssertEnumValue(pointingHidType, "ComboMouse", 5);
        AssertEnumValue(pointingHidType, "USBMultiTouch", 6);
        AssertEnumValue(keyboardHidType, "None", 1);
        AssertEnumValue(keyboardHidType, "PS2Keyboard", 2);
        AssertEnumValue(keyboardHidType, "USBKeyboard", 3);
        AssertEnumValue(keyboardHidType, "ComboKeyboard", 4);
        if (release == "6.1.4")
            Assert.DoesNotContain("USBMultiTouchScreenPlusPad", Enum.GetNames(pointingHidType));
        else
            AssertEnumValue(pointingHidType, "USBMultiTouchScreenPlusPad", 7);
        var clipboardMode = properties.Assembly.GetType(properties.Namespace + ".ClipboardMode", throwOnError: true)!;
        var dndMode = properties.Assembly.GetType(properties.Namespace + ".DnDMode", throwOnError: true)!;
        AssertEnumValue(clipboardMode, "Disabled", 0);
        AssertEnumValue(clipboardMode, "HostToGuest", 1);
        AssertEnumValue(clipboardMode, "GuestToHost", 2);
        AssertEnumValue(clipboardMode, "Bidirectional", 3);
        AssertEnumValue(dndMode, "Disabled", 0);
        AssertEnumValue(dndMode, "HostToGuest", 1);
        AssertEnumValue(dndMode, "GuestToHost", 2);
        AssertEnumValue(dndMode, "Bidirectional", 3);
        if (release == "6.1.4")
        {
            Assert.Null(properties.GetMethod("DefaultCryptoExtPack"));
            Assert.Null(properties.GetMethod("LanguageId"));
        }
        else
        {
            AssertOutParameter(properties, "DefaultCryptoExtPack", typeof(IntPtr));
            AssertOutParameter(properties, "LanguageId", typeof(IntPtr));
        }
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void SystemPropertiesContract_ExposesSupportedPlatformArchitecturesOnlyFrom71(string release)
    {
        var (_, properties) = GetContracts(release);
        if (release == "6.1.4" || release == "7.0.6")
        {
            Assert.Null(properties.GetMethod("SupportedPlatformArchitectures"));
            return;
        }

        AssertOutParameter(properties, "SupportedPlatformArchitectures", typeof(IntPtr));
        var architecture = properties.Assembly.GetType(properties.Namespace + ".PlatformArchitecture", throwOnError: true)!;
        AssertEnumValue(architecture, "None", 0);
        AssertEnumValue(architecture, "x86", 1);
        AssertEnumValue(architecture, "ARM", 2);
    }

    [Fact]
    public void SystemPropertiesSnapshotExposesOptionalPlatformArchitectureList()
    {
        Assert.Equal(typeof(IReadOnlyList<string>), typeof(VirtualBoxSystemProperties)
            .GetProperty("SupportedPlatformArchitectures")!.PropertyType);
    }

    [Fact]
    public void UnsupportedDiskThresholdsAreRepresentedAsNullableValues()
    {
        Assert.Equal(typeof(long?), typeof(VirtualBox.Runtime.VirtualBoxSystemProperties).GetProperty("FreeDiskSpaceWarning")!.PropertyType);
        Assert.Equal(typeof(uint?), typeof(VirtualBox.Runtime.VirtualBoxSystemProperties).GetProperty("FreeDiskSpacePercentWarning")!.PropertyType);
        Assert.Equal(typeof(long?), typeof(VirtualBox.Runtime.VirtualBoxSystemProperties).GetProperty("FreeDiskSpaceError")!.PropertyType);
        Assert.Equal(typeof(uint?), typeof(VirtualBox.Runtime.VirtualBoxSystemProperties).GetProperty("FreeDiskSpacePercentError")!.PropertyType);
    }

    [Fact]
    public void SystemPropertiesSnapshotPreservesAudioProxyAndOptionalReleaseDefaults()
    {
        var type = typeof(VirtualBoxSystemProperties);
        Assert.Equal(typeof(string), type.GetProperty("DefaultAudioDriver")!.PropertyType);
        Assert.Equal(typeof(string), type.GetProperty("ProxyMode")!.PropertyType);
        Assert.Equal(typeof(string), type.GetProperty("DefaultCryptoExtPack")!.PropertyType);
        Assert.Equal(typeof(string), type.GetProperty("LanguageId")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedClipboardModes")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedDnDModes")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedPointingHIDTypes")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedKeyboardHIDTypes")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedVFSTypes")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedImportOptions")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedExportOptions")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedRecordingAudioCodecs")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedRecordingVideoCodecs")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedRecordingFeatures")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedGraphicsFeatures")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedParavirtProviders")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedNetworkAdapterTypes")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty("SupportedNetworkAttachmentTypes")!.PropertyType);
    }

    [Fact]
    public void HostVideoInputDeviceInterfaceMatchesAllSupportedReleaseContracts()
    {
        var expectedIid = new Guid("e8c25d4d-ac97-4c16-b3e2-81bd8a57cc27");
        var releases = new[]
        {
            typeof(VirtualBox.Interop.V6_1_4.IHostVideoInputDevice),
            typeof(VirtualBox.Interop.V7_0_6.IHostVideoInputDevice),
            typeof(VirtualBox.Interop.V7_1_8.IHostVideoInputDevice),
            typeof(VirtualBox.Interop.V7_2_24.IHostVideoInputDevice)
        };

        foreach (var release in releases)
        {
            Assert.Equal(expectedIid, release.GUID);
            AssertOutParameter(release, "Name", typeof(IntPtr));
            AssertOutParameter(release, "Path", typeof(IntPtr));
            AssertOutParameter(release, "Alias", typeof(IntPtr));
        }
    }

    [Fact]
    public void HostUsbDeviceSourceMethodsMatchAllSupportedReleaseContracts()
    {
        var hosts = new[]
        {
            typeof(VirtualBox.Interop.V6_1_4.IHost),
            typeof(VirtualBox.Interop.V7_0_6.IHost),
            typeof(VirtualBox.Interop.V7_1_8.IHost),
            typeof(VirtualBox.Interop.V7_2_24.IHost)
        };

        foreach (var host in hosts)
        {
            AssertMethodParameters(host, "AddUSBDeviceSource",
                typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr), typeof(IntPtr));
            AssertMethodParameters(host, "RemoveUSBDeviceSource", typeof(IntPtr));
            Assert.Null(host.Assembly.GetType(host.Namespace + ".IHostUSBDeviceSource"));
        }
    }

    [Fact]
    public void HostPhysicalDriveAndPartitionInterfacesMatchAllSevenReleaseContracts()
    {
        Assert.DoesNotContain(typeof(VirtualBox.Interop.V6_1_4.IHost).GetMethods(), method => method.Name == "HostDrives");
        Assert.Null(typeof(VirtualBox.Interop.V6_1_4.IHost).Assembly.GetType("VirtualBox.Interop.V6_1_4.IHostDrive"));
        Assert.Null(typeof(VirtualBox.Interop.V6_1_4.IHost).Assembly.GetType("VirtualBox.Interop.V6_1_4.IHostDrivePartition"));

        var driveIid = new Guid("70e2e0c3-332c-4d72-b822-2db16e2cb31b");
        var partitionIid = new Guid("4f529a14-ace3-407c-9c49-066e8e8027f0");
        var hosts = new[]
        {
            typeof(VirtualBox.Interop.V7_0_6.IHost),
            typeof(VirtualBox.Interop.V7_1_8.IHost),
            typeof(VirtualBox.Interop.V7_2_24.IHost)
        };
        var drives = new[]
        {
            typeof(VirtualBox.Interop.V7_0_6.IHostDrive),
            typeof(VirtualBox.Interop.V7_1_8.IHostDrive),
            typeof(VirtualBox.Interop.V7_2_24.IHostDrive)
        };
        var partitions = new[]
        {
            typeof(VirtualBox.Interop.V7_0_6.IHostDrivePartition),
            typeof(VirtualBox.Interop.V7_1_8.IHostDrivePartition),
            typeof(VirtualBox.Interop.V7_2_24.IHostDrivePartition)
        };

        foreach (var host in hosts)
            AssertOutParameter(host, "HostDrives", typeof(IntPtr));

        foreach (var drive in drives)
        {
            Assert.Equal(driveIid, drive.GUID);
            AssertOutParameter(drive, "DrivePath", typeof(IntPtr));
            AssertOutParameter(drive, "PartitioningType", drive.Assembly.GetType(drive.Namespace + ".PartitioningType", throwOnError: true)!);
            AssertOutParameter(drive, "Uuid", typeof(IntPtr));
            AssertOutParameter(drive, "SectorSize", typeof(uint));
            AssertOutParameter(drive, "Size", typeof(long));
            AssertOutParameter(drive, "Model", typeof(IntPtr));
            AssertOutParameter(drive, "Partitions", typeof(IntPtr));
        }

        foreach (var partition in partitions)
        {
            Assert.Equal(partitionIid, partition.GUID);
            AssertOutParameter(partition, "Number", typeof(uint));
            AssertOutParameter(partition, "Size", typeof(long));
            AssertOutParameter(partition, "Start", typeof(long));
            AssertOutParameter(partition, "Type", partition.Assembly.GetType(partition.Namespace + ".PartitionType", throwOnError: true)!);
            AssertOutParameter(partition, "Active", typeof(int));
            foreach (var name in new[] { "TypeMBR", "StartCylinder", "StartHead", "StartSector", "EndCylinder", "EndHead", "EndSector" })
                AssertOutParameter(partition, name, typeof(uint));
            foreach (var name in new[] { "TypeUuid", "Uuid", "Name" })
                AssertOutParameter(partition, name, typeof(IntPtr));
        }

        var partitioningType = drives[0].Assembly.GetType(drives[0].Namespace + ".PartitioningType", throwOnError: true)!;
        AssertEnumValue(partitioningType, "MBR", 0);
        AssertEnumValue(partitioningType, "GPT", 1);
        Assert.Equal(0, (int)VirtualBoxHostDrivePartitioningType.MBR);
        Assert.Equal(1, (int)VirtualBoxHostDrivePartitioningType.GPT);

        var sourcePartitionTypes = partitions[0].Assembly.GetType(partitions[0].Namespace + ".PartitionType", throwOnError: true)!;
        var expectedNames = Enum.GetNames(sourcePartitionTypes);
        Assert.Equal(152, expectedNames.Length);
        Assert.Equal(expectedNames, Enum.GetNames(typeof(VirtualBoxHostDrivePartitionType)));
        foreach (var release in partitions)
        {
            var releaseEnum = release.Assembly.GetType(release.Namespace + ".PartitionType", throwOnError: true)!;
            Assert.Equal(expectedNames, Enum.GetNames(releaseEnum));
            foreach (var name in expectedNames)
                Assert.Equal(Convert.ToInt32(Enum.Parse(sourcePartitionTypes, name)),
                    Convert.ToInt32(Enum.Parse(typeof(VirtualBoxHostDrivePartitionType), name)));
        }
    }

    [Fact]
    public void HostAudioDeviceInventoryMatchesTheVersionGatedComAbi()
    {
        Assert.DoesNotContain(typeof(VirtualBox.Interop.V6_1_4.IHost).GetMethods(), method => method.Name == "AudioDevices");
        Assert.Null(typeof(VirtualBox.Interop.V6_1_4.IHost).Assembly.GetType("VirtualBox.Interop.V6_1_4.IHostAudioDevice"));
        Assert.Null(typeof(VirtualBox.Interop.V6_1_4.IHost).Assembly.GetType("VirtualBox.Interop.V6_1_4.AudioDeviceType"));

        var expectedIid = new Guid("cfde1265-3140-4048-a81f-a1e280dfbd75");
        var releases = new[]
        {
            typeof(VirtualBox.Interop.V7_0_6.IHostAudioDevice),
            typeof(VirtualBox.Interop.V7_1_8.IHostAudioDevice),
            typeof(VirtualBox.Interop.V7_2_24.IHostAudioDevice)
        };
        var hosts = new[]
        {
            typeof(VirtualBox.Interop.V7_0_6.IHost),
            typeof(VirtualBox.Interop.V7_1_8.IHost),
            typeof(VirtualBox.Interop.V7_2_24.IHost)
        };

        foreach (var host in hosts)
            AssertOutParameter(host, "AudioDevices", typeof(IntPtr));

        foreach (var release in releases)
        {
            Assert.Equal(expectedIid, release.GUID);
            AssertOutParameter(release, "Id", typeof(IntPtr));
            AssertOutParameter(release, "Name", typeof(IntPtr));
            AssertOutParameter(release, "Type", release.Assembly.GetType(release.Namespace + ".AudioDeviceType", throwOnError: true)!);
            AssertOutParameter(release, "Usage", release.Assembly.GetType(release.Namespace + ".AudioDirection", throwOnError: true)!);
            AssertOutParameter(release, "DefaultIn", typeof(int));
            AssertOutParameter(release, "DefaultOut", typeof(int));
            AssertOutParameter(release, "IsHotPlug", typeof(int));
            AssertOutParameter(release, "State", release.Assembly.GetType(release.Namespace + ".AudioDeviceState", throwOnError: true)!);
            var propertyMethod = release.GetMethod("GetProperty");
            Assert.NotNull(propertyMethod);
            Assert.Equal(typeof(int), propertyMethod!.ReturnType);
            var propertyParameters = propertyMethod.GetParameters();
            Assert.Equal(2, propertyParameters.Length);
            Assert.Equal(typeof(IntPtr), propertyParameters[0].ParameterType);
            Assert.True((propertyParameters[0].Attributes & ParameterAttributes.In) != 0);
            Assert.Equal(typeof(IntPtr).MakeByRefType(), propertyParameters[1].ParameterType);
            Assert.True(propertyParameters[1].IsOut);

            var deviceType = release.Assembly.GetType(release.Namespace + ".AudioDeviceType", throwOnError: true)!;
            var direction = release.Assembly.GetType(release.Namespace + ".AudioDirection", throwOnError: true)!;
            var state = release.Assembly.GetType(release.Namespace + ".AudioDeviceState", throwOnError: true)!;
            AssertEnumValue(deviceType, "Unknown", 0);
            AssertEnumValue(deviceType, "BuiltLin", 1);
            AssertEnumValue(deviceType, "ExternalUSB", 2);
            AssertEnumValue(deviceType, "ExternalOther", 3);
            AssertEnumValue(direction, "Unknown", 0);
            AssertEnumValue(direction, "In", 1);
            AssertEnumValue(direction, "Out", 2);
            AssertEnumValue(direction, "Duplex", 3);
            AssertEnumValue(state, "Unknown", 0);
            AssertEnumValue(state, "Active", 1);
            AssertEnumValue(state, "Disabled", 2);
            AssertEnumValue(state, "NotPresent", 3);
            AssertEnumValue(state, "Unplugged", 4);
        }

        Assert.Equal(0, (int)VirtualBoxHostAudioDeviceType.Unknown);
        Assert.Equal(1, (int)VirtualBoxHostAudioDeviceType.BuiltLin);
        Assert.Equal(2, (int)VirtualBoxHostAudioDeviceType.ExternalUSB);
        Assert.Equal(3, (int)VirtualBoxHostAudioDeviceType.ExternalOther);
        Assert.Equal(0, (int)VirtualBoxHostAudioDirection.Unknown);
        Assert.Equal(1, (int)VirtualBoxHostAudioDirection.In);
        Assert.Equal(2, (int)VirtualBoxHostAudioDirection.Out);
        Assert.Equal(3, (int)VirtualBoxHostAudioDirection.Duplex);
        Assert.Equal(0, (int)VirtualBoxHostAudioDeviceState.Unknown);
        Assert.Equal(1, (int)VirtualBoxHostAudioDeviceState.Active);
        Assert.Equal(2, (int)VirtualBoxHostAudioDeviceState.Disabled);
        Assert.Equal(3, (int)VirtualBoxHostAudioDeviceState.NotPresent);
        Assert.Equal(4, (int)VirtualBoxHostAudioDeviceState.Unplugged);
    }

    [Fact]
    public void HostDriveAndDnsMembersMatchAllSupportedReleaseContracts()
    {
        AssertOutParameter(typeof(VirtualBox.Interop.V6_1_4.IHost), "VideoInputDevices", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V6_1_4.IHost), "DVDDrives", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V6_1_4.IHost), "FloppyDrives", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V6_1_4.IHost), "NameServers", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V6_1_4.IHost), "DomainName", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V6_1_4.IHost), "SearchStrings", typeof(IntPtr));

        AssertOutParameter(typeof(VirtualBox.Interop.V7_0_6.IHost), "VideoInputDevices", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_0_6.IHost), "DVDDrives", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_0_6.IHost), "FloppyDrives", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_0_6.IHost), "NameServers", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_0_6.IHost), "DomainName", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_0_6.IHost), "SearchStrings", typeof(IntPtr));

        AssertOutParameter(typeof(VirtualBox.Interop.V7_1_8.IHost), "VideoInputDevices", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_1_8.IHost), "DVDDrives", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_1_8.IHost), "FloppyDrives", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_1_8.IHost), "NameServers", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_1_8.IHost), "DomainName", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_1_8.IHost), "SearchStrings", typeof(IntPtr));

        AssertOutParameter(typeof(VirtualBox.Interop.V7_2_24.IHost), "VideoInputDevices", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_2_24.IHost), "DVDDrives", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_2_24.IHost), "FloppyDrives", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_2_24.IHost), "NameServers", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_2_24.IHost), "DomainName", typeof(IntPtr));
        AssertOutParameter(typeof(VirtualBox.Interop.V7_2_24.IHost), "SearchStrings", typeof(IntPtr));
    }

    [Fact]
    public void HostNetworkInterfaceFindersMatchAllSupportedReleaseComAbis()
    {
        var releases = new[]
        {
            typeof(VirtualBox.Interop.V6_1_4.IHost),
            typeof(VirtualBox.Interop.V7_0_6.IHost),
            typeof(VirtualBox.Interop.V7_1_8.IHost),
            typeof(VirtualBox.Interop.V7_2_24.IHost)
        };

        foreach (var release in releases)
        {
            foreach (var name in new[] { "FindHostNetworkInterfaceByName", "FindHostNetworkInterfaceById" })
            {
                var method = release.GetMethod(name);
                Assert.NotNull(method);
                var parameters = method!.GetParameters();
                Assert.Equal(2, parameters.Length);
                Assert.Equal(typeof(IntPtr), parameters[0].ParameterType);
                Assert.True((parameters[0].Attributes & ParameterAttributes.In) != 0);
                Assert.Equal(typeof(IntPtr).MakeByRefType(), parameters[1].ParameterType);
                Assert.True(parameters[1].IsOut);
            }

            var typedMethod = release.GetMethod("FindHostNetworkInterfacesOfType");
            Assert.NotNull(typedMethod);
            var typedParameters = typedMethod!.GetParameters();
            Assert.Equal(2, typedParameters.Length);
            Assert.Equal(release.Assembly.GetType(release.Namespace + ".HostNetworkInterfaceType", throwOnError: true), typedParameters[0].ParameterType);
            Assert.True((typedParameters[0].Attributes & ParameterAttributes.In) != 0);
            Assert.Equal(typeof(IntPtr).MakeByRefType(), typedParameters[1].ParameterType);
            Assert.True(typedParameters[1].IsOut);
            var comEnum = release.Assembly.GetType(release.Namespace + ".HostNetworkInterfaceType", throwOnError: true)!;
            foreach (var value in new[] { VirtualBoxHostNetworkInterfaceType.Bridged, VirtualBoxHostNetworkInterfaceType.HostOnly })
                Assert.Equal((int)value, Convert.ToInt32(Enum.Parse(comEnum, value.ToString())));
        }
    }

    [Fact]
    public void HostUsbDeviceFindersMatchAllSupportedReleaseComAbis()
    {
        var releases = new[]
        {
            typeof(VirtualBox.Interop.V6_1_4.IHost),
            typeof(VirtualBox.Interop.V7_0_6.IHost),
            typeof(VirtualBox.Interop.V7_1_8.IHost),
            typeof(VirtualBox.Interop.V7_2_24.IHost)
        };

        foreach (var release in releases)
        foreach (var name in new[] { "FindUSBDeviceById", "FindUSBDeviceByAddress" })
        {
            var method = release.GetMethod(name);
            Assert.NotNull(method);
            var parameters = method!.GetParameters();
            Assert.Equal(2, parameters.Length);
            Assert.Equal(typeof(IntPtr), parameters[0].ParameterType);
            Assert.True((parameters[0].Attributes & ParameterAttributes.In) != 0);
            Assert.Equal(typeof(IntPtr).MakeByRefType(), parameters[1].ParameterType);
            Assert.True(parameters[1].IsOut);
        }
    }

    [Fact]
    public void HostDvdAndFloppyFindersMatchAllSupportedReleaseComAbis()
    {
        var releases = new[]
        {
            typeof(VirtualBox.Interop.V6_1_4.IHost),
            typeof(VirtualBox.Interop.V7_0_6.IHost),
            typeof(VirtualBox.Interop.V7_1_8.IHost),
            typeof(VirtualBox.Interop.V7_2_24.IHost)
        };

        foreach (var release in releases)
        foreach (var name in new[] { "FindHostDVDDrive", "FindHostFloppyDrive" })
        {
            var method = release.GetMethod(name);
            Assert.NotNull(method);
            Assert.Equal(typeof(int), method!.ReturnType);
            var parameters = method.GetParameters();
            Assert.Equal(2, parameters.Length);
            Assert.Equal(typeof(IntPtr), parameters[0].ParameterType);
            Assert.True((parameters[0].Attributes & ParameterAttributes.In) != 0);
            Assert.Equal(typeof(IntPtr).MakeByRefType(), parameters[1].ParameterType);
            Assert.True(parameters[1].IsOut);
        }
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void HostProcessorCapabilityMembersMatchTheReleaseSpecificComAbi(string release)
    {
        var (host, _) = GetContracts(release);
        var processorFeature = host.Assembly.GetType(host.Namespace + ".ProcessorFeature", throwOnError: true)!;

        AssertMethodParameters(host, "GetProcessorSpeed", typeof(uint), typeof(uint).MakeByRefType());
        AssertMethodParameters(host, "GetProcessorFeature", processorFeature, typeof(int).MakeByRefType());
        AssertMethodParameters(host, "GetProcessorDescription", typeof(uint), typeof(IntPtr).MakeByRefType());
        AssertMethodParameters(host, "GenerateMACAddress", typeof(IntPtr).MakeByRefType());
        AssertMethodParameters(host, "UTCTime", typeof(long).MakeByRefType());
        AssertEnumValue(processorFeature, "HWVirtEx", 0);
        Assert.Equal(0, (int)VirtualBoxProcessorFeature.HWVirtEx);
        Assert.Equal(1, (int)VirtualBoxProcessorFeature.PAE);
        Assert.Equal(2, (int)VirtualBoxProcessorFeature.LongMode);
        Assert.Equal(3, (int)VirtualBoxProcessorFeature.NestedPaging);
        Assert.Equal(4, (int)VirtualBoxProcessorFeature.UnrestrictedGuest);
        Assert.Equal(5, (int)VirtualBoxProcessorFeature.NestedHWVirt);
        AssertEnumValue(processorFeature, "PAE", 1);
        AssertEnumValue(processorFeature, "LongMode", 2);
        AssertEnumValue(processorFeature, "NestedPaging", 3);
        AssertEnumValue(processorFeature, "UnrestrictedGuest", 4);
        AssertEnumValue(processorFeature, "NestedHWVirt", 5);

        if (release == "6.1.4")
        {
            Assert.DoesNotContain("VirtVmsaveVmload", Enum.GetNames(processorFeature));
        }
        else
        {
            AssertEnumValue(processorFeature, "VirtVmsaveVmload", 6);
            Assert.Equal(6, (int)VirtualBoxProcessorFeature.VirtVmsaveVmload);
        }

        if (release == "6.1.4" || release == "7.0.6")
        {
            Assert.Null(host.GetMethod("Architecture"));
            Assert.Null(host.GetMethod("X86"));
            Assert.Null(host.GetMethod("IsExecutionEngineSupported"));
            return;
        }

        var platformArchitecture = host.Assembly.GetType(host.Namespace + ".PlatformArchitecture", throwOnError: true)!;
        AssertMethodParameters(host, "Architecture", platformArchitecture.MakeByRefType());
        AssertEnumValue(platformArchitecture, "None", 0);
        AssertEnumValue(platformArchitecture, "x86", 1);
        AssertEnumValue(platformArchitecture, "ARM", 2);
        Assert.Equal(0, (int)VirtualBoxHostPlatformArchitecture.None);
        Assert.Equal(1, (int)VirtualBoxHostPlatformArchitecture.X86);
        Assert.Equal(2, (int)VirtualBoxHostPlatformArchitecture.ARM);

        var cpuArchitecture = host.Assembly.GetType(host.Namespace + ".CPUArchitecture", throwOnError: true)!;
        AssertEnumValue(cpuArchitecture, "Any", 0);
        AssertEnumValue(cpuArchitecture, "x86", 1);
        AssertEnumValue(cpuArchitecture, "AMD64", 2);
        AssertEnumValue(cpuArchitecture, "ARMv8_32", 3);
        AssertEnumValue(cpuArchitecture, "ARMv8_64", 4);
        Assert.Equal(0, (int)VirtualBoxCpuArchitecture.Any);
        Assert.Equal(1, (int)VirtualBoxCpuArchitecture.X86);
        Assert.Equal(2, (int)VirtualBoxCpuArchitecture.AMD64);
        Assert.Equal(3, (int)VirtualBoxCpuArchitecture.ARMv8_32);
        Assert.Equal(4, (int)VirtualBoxCpuArchitecture.ARMv8_64);
        var executionEngine = host.Assembly.GetType(host.Namespace + ".VMExecutionEngine", throwOnError: true)!;
        AssertMethodParameters(host, "X86", typeof(IntPtr).MakeByRefType());
        AssertMethodParameters(host, "IsExecutionEngineSupported", cpuArchitecture, executionEngine, typeof(int).MakeByRefType());
        AssertEnumValue(executionEngine, "NotSet", 0);
        AssertEnumValue(executionEngine, "Default", 1);
        AssertEnumValue(executionEngine, "HwVirt", 2);
        AssertEnumValue(executionEngine, "NativeApi", 3);
        AssertEnumValue(executionEngine, "Interpreter", 4);
        AssertEnumValue(executionEngine, "Recompiler", 5);
        Assert.Equal(0, (int)VirtualBoxVmExecutionEngine.NotSet);
        Assert.Equal(1, (int)VirtualBoxVmExecutionEngine.Default);
        Assert.Equal(2, (int)VirtualBoxVmExecutionEngine.HwVirt);
        Assert.Equal(3, (int)VirtualBoxVmExecutionEngine.NativeApi);
        Assert.Equal(4, (int)VirtualBoxVmExecutionEngine.Interpreter);
        Assert.Equal(5, (int)VirtualBoxVmExecutionEngine.Recompiler);

        var hostX86 = host.Assembly.GetType(host.Namespace + ".IHostX86", throwOnError: true)!;
        Assert.True(hostX86.IsInterface);
        AssertMethodParameters(hostX86, "GetProcessorCPUIDLeaf",
            typeof(uint), typeof(uint), typeof(uint),
            typeof(uint).MakeByRefType(), typeof(uint).MakeByRefType(),
            typeof(uint).MakeByRefType(), typeof(uint).MakeByRefType());
    }

    private static void AssertMethodParameters(Type contract, string methodName, params Type[] parameterTypes)
    {
        var method = contract.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public,
            binder: null, types: parameterTypes, modifiers: null);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
        Assert.Equal(parameterTypes, System.Linq.Enumerable.Select(method.GetParameters(), parameter => parameter.ParameterType));
    }

    private static void AssertEnumValue(Type enumType, string name, int expected)
    {
        Assert.Equal(expected, Convert.ToInt32(Enum.Parse(enumType, name)));
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void AdditionalSystemPropertiesEnumArraysMatchReleaseContracts(string release)
    {
        var (_, systemProperties) = GetContracts(release);
        foreach (var member in new[]
        {
            "ScreenShotFormats", "SupportedRecordingVRCModes", "SupportedCloneOptions",
            "SupportedAutostopTypes", "SupportedVMProcPriorities", "SupportedPortModes", "SupportedAudioDriverTypes"
        })
            AssertOutParameter(systemProperties, member, typeof(IntPtr));
        if (release == "6.1.4")
        {
            AssertOutParameter(systemProperties, "SupportedRecordingVSMethods", typeof(IntPtr));
            Assert.Null(systemProperties.GetMethod("SupportedRecordingVSModes"));
            Assert.Null(systemProperties.GetMethod("SupportedRecordingARCModes"));
        }
        else
        {
            AssertOutParameter(systemProperties, "SupportedRecordingVSModes", typeof(IntPtr));
            AssertOutParameter(systemProperties, "SupportedRecordingARCModes", typeof(IntPtr));
            Assert.Null(systemProperties.GetMethod("SupportedRecordingVSMethods"));
        }
        if (release == "6.1.4" || release == "7.0.6")
            AssertOutParameter(systemProperties, "SupportedGraphicsControllerTypes", typeof(IntPtr));
        else
            Assert.Null(systemProperties.GetMethod("SupportedGraphicsControllerTypes"));

        var assembly = systemProperties.Assembly;
        var ns = systemProperties.Namespace;
        var bitmap = assembly.GetType(ns + ".BitmapFormat", true)!;
        var clone = assembly.GetType(ns + ".CloneOptions", true)!;
        var autostop = assembly.GetType(ns + ".AutostopType", true)!;
        var priority = assembly.GetType(ns + ".VMProcPriority", true)!;
        var portMode = assembly.GetType(ns + ".PortMode", true)!;
        var audioDriver = assembly.GetType(ns + ".AudioDriverType", true)!;
        AssertEnumValue(bitmap, "Opaque", 0);
        AssertEnumValue(bitmap, "JPEG", 0x4745504A);
        AssertEnumValue(clone, "Link", 1);
        AssertEnumValue(clone, "KeepHwUUIDs", 5);
        AssertEnumValue(autostop, "Disabled", 1);
        AssertEnumValue(autostop, "AcpiShutdown", 4);
        AssertEnumValue(priority, "Invalid", 0);
        AssertEnumValue(priority, "High", 6);
        AssertEnumValue(portMode, "Disconnected", 0);
        AssertEnumValue(portMode, "TCP", 4);
        if (release == "6.1.4")
        {
            var scaling = assembly.GetType(ns + ".RecordingVideoScalingMethod", true)!;
            var rate = assembly.GetType(ns + ".RecordingVideoRateControlMode", true)!;
            AssertEnumValue(scaling, "NearestNeighbor", 1);
            AssertEnumValue(scaling, "Bicubic", 3);
            AssertEnumValue(rate, "CBR", 0);
            AssertEnumValue(rate, "VBR", 1);
            Assert.DoesNotContain("ABR", Enum.GetNames(rate));
            AssertEnumValue(audioDriver, "Null", 0);
            AssertEnumValue(audioDriver, "WinMM", 1);
            AssertEnumValue(audioDriver, "SolAudio", 8);
            var graphics = assembly.GetType(ns + ".GraphicsControllerType", true)!;
            AssertEnumValue(graphics, "Null", 0);
            AssertEnumValue(graphics, "VBoxSVGA", 3);
        }
        else
        {
            var scaling = assembly.GetType(ns + ".RecordingVideoScalingMode", true)!;
            var rate = assembly.GetType(ns + ".RecordingRateControlMode", true)!;
            AssertEnumValue(scaling, "NearestNeighbor", 1);
            AssertEnumValue(scaling, "Bicubic", 3);
            AssertEnumValue(rate, "ABR", 0);
            AssertEnumValue(rate, "CBR", 1);
            AssertEnumValue(rate, "VBR", 2);
            AssertEnumValue(audioDriver, "Default", 0);
            AssertEnumValue(audioDriver, "Null", 1);
            AssertEnumValue(audioDriver, "WAS", 7);
            AssertEnumValue(audioDriver, "SolAudio", 10);
            if (release == "7.0.6")
            {
                var graphics = assembly.GetType(ns + ".GraphicsControllerType", true)!;
                AssertEnumValue(graphics, "Null", 0);
                AssertEnumValue(graphics, "VBoxSVGA", 3);
            }
        }
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void NetworkAndUsbCapabilityQueriesMatchReleaseContracts(string release)
    {
        var (_, systemProperties) = GetContracts(release);
        var assembly = systemProperties.Assembly;
        var queryContract = release == "7.1.8" || release == "7.2.24"
            ? assembly.GetType(systemProperties.Namespace + ".IPlatformProperties", throwOnError: true)!
            : systemProperties;
        var chipset = assembly.GetType(systemProperties.Namespace + ".ChipsetType", throwOnError: true)!;
        var attachment = assembly.GetType(systemProperties.Namespace + ".NetworkAttachmentType", throwOnError: true)!;
        var usbController = assembly.GetType(systemProperties.Namespace + ".USBControllerType", throwOnError: true)!;

        AssertQueryMethod(queryContract, "GetMaxNetworkAdapters", chipset);
        AssertQueryMethod(queryContract, "GetMaxNetworkAdaptersOfType", chipset, attachment);
        AssertQueryMethod(queryContract, "GetMaxInstancesOfUSBControllerType", chipset, usbController);

        AssertEnumValue(chipset, "Null", 0);
        AssertEnumValue(chipset, "PIIX3", 1);
        AssertEnumValue(chipset, "ICH9", 2);
        if (release == "7.1.8" || release == "7.2.24")
            AssertEnumValue(chipset, "ARMv8Virtual", 3);
        else
            Assert.DoesNotContain("ARMv8Virtual", Enum.GetNames(chipset));

        AssertEnumValue(attachment, "NAT", 1);
        AssertEnumValue(attachment, "Cloud", 7);
        if (release == "6.1.4")
            Assert.DoesNotContain("HostOnlyNetwork", Enum.GetNames(attachment));
        else
            AssertEnumValue(attachment, "HostOnlyNetwork", 8);

        AssertEnumValue(usbController, "OHCI", 1);
        AssertEnumValue(usbController, "EHCI", 2);
        AssertEnumValue(usbController, "XHCI", 3);

        Assert.Equal(1, (int)VirtualBoxChipsetType.PIIX3);
        Assert.Equal(2, (int)VirtualBoxChipsetType.ICH9);
        Assert.Equal(3, (int)VirtualBoxChipsetType.ARMv8Virtual);
        Assert.Equal(1, (int)VirtualBoxNetworkAttachmentType.NAT);
        Assert.Equal(8, (int)VirtualBoxNetworkAttachmentType.HostOnlyNetwork);
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void StorageCapabilityQueriesMatchReleaseContracts(string release)
    {
        var (_, systemProperties) = GetContracts(release);
        var assembly = systemProperties.Assembly;
        var queryContract = release == "7.1.8" || release == "7.2.24"
            ? assembly.GetType(systemProperties.Namespace + ".IPlatformProperties", throwOnError: true)!
            : systemProperties;
        var storageBus = assembly.GetType(systemProperties.Namespace + ".StorageBus", throwOnError: true)!;
        var storageController = assembly.GetType(systemProperties.Namespace + ".StorageControllerType", throwOnError: true)!;
        var chipset = assembly.GetType(systemProperties.Namespace + ".ChipsetType", throwOnError: true)!;
        var deviceType = assembly.GetType(systemProperties.Namespace + ".DeviceType", throwOnError: true)!;

        AssertQueryMethod(queryContract, "GetMaxDevicesPerPortForStorageBus", storageBus);
        AssertQueryMethod(queryContract, "GetMinPortCountForStorageBus", storageBus);
        AssertQueryMethod(queryContract, "GetMaxPortCountForStorageBus", storageBus);
        AssertQueryMethod(queryContract, "GetMaxInstancesOfStorageBus", chipset, storageBus);
        AssertQueryMethodWithOutput(queryContract, "GetDeviceTypesForStorageBus", typeof(IntPtr), storageBus);
        AssertQueryMethodWithOutput(queryContract, "GetStorageControllerHotplugCapable", typeof(int), storageController);
        AssertQueryMethodWithOutput(systemProperties, "GetDefaultIoCacheSettingForStorageController", typeof(int), storageController);

        if (release == "6.1.4" || release == "7.0.6")
        {
            AssertQueryMethodWithOutput(systemProperties, "GetStorageBusForStorageControllerType", storageBus, storageController);
            AssertQueryMethodWithOutput(systemProperties, "GetStorageControllerTypesForStorageBus", typeof(IntPtr), storageBus);
        }
        else
        {
            Assert.Null(systemProperties.GetMethod("GetStorageBusForStorageControllerType"));
            Assert.Null(systemProperties.GetMethod("GetStorageControllerTypesForStorageBus"));
            Assert.Null(queryContract.GetMethod("GetStorageBusForStorageControllerType"));
            Assert.Null(queryContract.GetMethod("GetStorageControllerTypesForStorageBus"));
        }

        AssertEnumValue(storageBus, "IDE", 1);
        AssertEnumValue(storageBus, "SATA", 2);
        AssertEnumValue(storageBus, "SCSI", 3);
        AssertEnumValue(storageBus, "Floppy", 4);
        AssertEnumValue(storageBus, "SAS", 5);
        AssertEnumValue(storageBus, "USB", 6);
        AssertEnumValue(storageBus, "PCIe", 7);
        AssertEnumValue(storageBus, "VirtioSCSI", 8);

        AssertEnumValue(storageController, "LsiLogic", 1);
        AssertEnumValue(storageController, "BusLogic", 2);
        AssertEnumValue(storageController, "IntelAhci", 3);
        AssertEnumValue(storageController, "PIIX3", 4);
        AssertEnumValue(storageController, "PIIX4", 5);
        AssertEnumValue(storageController, "ICH6", 6);
        AssertEnumValue(storageController, "I82078", 7);
        AssertEnumValue(storageController, "LsiLogicSas", 8);
        AssertEnumValue(storageController, "USB", 9);
        AssertEnumValue(storageController, "NVMe", 10);
        AssertEnumValue(storageController, "VirtioSCSI", 11);

        AssertEnumValue(deviceType, "Null", 0);
        AssertEnumValue(deviceType, "Floppy", 1);
        AssertEnumValue(deviceType, "DVD", 2);
        AssertEnumValue(deviceType, "HardDisk", 3);
        AssertEnumValue(deviceType, "Network", 4);
        AssertEnumValue(deviceType, "USB", 5);
        AssertEnumValue(deviceType, "SharedFolder", 6);
        AssertEnumValue(deviceType, "Graphics3D", 7);

        Assert.Equal(2, (int)VirtualBoxStorageBus.SATA);
        Assert.Equal(3, (int)VirtualBoxStorageControllerType.IntelAhci);
        Assert.Equal(3, (int)VirtualBoxDeviceType.HardDisk);
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void CpuProfileAndExecutionEngineQueriesMatchReleaseContracts(string release)
    {
        var (_, systemProperties) = GetContracts(release);
        var assembly = systemProperties.Assembly;
        var cpuProfile = assembly.GetType(systemProperties.Namespace + ".ICPUProfile");
        if (release == "6.1.4")
        {
            Assert.Null(cpuProfile);
            Assert.Null(systemProperties.GetMethod("GetCPUProfiles"));
            Assert.Null(systemProperties.GetMethod("GetExecutionEnginesForVmCpuArchitecture"));
            return;
        }

        Assert.NotNull(cpuProfile);
        var cpuArchitecture = assembly.GetType(systemProperties.Namespace + ".CPUArchitecture", throwOnError: true)!;
        AssertQueryMethodWithOutput(systemProperties, "GetCPUProfiles", typeof(IntPtr), cpuArchitecture, typeof(IntPtr));
        AssertOutParameter(cpuProfile!, "Name", typeof(IntPtr));
        AssertOutParameter(cpuProfile!, "FullName", typeof(IntPtr));
        AssertOutParameter(cpuProfile!, "Architecture", cpuArchitecture);

        AssertEnumValue(cpuArchitecture, "Any", 0);
        AssertEnumValue(cpuArchitecture, "x86", 1);
        AssertEnumValue(cpuArchitecture, "AMD64", 2);
        if (release == "7.0.6")
        {
            Assert.DoesNotContain("ARMv8_32", Enum.GetNames(cpuArchitecture));
            Assert.DoesNotContain("ARMv8_64", Enum.GetNames(cpuArchitecture));
            Assert.Null(systemProperties.GetMethod("GetExecutionEnginesForVmCpuArchitecture"));
        }
        else
        {
            AssertEnumValue(cpuArchitecture, "ARMv8_32", 3);
            AssertEnumValue(cpuArchitecture, "ARMv8_64", 4);
            AssertQueryMethodWithOutput(systemProperties, "GetExecutionEnginesForVmCpuArchitecture", typeof(IntPtr), cpuArchitecture);
            var executionEngine = assembly.GetType(systemProperties.Namespace + ".VMExecutionEngine", throwOnError: true)!;
            AssertEnumValue(executionEngine, "NotSet", 0);
            AssertEnumValue(executionEngine, "Default", 1);
            AssertEnumValue(executionEngine, "HwVirt", 2);
            AssertEnumValue(executionEngine, "NativeApi", 3);
            AssertEnumValue(executionEngine, "Interpreter", 4);
            AssertEnumValue(executionEngine, "Recompiler", 5);
        }

        Assert.Equal(1, (int)VirtualBoxCpuArchitecture.X86);
        Assert.Equal(2, (int)VirtualBoxCpuArchitecture.AMD64);
        Assert.Equal(3, (int)VirtualBoxCpuArchitecture.ARMv8_32);
        Assert.Equal(4, (int)VirtualBoxCpuArchitecture.ARMv8_64);
        Assert.Equal(1, (int)VirtualBoxVmExecutionEngine.Default);
        Assert.Equal(5, (int)VirtualBoxVmExecutionEngine.Recompiler);
    }

    [Fact]
    public void CpuProfileSnapshotExposesImmutableProperties()
    {
        var profile = new VirtualBoxCpuProfile("host", "Host CPU", VirtualBoxCpuArchitecture.AMD64);
        Assert.Equal("host", profile.Name);
        Assert.Equal("Host CPU", profile.FullName);
        Assert.Equal(VirtualBoxCpuArchitecture.AMD64, profile.Architecture);
        var properties = typeof(VirtualBoxCpuProfile).GetProperties(BindingFlags.Instance | BindingFlags.Public);
        Assert.Equal(3, properties.Length);
        Assert.All(properties, property => Assert.Null(property.SetMethod));
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void MediumFormatsInterfaceArrayMatchesReleaseContracts(string release)
    {
        var (_, properties) = GetContracts(release);
        AssertOutParameter(properties, "MediumFormats", typeof(IntPtr));

        var mediumFormat = properties.Assembly.GetType(properties.Namespace + ".IMediumFormat", throwOnError: true)!;
        Assert.True(mediumFormat.IsInterface);
        Assert.Equal(new Guid("11be93c7-a862-4dc9-8c89-bf4ba74a886a"), mediumFormat.GUID);
        Assert.NotNull(mediumFormat.GetCustomAttribute<ComImportAttribute>());
        AssertOutParameter(mediumFormat, "Id", typeof(IntPtr));
        AssertOutParameter(mediumFormat, "Name", typeof(IntPtr));
        AssertOutParameter(mediumFormat, "Capabilities", typeof(IntPtr));

        var capabilities = properties.Assembly.GetType(properties.Namespace + ".MediumFormatCapabilities", throwOnError: true)!;
        AssertEnumValue(capabilities, "Uuid", 0x001);
        AssertEnumValue(capabilities, "CreateFixed", 0x002);
        AssertEnumValue(capabilities, "CreateDynamic", 0x004);
        AssertEnumValue(capabilities, "CreateSplit2G", 0x008);
        AssertEnumValue(capabilities, "Differencing", 0x010);
        AssertEnumValue(capabilities, "Asynchronous", 0x020);
        AssertEnumValue(capabilities, "File", 0x040);
        AssertEnumValue(capabilities, "Properties", 0x080);
        AssertEnumValue(capabilities, "TcpNetworking", 0x100);
        AssertEnumValue(capabilities, "VFS", 0x200);
        AssertEnumValue(capabilities, "Discard", 0x400);
        AssertEnumValue(capabilities, "Preferred", 0x800);
        AssertEnumValue(capabilities, "CapabilityMask", 0xFFF);
    }

    [Fact]
    public void MediumFormatSnapshotExposesImmutableProperties()
    {
        Assert.Equal(typeof(string), typeof(VirtualBoxMediumFormat).GetProperty(nameof(VirtualBoxMediumFormat.Id))!.PropertyType);
        Assert.Equal(typeof(string), typeof(VirtualBoxMediumFormat).GetProperty(nameof(VirtualBoxMediumFormat.Name))!.PropertyType);
        var capabilitiesProperty = typeof(VirtualBoxMediumFormat).GetProperty(nameof(VirtualBoxMediumFormat.Capabilities))!;
        Assert.Equal(typeof(IReadOnlyList<string>), capabilitiesProperty.PropertyType);
        Assert.Null(capabilitiesProperty.GetSetMethod(nonPublic: true));
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxMediumFormat>), typeof(VirtualBoxSystemProperties).GetProperty("MediumFormats")!.PropertyType);

        var constructor = typeof(VirtualBoxMediumFormat).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            types: new[] { typeof(string), typeof(string), typeof(IReadOnlyList<string>) },
            modifiers: null);
        Assert.NotNull(constructor);
        var sourceCapabilities = new List<string> { "Uuid" };
        var snapshot = (VirtualBoxMediumFormat)constructor!.Invoke(new object[] { "VDI", "VirtualBox Disk Image", sourceCapabilities });
        sourceCapabilities.Add("CreateFixed");
        Assert.Equal(new[] { "Uuid" }, snapshot.Capabilities);
        var readOnlyCapabilities = Assert.IsAssignableFrom<IList<string>>(snapshot.Capabilities);
        Assert.Throws<NotSupportedException>(() => readOnlyCapabilities.Add("CreateDynamic"));
    }

    [Fact]
    public void AdditionalSystemPropertiesEnumArrayModelsAreNullableReadOnlyLists()
    {
        foreach (var member in new[]
        {
            "ScreenShotFormats", "SupportedRecordingVideoScalingModes", "SupportedRecordingVideoRateControlModes",
            "SupportedRecordingAudioRateControlModes", "SupportedGraphicsControllerTypes", "SupportedCloneOptions",
            "SupportedAutostopTypes", "SupportedVMProcPriorities", "SupportedPortModes", "SupportedAudioDriverTypes"
        })
            Assert.Equal(typeof(IReadOnlyList<string>), typeof(VirtualBoxSystemProperties).GetProperty(member)!.PropertyType);
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void LegacySystemPropertiesCapabilitiesMatchTheirReleaseInterface(string release)
    {
        var (_, systemProperties) = GetContracts(release);
        var members = new[]
        {
            "RawModeSupported", "ExclusiveHwVirt", "SerialPortCount", "ParallelPortCount", "MaxBootPosition",
            "SupportedFirmwareTypes", "SupportedUartTypes", "SupportedUSBControllerTypes",
            "SupportedAudioControllerTypes", "SupportedStorageBuses", "SupportedStorageControllerTypes",
            "SupportedChipsetTypes"
        };
        if (release == "6.1.4" || release == "7.0.6")
        {
            AssertOutParameter(systemProperties, "RawModeSupported", typeof(int));
            AssertOutParameter(systemProperties, "ExclusiveHwVirt", typeof(int));
            AssertOutParameter(systemProperties, "SerialPortCount", typeof(uint));
            AssertOutParameter(systemProperties, "ParallelPortCount", typeof(uint));
            AssertOutParameter(systemProperties, "MaxBootPosition", typeof(uint));
            foreach (var member in members.Skip(5))
                AssertOutParameter(systemProperties, member, typeof(IntPtr));
            var firmware = systemProperties.Assembly.GetType(systemProperties.Namespace + ".FirmwareType", true)!;
            var uart = systemProperties.Assembly.GetType(systemProperties.Namespace + ".UartType", true)!;
            var usb = systemProperties.Assembly.GetType(systemProperties.Namespace + ".USBControllerType", true)!;
            var audio = systemProperties.Assembly.GetType(systemProperties.Namespace + ".AudioControllerType", true)!;
            var storageBus = systemProperties.Assembly.GetType(systemProperties.Namespace + ".StorageBus", true)!;
            var storageController = systemProperties.Assembly.GetType(systemProperties.Namespace + ".StorageControllerType", true)!;
            var chipset = systemProperties.Assembly.GetType(systemProperties.Namespace + ".ChipsetType", true)!;
            AssertEnumValue(firmware, "BIOS", 1);
            AssertEnumValue(firmware, "EFIDUAL", 5);
            AssertEnumValue(uart, "U16450", 0);
            AssertEnumValue(uart, "U16750", 2);
            AssertEnumValue(usb, "OHCI", 1);
            AssertEnumValue(usb, "XHCI", 3);
            AssertEnumValue(usb, "Last", 4);
            AssertEnumValue(audio, "AC97", 0);
            AssertEnumValue(audio, "HDA", 2);
            Assert.DoesNotContain("VirtioSound", Enum.GetNames(audio));
            AssertEnumValue(storageBus, "IDE", 1);
            AssertEnumValue(storageBus, "VirtioSCSI", 8);
            AssertEnumValue(storageController, "LsiLogic", 1);
            AssertEnumValue(storageController, "NVMe", 10);
            AssertEnumValue(storageController, "VirtioSCSI", 11);
            AssertEnumValue(chipset, "PIIX3", 1);
            AssertEnumValue(chipset, "ICH9", 2);
            Assert.DoesNotContain("ARMv8Virtual", Enum.GetNames(chipset));
            if (release == "7.0.6")
            {
                AssertOutParameter(systemProperties, "SupportedIommuTypes", typeof(IntPtr));
                AssertOutParameter(systemProperties, "SupportedTpmTypes", typeof(IntPtr));
                var iommu = systemProperties.Assembly.GetType(systemProperties.Namespace + ".IommuType", true)!;
                var tpm = systemProperties.Assembly.GetType(systemProperties.Namespace + ".TpmType", true)!;
                AssertEnumValue(iommu, "None", 0);
                AssertEnumValue(iommu, "Automatic", 1);
                AssertEnumValue(iommu, "Intel", 3);
                AssertEnumValue(tpm, "None", 0);
                AssertEnumValue(tpm, "v1_2", 1);
                AssertEnumValue(tpm, "Swtpm", 4);
            }
            else
            {
                Assert.Null(systemProperties.GetMethod("SupportedIommuTypes"));
                Assert.Null(systemProperties.GetMethod("SupportedTpmTypes"));
            }
        }
        else
        {
            foreach (var member in members.Append("SupportedIommuTypes").Append("SupportedTpmTypes"))
                Assert.Null(systemProperties.GetMethod(member));
        }
    }

    [Fact]
    public void LegacySystemPropertiesModelFieldsAreNullableAndTyped()
    {
        var type = typeof(VirtualBoxSystemProperties);
        foreach (var member in new[]
        {
            "RawModeSupported", "ExclusiveHwVirt", "SerialPortCount", "ParallelPortCount", "MaxBootPosition",
            "SupportedFirmwareTypes", "SupportedUartTypes", "SupportedUSBControllerTypes",
            "SupportedAudioControllerTypes", "SupportedStorageBuses", "SupportedStorageControllerTypes",
            "SupportedChipsetTypes", "SupportedIommuTypes", "SupportedTpmTypes"
        })
            Assert.NotNull(type.GetProperty(member));
        Assert.Equal(typeof(bool?), type.GetProperty("RawModeSupported")!.PropertyType);
        Assert.Equal(typeof(bool?), type.GetProperty("ExclusiveHwVirt")!.PropertyType);
        Assert.Equal(typeof(uint?), type.GetProperty("SerialPortCount")!.PropertyType);
        Assert.Equal(typeof(uint?), type.GetProperty("ParallelPortCount")!.PropertyType);
        Assert.Equal(typeof(uint?), type.GetProperty("MaxBootPosition")!.PropertyType);
        foreach (var member in new[]
        {
            "SupportedFirmwareTypes", "SupportedUartTypes", "SupportedUSBControllerTypes",
            "SupportedAudioControllerTypes", "SupportedStorageBuses", "SupportedStorageControllerTypes",
            "SupportedChipsetTypes", "SupportedIommuTypes", "SupportedTpmTypes"
        })
            Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty(member)!.PropertyType);
    }

    [Theory]
    [InlineData("6.1.4")]
    [InlineData("7.0.6")]
    [InlineData("7.1.8")]
    [InlineData("7.2.24")]
    public void PlatformPropertiesInterfaceIsExposedOnlyFromVirtualBox71(string release)
    {
        var (_, systemProperties) = GetContracts(release);
        if (release == "6.1.4" || release == "7.0.6")
        {
            Assert.Null(systemProperties.GetMethod("Platform"));
            return;
        }

        AssertOutParameter(systemProperties, "Platform", typeof(IntPtr));
        var platform = systemProperties.Assembly.GetType(systemProperties.Namespace + ".IPlatformProperties", throwOnError: true)!;
        Assert.True(platform.IsInterface);
        Assert.NotEqual(Guid.Empty, platform.GUID);
        Assert.NotNull(platform.GetCustomAttribute<ComImportAttribute>());

        AssertOutParameter(platform, "RawModeSupported", typeof(int));
        AssertOutParameter(platform, "ExclusiveHwVirt", typeof(int));
        AssertOutParameter(platform, "SerialPortCount", typeof(uint));
        AssertOutParameter(platform, "ParallelPortCount", typeof(uint));
        AssertOutParameter(platform, "MaxBootPosition", typeof(uint));
        foreach (var member in new[]
        {
            "SupportedParavirtProviders", "SupportedFirmwareTypes", "SupportedGfxControllerTypes",
            "SupportedNetAdpPromiscModePols", "SupportedNetworkAdapterTypes", "SupportedUartTypes",
            "SupportedUSBControllerTypes", "SupportedAudioControllerTypes", "SupportedBootDevices",
            "SupportedStorageBuses", "SupportedStorageControllerTypes", "SupportedChipsetTypes",
            "SupportedIommuTypes", "SupportedTpmTypes"
        })
            AssertOutParameter(platform, member, typeof(IntPtr));
        AssertOutParameter(platform, "SupportedGuestOSTypes", typeof(IntPtr));
        var guestOsType = platform.Assembly.GetType(platform.Namespace + ".IGuestOSType", throwOnError: true)!;
        Assert.True(guestOsType.IsInterface);
        Assert.NotEqual(Guid.Empty, guestOsType.GUID);
        foreach (var (member, outputType) in new (string, Type)[]
        {
            ("FamilyId", typeof(IntPtr)), ("FamilyDescription", typeof(IntPtr)), ("Id", typeof(IntPtr)),
            ("Subtype", typeof(IntPtr)), ("Description", typeof(IntPtr)), ("Is64Bit", typeof(int)),
            ("PlatformArchitecture", platform.Assembly.GetType(platform.Namespace + ".PlatformArchitecture", true)!),
            ("RecommendedIOAPIC", typeof(int)), ("RecommendedVirtEx", typeof(int)), ("RecommendedRAM", typeof(uint)),
            ("RecommendedGraphicsController", platform.Assembly.GetType(platform.Namespace + ".GraphicsControllerType", true)!),
            ("RecommendedVRAM", typeof(uint)), ("Recommended3DAcceleration", typeof(int)), ("RecommendedHDD", typeof(long)),
            ("AdapterType", platform.Assembly.GetType(platform.Namespace + ".NetworkAdapterType", true)!),
            ("RecommendedPAE", typeof(int)), ("RecommendedDVDStorageController", platform.Assembly.GetType(platform.Namespace + ".StorageControllerType", true)!),
            ("RecommendedDVDStorageBus", platform.Assembly.GetType(platform.Namespace + ".StorageBus", true)!),
            ("RecommendedHDStorageController", platform.Assembly.GetType(platform.Namespace + ".StorageControllerType", true)!),
            ("RecommendedHDStorageBus", platform.Assembly.GetType(platform.Namespace + ".StorageBus", true)!),
            ("RecommendedFirmware", platform.Assembly.GetType(platform.Namespace + ".FirmwareType", true)!),
            ("RecommendedUSBHID", typeof(int)), ("RecommendedHPET", typeof(int)), ("RecommendedUSBTablet", typeof(int)),
            ("RecommendedRTCUseUTC", typeof(int)), ("RecommendedChipset", platform.Assembly.GetType(platform.Namespace + ".ChipsetType", true)!),
            ("RecommendedIommuType", platform.Assembly.GetType(platform.Namespace + ".IommuType", true)!),
            ("RecommendedAudioController", platform.Assembly.GetType(platform.Namespace + ".AudioControllerType", true)!),
            ("RecommendedAudioCodec", platform.Assembly.GetType(platform.Namespace + ".AudioCodecType", true)!),
            ("RecommendedFloppy", typeof(int)), ("RecommendedUSB", typeof(int)), ("RecommendedUSB3", typeof(int)),
            ("RecommendedTFReset", typeof(int)), ("RecommendedX2APIC", typeof(int)), ("RecommendedCPUCount", typeof(uint)),
            ("RecommendedTpmType", platform.Assembly.GetType(platform.Namespace + ".TpmType", true)!),
            ("RecommendedSecureBoot", typeof(int)), ("RecommendedWDDMGraphics", typeof(int)),
            ("GuestAdditionsInstallPackageName", typeof(IntPtr))
        })
            AssertOutParameter(guestOsType, member, outputType);
        if (release == "7.1.8")
            AssertOutParameter(guestOsType, "Recommended2DVideoAcceleration", typeof(int));
        else
            Assert.Null(guestOsType.GetMethod("Recommended2DVideoAcceleration"));

        AssertEnum(platform, "ParavirtProvider", ("None", 0), ("KVM", 5));
        AssertEnum(platform, "FirmwareType", ("BIOS", 1), ("EFIDUAL", 5));
        AssertEnum(platform, "GraphicsControllerType", ("Null", 0), ("QemuRamFB", 4));
        AssertEnum(platform, "NetworkAdapterPromiscModePolicy", ("Deny", 1), ("AllowAll", 3));
        AssertEnum(platform, "UartType", ("U16450", 0), ("U16750", 2));
        AssertEnum(platform, "USBControllerType", ("OHCI", 1), ("XHCI", 3), ("Last", 4));
        AssertEnum(platform, "AudioControllerType", ("AC97", 0), ("VirtioSound", 3));
        AssertEnum(platform, "DeviceType", ("Floppy", 1), ("Graphics3D", 7), ("End", 8));
        AssertEnum(platform, "StorageBus", ("IDE", 1), ("PCIe", 7), ("VirtioSCSI", 8));
        AssertEnum(platform, "StorageControllerType", ("LsiLogic", 1), ("NVMe", 10), ("VirtioSCSI", 11));
        AssertEnum(platform, "ChipsetType", ("PIIX3", 1), ("ARMv8Virtual", 3));
        AssertEnum(platform, "IommuType", ("None", 0), ("Automatic", 1), ("Intel", 3));
        AssertEnum(platform, "TpmType", ("None", 0), ("Host", 3), ("Swtpm", 4));
        var networkAdapter = platform.Assembly.GetType(platform.Namespace + ".NetworkAdapterType", throwOnError: true)!;
        AssertEnumValue(networkAdapter, "NE2000", 8);
        AssertEnumValue(networkAdapter, "ELNK1", 13);
        if (release == "7.2.24")
        {
            AssertEnumValue(networkAdapter, "UsbNet", 14);
            AssertEnumValue(networkAdapter, "I82583V", 15);
        }
        else
        {
            Assert.DoesNotContain("UsbNet", Enum.GetNames(networkAdapter));
            Assert.DoesNotContain("I82583V", Enum.GetNames(networkAdapter));
        }
    }

    [Fact]
    public void PlatformPropertiesSnapshotExposesTheVersionedCapabilityModel()
    {
        Assert.Equal(typeof(VirtualBoxPlatformProperties), typeof(VirtualBoxSystemProperties).GetProperty("Platform")!.PropertyType);
        var type = typeof(VirtualBoxPlatformProperties);
        foreach (var member in new[]
        {
            "SupportedParavirtProviders", "SupportedFirmwareTypes", "SupportedGfxControllerTypes",
            "SupportedNetAdpPromiscModePols", "SupportedNetworkAdapterTypes", "SupportedUartTypes",
            "SupportedUSBControllerTypes", "SupportedAudioControllerTypes", "SupportedBootDevices",
            "SupportedStorageBuses", "SupportedStorageControllerTypes", "SupportedChipsetTypes",
            "SupportedIommuTypes", "SupportedTpmTypes"
        })
            Assert.Equal(typeof(IReadOnlyList<string>), type.GetProperty(member)!.PropertyType);
        Assert.Equal(typeof(bool), type.GetProperty("RawModeSupported")!.PropertyType);
        Assert.Equal(typeof(bool), type.GetProperty("ExclusiveHwVirt")!.PropertyType);
        Assert.Equal(typeof(uint), type.GetProperty("SerialPortCount")!.PropertyType);
        Assert.Equal(typeof(uint), type.GetProperty("ParallelPortCount")!.PropertyType);
        Assert.Equal(typeof(uint), type.GetProperty("MaxBootPosition")!.PropertyType);
        Assert.Equal(typeof(IReadOnlyList<VirtualBoxGuestOSType>), type.GetProperty("SupportedGuestOSTypes")!.PropertyType);
        var guestOsType = typeof(VirtualBoxGuestOSType);
        Assert.Equal(40, guestOsType.GetProperties().Length);
        Assert.Equal(typeof(bool?), guestOsType.GetProperty("Recommended2DVideoAcceleration")!.PropertyType);
        Assert.Equal(typeof(string), guestOsType.GetProperty("Id")!.PropertyType);
        Assert.Equal(typeof(uint), guestOsType.GetProperty("RecommendedRAM")!.PropertyType);
        Assert.Equal(typeof(long), guestOsType.GetProperty("RecommendedHDD")!.PropertyType);
        Assert.Equal(typeof(string), guestOsType.GetProperty("GuestAdditionsInstallPackageName")!.PropertyType);
    }

    private static void AssertEnum(Type contract, string enumName, params (string Name, int Value)[] values)
    {
        var enumType = contract.Assembly.GetType(contract.Namespace + "." + enumName, throwOnError: true)!;
        foreach (var value in values)
            AssertEnumValue(enumType, value.Name, value.Value);
    }

    private static (Type Host, Type SystemProperties) GetContracts(string release) => release switch
    {
        "6.1.4" => (typeof(VirtualBox.Interop.V6_1_4.IHost), typeof(VirtualBox.Interop.V6_1_4.ISystemProperties)),
        "7.0.6" => (typeof(VirtualBox.Interop.V7_0_6.IHost), typeof(VirtualBox.Interop.V7_0_6.ISystemProperties)),
        "7.1.8" => (typeof(VirtualBox.Interop.V7_1_8.IHost), typeof(VirtualBox.Interop.V7_1_8.ISystemProperties)),
        "7.2.24" => (typeof(VirtualBox.Interop.V7_2_24.IHost), typeof(VirtualBox.Interop.V7_2_24.ISystemProperties)),
        _ => throw new ArgumentOutOfRangeException(nameof(release), release, "Unknown test release.")
    };

    private static void AssertQueryMethod(Type contract, string methodName, params Type[] inputParameterTypes) =>
        AssertQueryMethodWithOutput(contract, methodName, typeof(uint), inputParameterTypes);

    private static void AssertQueryMethodWithOutput(Type contract, string methodName, Type outputParameterType, params Type[] inputParameterTypes)
    {
        var method = contract.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public);
        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
        var parameters = method.GetParameters();
        Assert.Equal(inputParameterTypes.Length + 1, parameters.Length);
        for (var index = 0; index < inputParameterTypes.Length; index++)
            Assert.Equal(inputParameterTypes[index], parameters[index].ParameterType);
        Assert.True(parameters[^1].IsOut);
        Assert.Equal(outputParameterType, parameters[^1].ParameterType.GetElementType());
    }

    private static void AssertOutParameter(Type contract, string methodName, Type parameterType)
    {
        var method = contract.GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.Public,
            binder: null,
            types: new[] { parameterType.MakeByRefType() },
            modifiers: null);

        Assert.NotNull(method);
        Assert.Equal(typeof(int), method!.ReturnType);
        var parameter = Assert.Single(method.GetParameters());
        Assert.True(parameter.IsOut);
        Assert.Equal(parameterType.MakeByRefType(), parameter.ParameterType);
    }
}
