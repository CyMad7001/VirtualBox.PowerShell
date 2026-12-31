using System;
using System.Collections.Generic;

namespace VirtualBox.Runtime;

/// <summary>A release-neutral snapshot of VirtualBox system limits and default settings.</summary>
public sealed class VirtualBoxSystemProperties
{
    internal VirtualBoxSystemProperties(uint minGuestRam, uint maxGuestRam, uint minGuestVram, uint maxGuestVram,
        long infoVDSize, long? freeDiskSpaceWarning, uint? freeDiskSpacePercentWarning, long? freeDiskSpaceError,
        uint? freeDiskSpacePercentError, uint logHistoryCount, uint minGuestCpuCount, uint maxGuestCpuCount,
        uint maxGuestMonitors, string defaultMachineFolder, string defaultHardDiskFormat, string loggingLevel,
        string vrdeAuthLibrary, string webServiceAuthLibrary, string defaultVrdeExtPack,
        string autostartDatabasePath, string defaultAdditionsIso, string defaultFrontend, string proxyUrl,
        string defaultAudioDriver, string proxyMode, string? defaultCryptoExtPack, string? languageId,
        IReadOnlyList<string> supportedClipboardModes, IReadOnlyList<string> supportedDnDModes, IReadOnlyList<string>? supportedPlatformArchitectures, IReadOnlyList<string> supportedPointingHIDTypes, IReadOnlyList<string> supportedKeyboardHIDTypes, IReadOnlyList<string> supportedVFSTypes, IReadOnlyList<string> supportedImportOptions, IReadOnlyList<string> supportedExportOptions, IReadOnlyList<string> supportedRecordingAudioCodecs, IReadOnlyList<string> supportedRecordingVideoCodecs, IReadOnlyList<string>? supportedRecordingFeatures, IReadOnlyList<string>? supportedGraphicsFeatures, IReadOnlyList<string>? supportedParavirtProviders, IReadOnlyList<string>? supportedNetworkAdapterTypes, IReadOnlyList<string> supportedNetworkAttachmentTypes, VirtualBoxPlatformProperties? platform, VirtualBoxSystemPropertiesLegacySnapshot? legacy, VirtualBoxSystemPropertiesAdditionalLists? additionalLists)
    {
        MinGuestRAM = minGuestRam;
        MaxGuestRAM = maxGuestRam;
        MinGuestVRAM = minGuestVram;
        MaxGuestVRAM = maxGuestVram;
        InfoVDSize = infoVDSize;
        FreeDiskSpaceWarning = freeDiskSpaceWarning;
        FreeDiskSpacePercentWarning = freeDiskSpacePercentWarning;
        FreeDiskSpaceError = freeDiskSpaceError;
        FreeDiskSpacePercentError = freeDiskSpacePercentError;
        LogHistoryCount = logHistoryCount;
        MinGuestCPUCount = minGuestCpuCount;
        MaxGuestCPUCount = maxGuestCpuCount;
        MaxGuestMonitors = maxGuestMonitors;
        DefaultMachineFolder = defaultMachineFolder;
        DefaultHardDiskFormat = defaultHardDiskFormat;
        LoggingLevel = loggingLevel;
        VRDEAuthLibrary = vrdeAuthLibrary;
        WebServiceAuthLibrary = webServiceAuthLibrary;
        DefaultVRDEExtPack = defaultVrdeExtPack;
        AutostartDatabasePath = autostartDatabasePath;
        DefaultAdditionsISO = defaultAdditionsIso;
        DefaultFrontend = defaultFrontend;
        ProxyURL = proxyUrl;
        DefaultAudioDriver = defaultAudioDriver;
        ProxyMode = proxyMode;
        DefaultCryptoExtPack = defaultCryptoExtPack;
        LanguageId = languageId;
        SupportedClipboardModes = supportedClipboardModes ?? throw new ArgumentNullException(nameof(supportedClipboardModes));
        SupportedDnDModes = supportedDnDModes ?? throw new ArgumentNullException(nameof(supportedDnDModes));
        SupportedPlatformArchitectures = supportedPlatformArchitectures;
        SupportedPointingHIDTypes = supportedPointingHIDTypes ?? throw new ArgumentNullException(nameof(supportedPointingHIDTypes));
        SupportedKeyboardHIDTypes = supportedKeyboardHIDTypes ?? throw new ArgumentNullException(nameof(supportedKeyboardHIDTypes));
        SupportedVFSTypes = supportedVFSTypes ?? throw new ArgumentNullException(nameof(supportedVFSTypes));
        SupportedImportOptions = supportedImportOptions ?? throw new ArgumentNullException(nameof(supportedImportOptions));
        SupportedExportOptions = supportedExportOptions ?? throw new ArgumentNullException(nameof(supportedExportOptions));
        SupportedRecordingAudioCodecs = supportedRecordingAudioCodecs ?? throw new ArgumentNullException(nameof(supportedRecordingAudioCodecs));
        SupportedRecordingVideoCodecs = supportedRecordingVideoCodecs ?? throw new ArgumentNullException(nameof(supportedRecordingVideoCodecs));
        SupportedRecordingFeatures = supportedRecordingFeatures;
        SupportedGraphicsFeatures = supportedGraphicsFeatures;
        SupportedParavirtProviders = supportedParavirtProviders;
        SupportedNetworkAdapterTypes = supportedNetworkAdapterTypes;
        SupportedNetworkAttachmentTypes = supportedNetworkAttachmentTypes ?? throw new ArgumentNullException(nameof(supportedNetworkAttachmentTypes));
        Platform = platform;
        RawModeSupported = legacy?.RawModeSupported;
        ExclusiveHwVirt = legacy?.ExclusiveHwVirt;
        SerialPortCount = legacy?.SerialPortCount;
        ParallelPortCount = legacy?.ParallelPortCount;
        MaxBootPosition = legacy?.MaxBootPosition;
        SupportedFirmwareTypes = legacy?.SupportedFirmwareTypes;
        SupportedUartTypes = legacy?.SupportedUartTypes;
        SupportedUSBControllerTypes = legacy?.SupportedUSBControllerTypes;
        SupportedAudioControllerTypes = legacy?.SupportedAudioControllerTypes;
        SupportedStorageBuses = legacy?.SupportedStorageBuses;
        SupportedStorageControllerTypes = legacy?.SupportedStorageControllerTypes;
        SupportedChipsetTypes = legacy?.SupportedChipsetTypes;
        SupportedIommuTypes = legacy?.SupportedIommuTypes;
        SupportedTpmTypes = legacy?.SupportedTpmTypes;
        ScreenShotFormats = additionalLists?.ScreenShotFormats;
        SupportedRecordingVideoScalingModes = additionalLists?.SupportedRecordingVideoScalingModes;
        SupportedRecordingVideoRateControlModes = additionalLists?.SupportedRecordingVideoRateControlModes;
        SupportedRecordingAudioRateControlModes = additionalLists?.SupportedRecordingAudioRateControlModes;
        SupportedGraphicsControllerTypes = additionalLists?.SupportedGraphicsControllerTypes;
        SupportedCloneOptions = additionalLists?.SupportedCloneOptions;
        SupportedAutostopTypes = additionalLists?.SupportedAutostopTypes;
        SupportedVMProcPriorities = additionalLists?.SupportedVMProcPriorities;
        SupportedPortModes = additionalLists?.SupportedPortModes;
        SupportedAudioDriverTypes = additionalLists?.SupportedAudioDriverTypes;
        MediumFormats = additionalLists?.MediumFormats;
    }

