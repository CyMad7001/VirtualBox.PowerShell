namespace VirtualBox.Runtime;

public enum VirtualBoxDeviceType
{
    Null = 0,
    Floppy = 1,
    DVD = 2,
    HardDisk = 3,
    Network = 4,
    USB = 5,
    SharedFolder = 6,
    Graphics3D = 7
}

public enum VirtualBoxAccessMode
{
    ReadOnly = 1,
    ReadWrite = 2
}

public enum VirtualBoxMediumType
{
    Normal = 0,
    Immutable = 1,
    Writethrough = 2,
    Shareable = 3,
    Readonly = 4,
    MultiAttach = 5
}

public enum VirtualBoxMediumState
{
    NotCreated = 0,
    Created = 1,
    LockedRead = 2,
    LockedWrite = 3,
    Inaccessible = 4,
    Creating = 5,
    Deleting = 6
}


/// <summary>Image-creation flags accepted by IMedium storage creation operations.</summary>
public enum VirtualBoxMediumVariant : int
{
    Standard = 0,
    VmdkSplit2G = 0x01,
    VmdkRawDisk = 0x02,
    VmdkStreamOptimized = 0x04,
    VmdkESX = 0x08,
    VdiZeroExpand = 0x100,
    Fixed = 0x10000,
    Diff = 0x20000,
    Formatted = 0x20000000,
    NoCreateDir = 0x40000000
}

/// <summary>The access mode represented by an active VirtualBox medium lock token.</summary>
public enum VirtualBoxMediumLockMode
{
    Read = 0,
    Write = 1
}
