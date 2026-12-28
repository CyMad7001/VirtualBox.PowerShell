namespace VirtualBox.Runtime;

/// <summary>VirtualBox guest filesystem object type.</summary>
public enum VirtualBoxGuestFileSystemObjectType
{
    Unknown = 1,
    Fifo = 2,
    CharacterDevice = 3,
    Directory = 4,
    BlockDevice = 5,
    File = 6,
    SymbolicLink = 7,
    Socket = 8,
    WhiteOut = 9
}

/// <summary>Immutable metadata snapshot for a file or other filesystem object in a guest.</summary>
public sealed class VirtualBoxGuestFileInformation
{
    public string Name { get; }
    public VirtualBoxGuestFileSystemObjectType Type { get; }
    public string FileAttributes { get; }
    public long ObjectSize { get; }
    public long AllocatedSize { get; }
    public long AccessTime { get; }
    public long BirthTime { get; }
    public long ChangeTime { get; }
    public long ModificationTime { get; }
    public int UserId { get; }
    public string UserName { get; }
    public int GroupId { get; }
    public string GroupName { get; }
    public long NodeId { get; }
    public uint NodeIdDevice { get; }
    public uint HardLinks { get; }
    public uint DeviceNumber { get; }
    public uint GenerationId { get; }
    public uint UserFlags { get; }

    public VirtualBoxGuestFileInformation(string name, VirtualBoxGuestFileSystemObjectType type,
        string fileAttributes, long objectSize, long allocatedSize, long accessTime, long birthTime,
        long changeTime, long modificationTime, int userId, string userName, int groupId,
        string groupName, long nodeId, uint nodeIdDevice, uint hardLinks, uint deviceNumber,
        uint generationId, uint userFlags)
    {
        Name = name ?? throw new System.ArgumentNullException(nameof(name));
        Type = type;
        FileAttributes = fileAttributes ?? throw new System.ArgumentNullException(nameof(fileAttributes));
        ObjectSize = objectSize;
        AllocatedSize = allocatedSize;
        AccessTime = accessTime;
        BirthTime = birthTime;
        ChangeTime = changeTime;
        ModificationTime = modificationTime;
        UserId = userId;
        UserName = userName ?? throw new System.ArgumentNullException(nameof(userName));
        GroupId = groupId;
        GroupName = groupName ?? throw new System.ArgumentNullException(nameof(groupName));
        NodeId = nodeId;
        NodeIdDevice = nodeIdDevice;
        HardLinks = hardLinks;
        DeviceNumber = deviceNumber;
        GenerationId = generationId;
        UserFlags = userFlags;
    }
}