    /// <summary>Minimum guest memory in megabytes.</summary>
    public uint MinGuestRAM { get; }
    /// <summary>Maximum guest memory in megabytes.</summary>
    public uint MaxGuestRAM { get; }
    /// <summary>Minimum guest video memory in megabytes.</summary>
    public uint MinGuestVRAM { get; }
    /// <summary>Maximum guest video memory in megabytes.</summary>
    public uint MaxGuestVRAM { get; }
    /// <summary>Virtual disk information size reported by VirtualBox.</summary>
    public long InfoVDSize { get; }
    /// <summary>Free disk-space warning threshold reported by VirtualBox, or null when the runtime returns E_NOTIMPL.</summary>
    public long? FreeDiskSpaceWarning { get; }
    /// <summary>Free disk-space warning percentage, or null when the runtime returns E_NOTIMPL.</summary>
    public uint? FreeDiskSpacePercentWarning { get; }
    /// <summary>Free disk-space error threshold reported by VirtualBox, or null when the runtime returns E_NOTIMPL.</summary>
    public long? FreeDiskSpaceError { get; }
    /// <summary>Free disk-space error percentage, or null when the runtime returns E_NOTIMPL.</summary>
    public uint? FreeDiskSpacePercentError { get; }
    public uint LogHistoryCount { get; }
    public uint MinGuestCPUCount { get; }
    public uint MaxGuestCPUCount { get; }
    public uint MaxGuestMonitors { get; }
    public string DefaultMachineFolder { get; }
    public string DefaultHardDiskFormat { get; }
    public string LoggingLevel { get; }
    public string VRDEAuthLibrary { get; }
    public string WebServiceAuthLibrary { get; }
    public string DefaultVRDEExtPack { get; }
    public string AutostartDatabasePath { get; }
    public string DefaultAdditionsISO { get; }
    public string DefaultFrontend { get; }
    public string ProxyURL { get; }
    /// <summary>Default audio backend selected by the VirtualBox installation. The raw release enum name is preserved.</summary>
    public string DefaultAudioDriver { get; }
    /// <summary>Current proxy mode (System, NoProxy or Manual).</summary>
    public string ProxyMode { get; }
    /// <summary>Default cryptographic extension pack, or null when the release does not expose this property.</summary>
    public string? DefaultCryptoExtPack { get; }
    /// <summary>Default language identifier, or null when the release does not expose this property.</summary>
    public string? LanguageId { get; }
    /// <summary>Clipboard modes supported by the current VirtualBox installation, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedClipboardModes { get; }
    /// <summary>Drag-and-drop modes supported by the current VirtualBox installation, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedDnDModes { get; }
    /// <summary>Host platform architectures supported for VM creation on VirtualBox 7.1+, or null when the release does not expose this property.</summary>
    public IReadOnlyList<string>? SupportedPlatformArchitectures { get; }
    /// <summary>Pointing-device HID types supported by the installation, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedPointingHIDTypes { get; }
    /// <summary>Keyboard HID types supported by the installation, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedKeyboardHIDTypes { get; }
    /// <summary>Virtual filesystem types supported by the installation, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedVFSTypes { get; }
    /// <summary>Import options supported by the installation, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedImportOptions { get; }
    /// <summary>Export options supported by the installation, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedExportOptions { get; }
    /// <summary>Recording audio codecs supported by the installation, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedRecordingAudioCodecs { get; }
    /// <summary>Recording video codecs supported by the installation, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedRecordingVideoCodecs { get; }
    /// <summary>Recording features supported from VirtualBox 7.0+, or null when the release does not expose this property.</summary>
    public IReadOnlyList<string>? SupportedRecordingFeatures { get; }
    /// <summary>Graphics features supported from VirtualBox 7.1+, or null when the release does not expose this property.</summary>
    public IReadOnlyList<string>? SupportedGraphicsFeatures { get; }
    /// <summary>Supported paravirtualization providers, using raw release enum names.</summary>
    public IReadOnlyList<string>? SupportedParavirtProviders { get; }
    /// <summary>Supported virtual network adapter types, using raw release enum names.</summary>
    public IReadOnlyList<string>? SupportedNetworkAdapterTypes { get; }
    /// <summary>Supported network attachment types, using raw release enum names.</summary>
    public IReadOnlyList<string> SupportedNetworkAttachmentTypes { get; }
    /// <summary>Platform-specific capabilities exposed by IPlatformProperties on VirtualBox 7.1+, or null on earlier releases.</summary>
    public VirtualBoxPlatformProperties? Platform { get; }
    /// <summary>Legacy system-level raw-mode capability, or null when moved to IPlatformProperties.</summary>
    public bool? RawModeSupported { get; }
    /// <summary>Legacy system-level exclusive hardware-virtualization capability.</summary>
    public bool? ExclusiveHwVirt { get; }
    /// <summary>Legacy system-level serial port count.</summary>
    public uint? SerialPortCount { get; }
    /// <summary>Legacy system-level parallel port count.</summary>
    public uint? ParallelPortCount { get; }
    /// <summary>Legacy system-level maximum boot position.</summary>
    public uint? MaxBootPosition { get; }
    /// <summary>Legacy system-level supported firmware types.</summary>
    public IReadOnlyList<string>? SupportedFirmwareTypes { get; }
    /// <summary>Legacy system-level supported UART types.</summary>
    public IReadOnlyList<string>? SupportedUartTypes { get; }
    /// <summary>Legacy system-level supported USB controller types.</summary>
    public IReadOnlyList<string>? SupportedUSBControllerTypes { get; }
    /// <summary>Legacy system-level supported audio controller types.</summary>
    public IReadOnlyList<string>? SupportedAudioControllerTypes { get; }
    /// <summary>Legacy system-level supported storage buses.</summary>
    public IReadOnlyList<string>? SupportedStorageBuses { get; }
    /// <summary>Legacy system-level supported storage controller types.</summary>
    public IReadOnlyList<string>? SupportedStorageControllerTypes { get; }
    /// <summary>Legacy system-level supported chipset types.</summary>
    public IReadOnlyList<string>? SupportedChipsetTypes { get; }
    /// <summary>Legacy system-level supported IOMMU types, absent in 6.1.4.</summary>
    public IReadOnlyList<string>? SupportedIommuTypes { get; }
    /// <summary>Legacy system-level supported TPM types, absent in 6.1.4.</summary>
    public IReadOnlyList<string>? SupportedTpmTypes { get; }
    /// <summary>Supported screenshot bitmap formats.</summary>
    public IReadOnlyList<string>? ScreenShotFormats { get; }
    /// <summary>Supported recording video-scaling modes (the 6.1 API names this list VSMethods).</summary>
    public IReadOnlyList<string>? SupportedRecordingVideoScalingModes { get; }
    /// <summary>Supported recording video rate-control modes.</summary>
    public IReadOnlyList<string>? SupportedRecordingVideoRateControlModes { get; }
    /// <summary>Supported recording audio rate-control modes, absent in 6.1.4.</summary>
    public IReadOnlyList<string>? SupportedRecordingAudioRateControlModes { get; }
    /// <summary>Legacy system-level graphics-controller types, moved to Platform in 7.1+.</summary>
    public IReadOnlyList<string>? SupportedGraphicsControllerTypes { get; }
    /// <summary>Supported VM clone options.</summary>
    public IReadOnlyList<string>? SupportedCloneOptions { get; }
    /// <summary>Supported VM autostop types.</summary>
    public IReadOnlyList<string>? SupportedAutostopTypes { get; }
    /// <summary>Supported VM process priorities.</summary>
    public IReadOnlyList<string>? SupportedVMProcPriorities { get; }
    /// <summary>Supported serial/parallel port modes.</summary>
    public IReadOnlyList<string>? SupportedPortModes { get; }
    /// <summary>Supported audio driver types.</summary>
    public IReadOnlyList<string>? SupportedAudioDriverTypes { get; }
    /// <summary>Disk image formats supported by the installation, with immutable capability-name snapshots.</summary>
    public IReadOnlyList<VirtualBoxMediumFormat>? MediumFormats { get; }
}

