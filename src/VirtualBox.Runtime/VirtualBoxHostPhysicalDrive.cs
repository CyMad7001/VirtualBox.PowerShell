using System.Collections.Generic;

namespace VirtualBox.Runtime;

/// <summary>Identifies the partition-table format of a physical host drive.</summary>
public enum VirtualBoxHostDrivePartitioningType
{
    /// <summary>VirtualBox partition type MBR (value 0).</summary>
    MBR = 0,
    /// <summary>VirtualBox partition type GPT (value 1).</summary>
    GPT = 1
}

/// <summary>Identifies a partition type from the VirtualBox Main API partition-type table.</summary>
/// <remarks>Numeric values match the upstream XIDL and are preserved for unknown future values.</remarks>
public enum VirtualBoxHostDrivePartitionType
{
    /// <summary>VirtualBox partition type Empty (value 0).</summary>
    Empty = 0,
    /// <summary>VirtualBox partition type FAT12 (value 1).</summary>
    FAT12 = 1,
    /// <summary>VirtualBox partition type FAT16 (value 4).</summary>
    FAT16 = 4,
    /// <summary>VirtualBox partition type FAT (value 6).</summary>
    FAT = 6,
    /// <summary>VirtualBox partition type IFS (value 7).</summary>
    IFS = 7,
    /// <summary>VirtualBox partition type FAT32CHS (value 11).</summary>
    FAT32CHS = 11,
    /// <summary>VirtualBox partition type FAT32LBA (value 12).</summary>
    FAT32LBA = 12,
    /// <summary>VirtualBox partition type FAT16B (value 14).</summary>
    FAT16B = 14,
    /// <summary>VirtualBox partition type Extended (value 15).</summary>
    Extended = 15,
    /// <summary>VirtualBox partition type WindowsRE (value 39).</summary>
    WindowsRE = 39,
    /// <summary>VirtualBox partition type LinuxSwapOld (value 66).</summary>
    LinuxSwapOld = 66,
    /// <summary>VirtualBox partition type LinuxOld (value 67).</summary>
    LinuxOld = 67,
    /// <summary>VirtualBox partition type DragonFlyBSDSlice (value 108).</summary>
    DragonFlyBSDSlice = 108,
    /// <summary>VirtualBox partition type LinuxSwap (value 130).</summary>
    LinuxSwap = 130,
    /// <summary>VirtualBox partition type Linux (value 131).</summary>
    Linux = 131,
    /// <summary>VirtualBox partition type LinuxExtended (value 133).</summary>
    LinuxExtended = 133,
    /// <summary>VirtualBox partition type LinuxLVM (value 142).</summary>
    LinuxLVM = 142,
    /// <summary>VirtualBox partition type BSDSlice (value 165).</summary>
    BSDSlice = 165,
    /// <summary>VirtualBox partition type AppleUFS (value 168).</summary>
    AppleUFS = 168,
    /// <summary>VirtualBox partition type AppleHFS (value 175).</summary>
    AppleHFS = 175,
    /// <summary>VirtualBox partition type Solaris (value 191).</summary>
    Solaris = 191,
    /// <summary>VirtualBox partition type GPT (value 238).</summary>
    GPT = 238,
    /// <summary>VirtualBox partition type EFI (value 239).</summary>
    EFI = 239,
    /// <summary>VirtualBox partition type Unknown (value 256).</summary>
    Unknown = 256,
    /// <summary>VirtualBox partition type MBR (value 257).</summary>
    MBR = 257,
    /// <summary>VirtualBox partition type iFFS (value 258).</summary>
    iFFS = 258,
    /// <summary>VirtualBox partition type SonyBoot (value 259).</summary>
    SonyBoot = 259,
    /// <summary>VirtualBox partition type LenovoBoot (value 260).</summary>
    LenovoBoot = 260,
    /// <summary>VirtualBox partition type WindowsMSR (value 270).</summary>
    WindowsMSR = 270,
    /// <summary>VirtualBox partition type WindowsBasicData (value 271).</summary>
    WindowsBasicData = 271,
    /// <summary>VirtualBox partition type WindowsLDMMeta (value 272).</summary>
    WindowsLDMMeta = 272,
    /// <summary>VirtualBox partition type WindowsLDMData (value 273).</summary>
    WindowsLDMData = 273,
    /// <summary>VirtualBox partition type WindowsRecovery (value 274).</summary>
    WindowsRecovery = 274,
    /// <summary>VirtualBox partition type WindowsStorageSpaces (value 276).</summary>
    WindowsStorageSpaces = 276,
    /// <summary>VirtualBox partition type WindowsStorageReplica (value 277).</summary>
    WindowsStorageReplica = 277,
    /// <summary>VirtualBox partition type IBMGPFS (value 275).</summary>
    IBMGPFS = 275,
    /// <summary>VirtualBox partition type LinuxData (value 300).</summary>
    LinuxData = 300,
    /// <summary>VirtualBox partition type LinuxRAID (value 301).</summary>
    LinuxRAID = 301,
    /// <summary>VirtualBox partition type LinuxRootX86 (value 302).</summary>
    LinuxRootX86 = 302,
    /// <summary>VirtualBox partition type LinuxRootAMD64 (value 303).</summary>
    LinuxRootAMD64 = 303,
    /// <summary>VirtualBox partition type LinuxRootARM32 (value 304).</summary>
    LinuxRootARM32 = 304,
    /// <summary>VirtualBox partition type LinuxRootARM64 (value 305).</summary>
    LinuxRootARM64 = 305,
    /// <summary>VirtualBox partition type LinuxHome (value 306).</summary>
    LinuxHome = 306,
    /// <summary>VirtualBox partition type LinuxSrv (value 307).</summary>
    LinuxSrv = 307,
    /// <summary>VirtualBox partition type LinuxPlainDmCrypt (value 308).</summary>
    LinuxPlainDmCrypt = 308,
    /// <summary>VirtualBox partition type LinuxLUKS (value 309).</summary>
    LinuxLUKS = 309,
    /// <summary>VirtualBox partition type LinuxReserved (value 310).</summary>
    LinuxReserved = 310,
    /// <summary>VirtualBox partition type FreeBSDBoot (value 330).</summary>
    FreeBSDBoot = 330,
    /// <summary>VirtualBox partition type FreeBSDData (value 331).</summary>
    FreeBSDData = 331,
    /// <summary>VirtualBox partition type FreeBSDSwap (value 332).</summary>
    FreeBSDSwap = 332,
    /// <summary>VirtualBox partition type FreeBSDUFS (value 333).</summary>
    FreeBSDUFS = 333,
    /// <summary>VirtualBox partition type FreeBSDVinum (value 334).</summary>
    FreeBSDVinum = 334,
    /// <summary>VirtualBox partition type FreeBSDZFS (value 335).</summary>
    FreeBSDZFS = 335,
    /// <summary>VirtualBox partition type FreeBSDUnknown (value 359).</summary>
    FreeBSDUnknown = 359,
    /// <summary>VirtualBox partition type AppleHFSPlus (value 360).</summary>
    AppleHFSPlus = 360,
    /// <summary>VirtualBox partition type AppleAPFS (value 361).</summary>
    AppleAPFS = 361,
    /// <summary>VirtualBox partition type AppleRAID (value 362).</summary>
    AppleRAID = 362,
    /// <summary>VirtualBox partition type AppleRAIDOffline (value 363).</summary>
    AppleRAIDOffline = 363,
    /// <summary>VirtualBox partition type AppleBoot (value 364).</summary>
    AppleBoot = 364,
    /// <summary>VirtualBox partition type AppleLabel (value 365).</summary>
    AppleLabel = 365,
    /// <summary>VirtualBox partition type AppleTvRecovery (value 366).</summary>
    AppleTvRecovery = 366,
    /// <summary>VirtualBox partition type AppleCoreStorage (value 367).</summary>
    AppleCoreStorage = 367,
    /// <summary>VirtualBox partition type SoftRAIDStatus (value 370).</summary>
    SoftRAIDStatus = 370,
    /// <summary>VirtualBox partition type SoftRAIDScratch (value 371).</summary>
    SoftRAIDScratch = 371,
    /// <summary>VirtualBox partition type SoftRAIDVolume (value 372).</summary>
    SoftRAIDVolume = 372,
    /// <summary>VirtualBox partition type SoftRAIDCache (value 373).</summary>
    SoftRAIDCache = 373,
    /// <summary>VirtualBox partition type AppleUnknown (value 389).</summary>
    AppleUnknown = 389,
    /// <summary>VirtualBox partition type SolarisBoot (value 390).</summary>
    SolarisBoot = 390,
    /// <summary>VirtualBox partition type SolarisRoot (value 391).</summary>
    SolarisRoot = 391,
    /// <summary>VirtualBox partition type SolarisSwap (value 392).</summary>
    SolarisSwap = 392,
    /// <summary>VirtualBox partition type SolarisBackup (value 393).</summary>
    SolarisBackup = 393,
    /// <summary>VirtualBox partition type SolarisUsr (value 394).</summary>
    SolarisUsr = 394,
    /// <summary>VirtualBox partition type SolarisVar (value 395).</summary>
    SolarisVar = 395,
    /// <summary>VirtualBox partition type SolarisHome (value 396).</summary>
    SolarisHome = 396,
    /// <summary>VirtualBox partition type SolarisAltSector (value 397).</summary>
    SolarisAltSector = 397,
    /// <summary>VirtualBox partition type SolarisReserved (value 398).</summary>
    SolarisReserved = 398,
    /// <summary>VirtualBox partition type SolarisUnknown (value 419).</summary>
    SolarisUnknown = 419,
    /// <summary>VirtualBox partition type NetBSDSwap (value 420).</summary>
    NetBSDSwap = 420,
    /// <summary>VirtualBox partition type NetBSDFFS (value 421).</summary>
    NetBSDFFS = 421,
    /// <summary>VirtualBox partition type NetBSDLFS (value 422).</summary>
    NetBSDLFS = 422,
    /// <summary>VirtualBox partition type NetBSDRAID (value 423).</summary>
    NetBSDRAID = 423,
    /// <summary>VirtualBox partition type NetBSDConcatenated (value 424).</summary>
    NetBSDConcatenated = 424,
    /// <summary>VirtualBox partition type NetBSDEncrypted (value 425).</summary>
    NetBSDEncrypted = 425,
    /// <summary>VirtualBox partition type NetBSDUnknown (value 449).</summary>
    NetBSDUnknown = 449,
    /// <summary>VirtualBox partition type ChromeOSKernel (value 450).</summary>
    ChromeOSKernel = 450,
    /// <summary>VirtualBox partition type ChromeOSRootFS (value 451).</summary>
    ChromeOSRootFS = 451,
    /// <summary>VirtualBox partition type ChromeOSFuture (value 452).</summary>
    ChromeOSFuture = 452,
    /// <summary>VirtualBox partition type ContLnxUsr (value 480).</summary>
    ContLnxUsr = 480,
    /// <summary>VirtualBox partition type ContLnxRoot (value 481).</summary>
    ContLnxRoot = 481,
    /// <summary>VirtualBox partition type ContLnxReserved (value 482).</summary>
    ContLnxReserved = 482,
    /// <summary>VirtualBox partition type ContLnxRootRAID (value 483).</summary>
    ContLnxRootRAID = 483,
    /// <summary>VirtualBox partition type HaikuBFS (value 510).</summary>
    HaikuBFS = 510,
    /// <summary>VirtualBox partition type MidntBSDBoot (value 540).</summary>
    MidntBSDBoot = 540,
    /// <summary>VirtualBox partition type MidntBSDData (value 541).</summary>
    MidntBSDData = 541,
    /// <summary>VirtualBox partition type MidntBSDSwap (value 542).</summary>
    MidntBSDSwap = 542,
    /// <summary>VirtualBox partition type MidntBSDUFS (value 543).</summary>
    MidntBSDUFS = 543,
    /// <summary>VirtualBox partition type MidntBSDVium (value 544).</summary>
    MidntBSDVium = 544,
    /// <summary>VirtualBox partition type MidntBSDZFS (value 545).</summary>
    MidntBSDZFS = 545,
    /// <summary>VirtualBox partition type MidntBSDUnknown (value 569).</summary>
    MidntBSDUnknown = 569,
    /// <summary>VirtualBox partition type OpenBSDData (value 570).</summary>
    OpenBSDData = 570,
    /// <summary>VirtualBox partition type QNXPowerSafeFS (value 600).</summary>
    QNXPowerSafeFS = 600,
    /// <summary>VirtualBox partition type Plan9 (value 630).</summary>
    Plan9 = 630,
    /// <summary>VirtualBox partition type VMWareVMKCore (value 660).</summary>
    VMWareVMKCore = 660,
    /// <summary>VirtualBox partition type VMWareVMFS (value 661).</summary>
    VMWareVMFS = 661,
    /// <summary>VirtualBox partition type VMWareReserved (value 662).</summary>
    VMWareReserved = 662,
    /// <summary>VirtualBox partition type VMWareUnknown (value 689).</summary>
    VMWareUnknown = 689,
    /// <summary>VirtualBox partition type AndroidX86Bootloader (value 690).</summary>
    AndroidX86Bootloader = 690,
    /// <summary>VirtualBox partition type AndroidX86Bootloader2 (value 691).</summary>
    AndroidX86Bootloader2 = 691,
    /// <summary>VirtualBox partition type AndroidX86Boot (value 692).</summary>
    AndroidX86Boot = 692,
    /// <summary>VirtualBox partition type AndroidX86Recovery (value 693).</summary>
    AndroidX86Recovery = 693,
    /// <summary>VirtualBox partition type AndroidX86Misc (value 694).</summary>
    AndroidX86Misc = 694,
    /// <summary>VirtualBox partition type AndroidX86Metadata (value 695).</summary>
    AndroidX86Metadata = 695,
    /// <summary>VirtualBox partition type AndroidX86System (value 696).</summary>
    AndroidX86System = 696,
    /// <summary>VirtualBox partition type AndroidX86Cache (value 697).</summary>
    AndroidX86Cache = 697,
    /// <summary>VirtualBox partition type AndroidX86Data (value 698).</summary>
    AndroidX86Data = 698,
    /// <summary>VirtualBox partition type AndroidX86Persistent (value 699).</summary>
    AndroidX86Persistent = 699,
    /// <summary>VirtualBox partition type AndroidX86Vendor (value 700).</summary>
    AndroidX86Vendor = 700,
    /// <summary>VirtualBox partition type AndroidX86Config (value 701).</summary>
    AndroidX86Config = 701,
    /// <summary>VirtualBox partition type AndroidX86Factory (value 702).</summary>
    AndroidX86Factory = 702,
    /// <summary>VirtualBox partition type AndroidX86FactoryAlt (value 703).</summary>
    AndroidX86FactoryAlt = 703,
    /// <summary>VirtualBox partition type AndroidX86Fastboot (value 704).</summary>
    AndroidX86Fastboot = 704,
    /// <summary>VirtualBox partition type AndroidX86OEM (value 705).</summary>
    AndroidX86OEM = 705,
    /// <summary>VirtualBox partition type AndroidARMMeta (value 720).</summary>
    AndroidARMMeta = 720,
    /// <summary>VirtualBox partition type AndroidARMExt (value 721).</summary>
    AndroidARMExt = 721,
    /// <summary>VirtualBox partition type ONIEBoot (value 750).</summary>
    ONIEBoot = 750,
    /// <summary>VirtualBox partition type ONIEConfig (value 751).</summary>
    ONIEConfig = 751,
    /// <summary>VirtualBox partition type PowerPCPrep (value 780).</summary>
    PowerPCPrep = 780,
    /// <summary>VirtualBox partition type XDGShrBootConfig (value 810).</summary>
    XDGShrBootConfig = 810,
    /// <summary>VirtualBox partition type CephBlock (value 830).</summary>
    CephBlock = 830,
    /// <summary>VirtualBox partition type CephBlockDB (value 831).</summary>
    CephBlockDB = 831,
    /// <summary>VirtualBox partition type CephBlockDBDmc (value 832).</summary>
    CephBlockDBDmc = 832,
    /// <summary>VirtualBox partition type CephBlockDBDmcLUKS (value 833).</summary>
    CephBlockDBDmcLUKS = 833,
    /// <summary>VirtualBox partition type CephBlockDmc (value 834).</summary>
    CephBlockDmc = 834,
    /// <summary>VirtualBox partition type CephBlockDmcLUKS (value 835).</summary>
    CephBlockDmcLUKS = 835,
    /// <summary>VirtualBox partition type CephBlockWALog (value 836).</summary>
    CephBlockWALog = 836,
    /// <summary>VirtualBox partition type CephBlockWALogDmc (value 837).</summary>
    CephBlockWALogDmc = 837,
    /// <summary>VirtualBox partition type CephBlockWALogDmcLUKS (value 838).</summary>
    CephBlockWALogDmcLUKS = 838,
    /// <summary>VirtualBox partition type CephDisk (value 839).</summary>
    CephDisk = 839,
    /// <summary>VirtualBox partition type CephDiskDmc (value 840).</summary>
    CephDiskDmc = 840,
    /// <summary>VirtualBox partition type CephJournal (value 841).</summary>
    CephJournal = 841,
    /// <summary>VirtualBox partition type CephJournalDmc (value 842).</summary>
    CephJournalDmc = 842,
    /// <summary>VirtualBox partition type CephJournalDmcLUKS (value 843).</summary>
    CephJournalDmcLUKS = 843,
    /// <summary>VirtualBox partition type CephLockbox (value 844).</summary>
    CephLockbox = 844,
    /// <summary>VirtualBox partition type CephMultipathBlock1 (value 845).</summary>
    CephMultipathBlock1 = 845,
    /// <summary>VirtualBox partition type CephMultipathBlock2 (value 846).</summary>
    CephMultipathBlock2 = 846,
    /// <summary>VirtualBox partition type CephMultipathBlockDB (value 847).</summary>
    CephMultipathBlockDB = 847,
    /// <summary>VirtualBox partition type CephMultipathBLockWALog (value 848).</summary>
    CephMultipathBLockWALog = 848,
    /// <summary>VirtualBox partition type CephMultipathJournal (value 849).</summary>
    CephMultipathJournal = 849,
    /// <summary>VirtualBox partition type CephMultipathOSD (value 851).</summary>
    CephMultipathOSD = 851,
    /// <summary>VirtualBox partition type CephOSD (value 852).</summary>
    CephOSD = 852,
    /// <summary>VirtualBox partition type CephOSDDmc (value 853).</summary>
    CephOSDDmc = 853,
    /// <summary>VirtualBox partition type CephOSDDmcLUKS (value 854).</summary>
    CephOSDDmcLUKS = 854,
}

