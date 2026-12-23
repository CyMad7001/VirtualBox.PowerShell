namespace VirtualBox.Runtime;

/// <summary>Immutable, release-neutral metadata for a machine snapshot.</summary>
public sealed class VirtualBoxSnapshot
{
    internal VirtualBoxSnapshot(string id, string name, string description, long timeStamp, uint childrenCount)
    {
        Id = id;
        Name = name;
        Description = description;
        TimeStamp = timeStamp;
        ChildrenCount = childrenCount;
    }

    public string Id { get; }
    public string Name { get; }
    public string Description { get; }

    /// <summary>Gets the VirtualBox API timestamp in milliseconds since the Unix epoch.</summary>
    public long TimeStamp { get; }

    public uint ChildrenCount { get; }
}