/// <summary>Copied capabilities that are exposed directly by ISystemProperties in VirtualBox 6.1/7.0.</summary>
internal sealed class VirtualBoxSystemPropertiesLegacySnapshot
{
    internal VirtualBoxSystemPropertiesLegacySnapshot(
        bool rawModeSupported,
        bool exclusiveHwVirt,
        uint serialPortCount,
        uint parallelPortCount,
        uint maxBootPosition,
        IReadOnlyList<string> supportedFirmwareTypes,
        IReadOnlyList<string> supportedUartTypes,
        IReadOnlyList<string> supportedUsbControllerTypes,
        IReadOnlyList<string> supportedAudioControllerTypes,
        IReadOnlyList<string> supportedStorageBuses,
        IReadOnlyList<string> supportedStorageControllerTypes,
        IReadOnlyList<string> supportedChipsetTypes,
        IReadOnlyList<string>? supportedIommuTypes,
        IReadOnlyList<string>? supportedTpmTypes)
    {
        RawModeSupported = rawModeSupported;
        ExclusiveHwVirt = exclusiveHwVirt;
        SerialPortCount = serialPortCount;
        ParallelPortCount = parallelPortCount;
        MaxBootPosition = maxBootPosition;
        SupportedFirmwareTypes = supportedFirmwareTypes ?? throw new ArgumentNullException(nameof(supportedFirmwareTypes));
        SupportedUartTypes = supportedUartTypes ?? throw new ArgumentNullException(nameof(supportedUartTypes));
        SupportedUSBControllerTypes = supportedUsbControllerTypes ?? throw new ArgumentNullException(nameof(supportedUsbControllerTypes));
        SupportedAudioControllerTypes = supportedAudioControllerTypes ?? throw new ArgumentNullException(nameof(supportedAudioControllerTypes));
        SupportedStorageBuses = supportedStorageBuses ?? throw new ArgumentNullException(nameof(supportedStorageBuses));
        SupportedStorageControllerTypes = supportedStorageControllerTypes ?? throw new ArgumentNullException(nameof(supportedStorageControllerTypes));
        SupportedChipsetTypes = supportedChipsetTypes ?? throw new ArgumentNullException(nameof(supportedChipsetTypes));
        SupportedIommuTypes = supportedIommuTypes;
        SupportedTpmTypes = supportedTpmTypes;
    }

