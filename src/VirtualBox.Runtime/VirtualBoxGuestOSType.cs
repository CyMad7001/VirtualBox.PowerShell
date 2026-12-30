using System;

namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of a VirtualBox guest operating-system type profile.</summary>
public sealed class VirtualBoxGuestOSType
{
    internal VirtualBoxGuestOSType(
        string familyId,
        string familyDescription,
        string id,
        string subtype,
        string description,
        bool is64Bit,
        string platformArchitecture,
        bool recommendedIOAPIC,
        bool recommendedVirtEx,
        uint recommendedRAM,
        string recommendedGraphicsController,
        uint recommendedVRAM,
        bool? recommended2DVideoAcceleration,
        bool recommended3DAcceleration,
        long recommendedHDD,
        string adapterType,
        bool recommendedPAE,
        string recommendedDVDStorageController,
        string recommendedDVDStorageBus,
        string recommendedHDStorageController,
        string recommendedHDStorageBus,
        string recommendedFirmware,
        bool recommendedUSBHID,
        bool recommendedHPET,
        bool recommendedUSBTablet,
        bool recommendedRTCUseUTC,
        string recommendedChipset,
        string recommendedIommuType,
        string recommendedAudioController,
        string recommendedAudioCodec,
        bool recommendedFloppy,
        bool recommendedUSB,
        bool recommendedUSB3,
        bool recommendedTFReset,
        bool recommendedX2APIC,
        uint recommendedCPUCount,
        string recommendedTpmType,
        bool recommendedSecureBoot,
        bool recommendedWDDMGraphics,
        string guestAdditionsInstallPackageName
    )
    {
        FamilyId = familyId;
        FamilyDescription = familyDescription;
        Id = id;
        Subtype = subtype;
        Description = description;
        Is64Bit = is64Bit;
        PlatformArchitecture = platformArchitecture;
        RecommendedIOAPIC = recommendedIOAPIC;
        RecommendedVirtEx = recommendedVirtEx;
        RecommendedRAM = recommendedRAM;
        RecommendedGraphicsController = recommendedGraphicsController;
        RecommendedVRAM = recommendedVRAM;
        Recommended2DVideoAcceleration = recommended2DVideoAcceleration;
        Recommended3DAcceleration = recommended3DAcceleration;
        RecommendedHDD = recommendedHDD;
        AdapterType = adapterType;
        RecommendedPAE = recommendedPAE;
        RecommendedDVDStorageController = recommendedDVDStorageController;
        RecommendedDVDStorageBus = recommendedDVDStorageBus;
        RecommendedHDStorageController = recommendedHDStorageController;
        RecommendedHDStorageBus = recommendedHDStorageBus;
        RecommendedFirmware = recommendedFirmware;
        RecommendedUSBHID = recommendedUSBHID;
        RecommendedHPET = recommendedHPET;
        RecommendedUSBTablet = recommendedUSBTablet;
        RecommendedRTCUseUTC = recommendedRTCUseUTC;
        RecommendedChipset = recommendedChipset;
        RecommendedIommuType = recommendedIommuType;
        RecommendedAudioController = recommendedAudioController;
        RecommendedAudioCodec = recommendedAudioCodec;
        RecommendedFloppy = recommendedFloppy;
        RecommendedUSB = recommendedUSB;
        RecommendedUSB3 = recommendedUSB3;
        RecommendedTFReset = recommendedTFReset;
        RecommendedX2APIC = recommendedX2APIC;
        RecommendedCPUCount = recommendedCPUCount;
        RecommendedTpmType = recommendedTpmType;
        RecommendedSecureBoot = recommendedSecureBoot;
        RecommendedWDDMGraphics = recommendedWDDMGraphics;
        GuestAdditionsInstallPackageName = guestAdditionsInstallPackageName;
    }

