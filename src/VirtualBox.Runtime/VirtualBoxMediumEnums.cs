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
