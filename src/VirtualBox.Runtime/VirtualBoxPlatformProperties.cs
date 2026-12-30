using System;
using System.Collections.Generic;

namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of the VirtualBox 7.1+ IPlatformProperties interface.</summary>
public sealed class VirtualBoxPlatformProperties
{
    internal VirtualBoxPlatformProperties(
        bool rawModeSupported,
        bool exclusiveHwVirt,
        uint serialPortCount,
        uint parallelPortCount,
        uint maxBootPosition,
        IReadOnlyList<string> supportedParavirtProviders,
        IReadOnlyList<string> supportedFirmwareTypes,
        IReadOnlyList<string> supportedGfxControllerTypes,
        IReadOnlyList<string> supportedNetAdpPromiscModePols,
        IReadOnlyList<string> supportedNetworkAdapterTypes,
        IReadOnlyList<string> supportedUartTypes,
        IReadOnlyList<string> supportedUsbControllerTypes,
        IReadOnlyList<string> supportedAudioControllerTypes,
        IReadOnlyList<string> supportedBootDevices,
        IReadOnlyList<string> supportedStorageBuses,
        IReadOnlyList<string> supportedStorageControllerTypes,
        IReadOnlyList<string> supportedChipsetTypes,
        IReadOnlyList<string> supportedIommuTypes,
        IReadOnlyList<string> supportedTpmTypes, IReadOnlyList<VirtualBoxGuestOSType> supportedGuestOSTypes)
    {
        RawModeSupported = rawModeSupported;
        ExclusiveHwVirt = exclusiveHwVirt;
        SerialPortCount = serialPortCount;
        ParallelPortCount = parallelPortCount;
        MaxBootPosition = maxBootPosition;
        SupportedParavirtProviders = supportedParavirtProviders ?? throw new ArgumentNullException(nameof(supportedParavirtProviders));
        SupportedFirmwareTypes = supportedFirmwareTypes ?? throw new ArgumentNullException(nameof(supportedFirmwareTypes));
        SupportedGfxControllerTypes = supportedGfxControllerTypes ?? throw new ArgumentNullException(nameof(supportedGfxControllerTypes));
        SupportedNetAdpPromiscModePols = supportedNetAdpPromiscModePols ?? throw new ArgumentNullException(nameof(supportedNetAdpPromiscModePols));
        SupportedNetworkAdapterTypes = supportedNetworkAdapterTypes ?? throw new ArgumentNullException(nameof(supportedNetworkAdapterTypes));
        SupportedUartTypes = supportedUartTypes ?? throw new ArgumentNullException(nameof(supportedUartTypes));
        SupportedUSBControllerTypes = supportedUsbControllerTypes ?? throw new ArgumentNullException(nameof(supportedUsbControllerTypes));
        SupportedAudioControllerTypes = supportedAudioControllerTypes ?? throw new ArgumentNullException(nameof(supportedAudioControllerTypes));
        SupportedBootDevices = supportedBootDevices ?? throw new ArgumentNullException(nameof(supportedBootDevices));
        SupportedStorageBuses = supportedStorageBuses ?? throw new ArgumentNullException(nameof(supportedStorageBuses));
        SupportedStorageControllerTypes = supportedStorageControllerTypes ?? throw new ArgumentNullException(nameof(supportedStorageControllerTypes));
        SupportedChipsetTypes = supportedChipsetTypes ?? throw new ArgumentNullException(nameof(supportedChipsetTypes));
        SupportedIommuTypes = supportedIommuTypes ?? throw new ArgumentNullException(nameof(supportedIommuTypes));
        SupportedTpmTypes = supportedTpmTypes ?? throw new ArgumentNullException(nameof(supportedTpmTypes));
        SupportedGuestOSTypes = supportedGuestOSTypes ?? throw new ArgumentNullException(nameof(supportedGuestOSTypes));
    }

    /// <summary>Whether the platform supports raw-mode execution.</summary>
    public bool RawModeSupported { get; }
    /// <summary>Whether exclusive hardware virtualization is supported.</summary>
    public bool ExclusiveHwVirt { get; }
    /// <summary>Number of serial ports supported by the platform.</summary>
    public uint SerialPortCount { get; }
    /// <summary>Number of parallel ports supported by the platform.</summary>
    public uint ParallelPortCount { get; }
    /// <summary>Maximum boot-device position supported by the platform.</summary>
    public uint MaxBootPosition { get; }
    /// <summary>Supported paravirtualization providers.</summary>
    public IReadOnlyList<string> SupportedParavirtProviders { get; }
    /// <summary>Supported firmware types.</summary>
    public IReadOnlyList<string> SupportedFirmwareTypes { get; }
    /// <summary>Supported graphics controller types.</summary>
    public IReadOnlyList<string> SupportedGfxControllerTypes { get; }
    /// <summary>Supported network-adapter promiscuous-mode policies.</summary>
    public IReadOnlyList<string> SupportedNetAdpPromiscModePols { get; }
    /// <summary>Supported virtual network adapter types.</summary>
    public IReadOnlyList<string> SupportedNetworkAdapterTypes { get; }
    /// <summary>Supported UART types.</summary>
    public IReadOnlyList<string> SupportedUartTypes { get; }
    /// <summary>Supported USB controller types.</summary>
    public IReadOnlyList<string> SupportedUSBControllerTypes { get; }
    /// <summary>Supported audio controller types.</summary>
    public IReadOnlyList<string> SupportedAudioControllerTypes { get; }
    /// <summary>Supported boot-device types.</summary>
    public IReadOnlyList<string> SupportedBootDevices { get; }
    /// <summary>Supported storage buses.</summary>
    public IReadOnlyList<string> SupportedStorageBuses { get; }
    /// <summary>Supported storage controller types.</summary>
    public IReadOnlyList<string> SupportedStorageControllerTypes { get; }
    /// <summary>Supported chipset types.</summary>
    public IReadOnlyList<string> SupportedChipsetTypes { get; }
    /// <summary>Supported IOMMU types.</summary>
    public IReadOnlyList<string> SupportedIommuTypes { get; }
    /// <summary>Supported TPM types.</summary>
    public IReadOnlyList<string> SupportedTpmTypes { get; }
    /// <summary>Guest operating-system profiles supported by the VirtualBox installation.</summary>
    public IReadOnlyList<VirtualBoxGuestOSType> SupportedGuestOSTypes { get; }
}
