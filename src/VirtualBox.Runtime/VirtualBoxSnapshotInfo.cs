namespace VirtualBox.Runtime;

/// <summary>Immutable metadata for a child snapshot in a machine snapshot tree.</summary>
public sealed class VirtualBoxSnapshotInfo
{
    internal VirtualBoxSnapshotInfo(string id, string name, string description, long timeStamp, uint childrenCount, bool isOnline)
    {
        Id = id;
        Name = name;
        Description = description;
        TimeStamp = timeStamp;
        ChildrenCount = childrenCount;
        IsOnline = isOnline;
    }

    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public long TimeStamp { get; }
    public uint ChildrenCount { get; }
    public bool IsOnline { get; }
}
