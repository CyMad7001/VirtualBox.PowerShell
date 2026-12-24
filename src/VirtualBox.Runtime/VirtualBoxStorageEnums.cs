namespace VirtualBox.Runtime;

/// <summary>VirtualBox storage bus identifiers shared by all supported release families.</summary>
public enum VirtualBoxStorageBus
{
    IDE = 1,
    SATA = 2,
    SCSI = 3,
    Floppy = 4,
    SAS = 5,
    USB = 6,
    PCIe = 7,
    VirtioSCSI = 8
}

/// <summary>VirtualBox storage-controller type identifiers shared by all supported release families.</summary>
public enum VirtualBoxStorageControllerType
{
    LsiLogic = 1,
    BusLogic = 2,
    IntelAhci = 3,
    PIIX3 = 4,
    PIIX4 = 5,
    ICH6 = 6,
    I82078 = 7,
    LsiLogicSas = 8,
    USB = 9,
    NVMe = 10,
    VirtioSCSI = 11
}