    internal bool RawModeSupported { get; }
    internal bool ExclusiveHwVirt { get; }
    internal uint SerialPortCount { get; }
    internal uint ParallelPortCount { get; }
    internal uint MaxBootPosition { get; }
    internal IReadOnlyList<string> SupportedFirmwareTypes { get; }
    internal IReadOnlyList<string> SupportedUartTypes { get; }
    internal IReadOnlyList<string> SupportedUSBControllerTypes { get; }
    internal IReadOnlyList<string> SupportedAudioControllerTypes { get; }
    internal IReadOnlyList<string> SupportedStorageBuses { get; }
    internal IReadOnlyList<string> SupportedStorageControllerTypes { get; }
    internal IReadOnlyList<string> SupportedChipsetTypes { get; }
    internal IReadOnlyList<string>? SupportedIommuTypes { get; }
    internal IReadOnlyList<string>? SupportedTpmTypes { get; }
}

/// <summary>Additional lists exposed by ISystemProperties across the supported releases.</summary>
internal sealed class VirtualBoxSystemPropertiesAdditionalLists
{
    internal VirtualBoxSystemPropertiesAdditionalLists(
        IReadOnlyList<string> screenShotFormats,
        IReadOnlyList<string> supportedRecordingVideoScalingModes,
        IReadOnlyList<string> supportedRecordingVideoRateControlModes,
        IReadOnlyList<string>? supportedRecordingAudioRateControlModes,
        IReadOnlyList<string>? supportedGraphicsControllerTypes,
        IReadOnlyList<string> supportedCloneOptions,
        IReadOnlyList<string> supportedAutostopTypes,
        IReadOnlyList<string> supportedVMProcPriorities,
        IReadOnlyList<string> supportedPortModes,
        IReadOnlyList<string> supportedAudioDriverTypes,
        IReadOnlyList<VirtualBoxMediumFormat> mediumFormats)
    {
        ScreenShotFormats = screenShotFormats ?? throw new ArgumentNullException(nameof(screenShotFormats));
        SupportedRecordingVideoScalingModes = supportedRecordingVideoScalingModes ?? throw new ArgumentNullException(nameof(supportedRecordingVideoScalingModes));
        SupportedRecordingVideoRateControlModes = supportedRecordingVideoRateControlModes ?? throw new ArgumentNullException(nameof(supportedRecordingVideoRateControlModes));
        SupportedRecordingAudioRateControlModes = supportedRecordingAudioRateControlModes;
        SupportedGraphicsControllerTypes = supportedGraphicsControllerTypes;
        SupportedCloneOptions = supportedCloneOptions ?? throw new ArgumentNullException(nameof(supportedCloneOptions));
        SupportedAutostopTypes = supportedAutostopTypes ?? throw new ArgumentNullException(nameof(supportedAutostopTypes));
        SupportedVMProcPriorities = supportedVMProcPriorities ?? throw new ArgumentNullException(nameof(supportedVMProcPriorities));
        SupportedPortModes = supportedPortModes ?? throw new ArgumentNullException(nameof(supportedPortModes));
        SupportedAudioDriverTypes = supportedAudioDriverTypes ?? throw new ArgumentNullException(nameof(supportedAudioDriverTypes));
        MediumFormats = mediumFormats ?? throw new ArgumentNullException(nameof(mediumFormats));
    }

    internal IReadOnlyList<string> ScreenShotFormats { get; }
    internal IReadOnlyList<string> SupportedRecordingVideoScalingModes { get; }
    internal IReadOnlyList<string> SupportedRecordingVideoRateControlModes { get; }
    internal IReadOnlyList<string>? SupportedRecordingAudioRateControlModes { get; }
    internal IReadOnlyList<string>? SupportedGraphicsControllerTypes { get; }
    internal IReadOnlyList<string> SupportedCloneOptions { get; }
    internal IReadOnlyList<string> SupportedAutostopTypes { get; }
    internal IReadOnlyList<string> SupportedVMProcPriorities { get; }
    internal IReadOnlyList<string> SupportedPortModes { get; }
    internal IReadOnlyList<string> SupportedAudioDriverTypes { get; }
    internal IReadOnlyList<VirtualBoxMediumFormat> MediumFormats { get; }
}