/// <summary>An immutable snapshot of a partition on a physical host drive.</summary>
public sealed class VirtualBoxHostDrivePartition
{
    internal VirtualBoxHostDrivePartition(uint number, long size, long start, VirtualBoxHostDrivePartitionType type,
        bool active, uint typeMbr, uint startCylinder, uint startHead, uint startSector,
        uint endCylinder, uint endHead, uint endSector, string typeUuid, string uuid, string name)
    {
        Number = number; Size = size; Start = start; Type = type; Active = active; TypeMBR = typeMbr;
        StartCylinder = startCylinder; StartHead = startHead; StartSector = startSector;
        EndCylinder = endCylinder; EndHead = endHead; EndSector = endSector;
        TypeUuid = typeUuid; Uuid = uuid; Name = name;
    }
    /// <summary>Gets the partition number.</summary>
    public uint Number { get; }
    /// <summary>Gets the partition size in bytes.</summary>
    public long Size { get; }
    /// <summary>Gets the partition start offset in bytes.</summary>
    public long Start { get; }
    /// <summary>Gets the partition type using the VirtualBox partition-type enumeration.</summary>
    public VirtualBoxHostDrivePartitionType Type { get; }
    /// <summary>Gets whether the partition is marked active.</summary>
    public bool Active { get; }
    /// <summary>Gets the raw MBR partition-type byte.</summary>
    public uint TypeMBR { get; }
    /// <summary>Gets the starting cylinder.</summary>
    public uint StartCylinder { get; }
    /// <summary>Gets the starting head.</summary>
    public uint StartHead { get; }
    /// <summary>Gets the starting sector.</summary>
    public uint StartSector { get; }
    /// <summary>Gets the ending cylinder.</summary>
    public uint EndCylinder { get; }
    /// <summary>Gets the ending head.</summary>
    public uint EndHead { get; }
    /// <summary>Gets the ending sector.</summary>
    public uint EndSector { get; }
    /// <summary>Gets the partition-type UUID.</summary>
    public string TypeUuid { get; }
    /// <summary>Gets the partition UUID.</summary>
    public string Uuid { get; }
    /// <summary>Gets the partition name.</summary>
    public string Name { get; }
}