    /// <summary>FamilyId recommendation or metadata from IGuestOSType.</summary>
    public string FamilyId { get; }
    /// <summary>FamilyDescription recommendation or metadata from IGuestOSType.</summary>
    public string FamilyDescription { get; }
    /// <summary>Id recommendation or metadata from IGuestOSType.</summary>
    public string Id { get; }
    /// <summary>Subtype recommendation or metadata from IGuestOSType.</summary>
    public string Subtype { get; }
    /// <summary>Description recommendation or metadata from IGuestOSType.</summary>
    public string Description { get; }
    /// <summary>Is64Bit recommendation or metadata from IGuestOSType.</summary>
    public bool Is64Bit { get; }
    /// <summary>PlatformArchitecture recommendation or metadata from IGuestOSType.</summary>
    public string PlatformArchitecture { get; }
    /// <summary>RecommendedIOAPIC recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedIOAPIC { get; }
    /// <summary>RecommendedVirtEx recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedVirtEx { get; }
    /// <summary>RecommendedRAM recommendation or metadata from IGuestOSType.</summary>
    public uint RecommendedRAM { get; }
    /// <summary>RecommendedGraphicsController recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedGraphicsController { get; }
    /// <summary>RecommendedVRAM recommendation or metadata from IGuestOSType.</summary>
    public uint RecommendedVRAM { get; }
    /// <summary>Recommended2DVideoAcceleration recommendation or metadata from IGuestOSType.</summary>
    public bool? Recommended2DVideoAcceleration { get; }
    /// <summary>Recommended3DAcceleration recommendation or metadata from IGuestOSType.</summary>
    public bool Recommended3DAcceleration { get; }
    /// <summary>RecommendedHDD recommendation or metadata from IGuestOSType.</summary>
    public long RecommendedHDD { get; }
    /// <summary>AdapterType recommendation or metadata from IGuestOSType.</summary>
    public string AdapterType { get; }
    /// <summary>RecommendedPAE recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedPAE { get; }
    /// <summary>RecommendedDVDStorageController recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedDVDStorageController { get; }
    /// <summary>RecommendedDVDStorageBus recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedDVDStorageBus { get; }
    /// <summary>RecommendedHDStorageController recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedHDStorageController { get; }
    /// <summary>RecommendedHDStorageBus recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedHDStorageBus { get; }
    /// <summary>RecommendedFirmware recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedFirmware { get; }
    /// <summary>RecommendedUSBHID recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedUSBHID { get; }
    /// <summary>RecommendedHPET recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedHPET { get; }
    /// <summary>RecommendedUSBTablet recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedUSBTablet { get; }
    /// <summary>RecommendedRTCUseUTC recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedRTCUseUTC { get; }
    /// <summary>RecommendedChipset recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedChipset { get; }
    /// <summary>RecommendedIommuType recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedIommuType { get; }
    /// <summary>RecommendedAudioController recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedAudioController { get; }
    /// <summary>RecommendedAudioCodec recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedAudioCodec { get; }
    /// <summary>RecommendedFloppy recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedFloppy { get; }
    /// <summary>RecommendedUSB recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedUSB { get; }
    /// <summary>RecommendedUSB3 recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedUSB3 { get; }
    /// <summary>RecommendedTFReset recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedTFReset { get; }
    /// <summary>RecommendedX2APIC recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedX2APIC { get; }
    /// <summary>RecommendedCPUCount recommendation or metadata from IGuestOSType.</summary>
    public uint RecommendedCPUCount { get; }
    /// <summary>RecommendedTpmType recommendation or metadata from IGuestOSType.</summary>
    public string RecommendedTpmType { get; }
    /// <summary>RecommendedSecureBoot recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedSecureBoot { get; }
    /// <summary>RecommendedWDDMGraphics recommendation or metadata from IGuestOSType.</summary>
    public bool RecommendedWDDMGraphics { get; }
    /// <summary>GuestAdditionsInstallPackageName recommendation or metadata from IGuestOSType.</summary>
    public string GuestAdditionsInstallPackageName { get; }
}