/// <summary>An immutable snapshot of a physical drive attached to the host.</summary>
public sealed class VirtualBoxHostPhysicalDrive
{
    internal VirtualBoxHostPhysicalDrive(string drivePath, VirtualBoxHostDrivePartitioningType partitioningType,
        string uuid, uint sectorSize, long size, string model, IReadOnlyList<VirtualBoxHostDrivePartition> partitions)
    {
        DrivePath = drivePath; PartitioningType = partitioningType; Uuid = uuid;
        SectorSize = sectorSize; Size = size; Model = model;
        Partitions = new List<VirtualBoxHostDrivePartition>(partitions).AsReadOnly();
    }
    /// <summary>Gets the host device path.</summary>
    public string DrivePath { get; }
    /// <summary>Gets the partition-table format.</summary>
    public VirtualBoxHostDrivePartitioningType PartitioningType { get; }
    /// <summary>Gets the physical drive UUID.</summary>
    public string Uuid { get; }
    /// <summary>Gets the physical sector size in bytes.</summary>
    public uint SectorSize { get; }
    /// <summary>Gets the physical drive size in bytes.</summary>
    public long Size { get; }
    /// <summary>Gets the drive model.</summary>
    public string Model { get; }
    /// <summary>Gets immutable snapshots of the partitions on this drive.</summary>
    public IReadOnlyList<VirtualBoxHostDrivePartition> Partitions { get; }
}
