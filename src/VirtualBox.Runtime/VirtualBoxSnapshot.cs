using System;
using System.Collections.Generic;

namespace VirtualBox.Runtime;

/// <summary>Immutable, release-neutral metadata for a machine's current snapshot.</summary>
public sealed class VirtualBoxSnapshot
{
    internal VirtualBoxSnapshot(string id, string name, string description, long timeStamp, uint childrenCount, bool isOnline, IReadOnlyList<VirtualBoxSnapshotInfo> children)
    {
        Id = id;
        Name = name;
        Description = description;
        TimeStamp = timeStamp;
        ChildrenCount = childrenCount;
        IsOnline = isOnline;
        if (children is null) throw new ArgumentNullException(nameof(children));
        Children = Array.AsReadOnly(new List<VirtualBoxSnapshotInfo>(children).ToArray());
    }

    public string Id { get; }
    public string Name { get; }
    public string Description { get; }

    /// <summary>Gets the VirtualBox API timestamp in milliseconds since the Unix epoch.</summary>
    public long TimeStamp { get; }

    public uint ChildrenCount { get; }
    public bool IsOnline { get; }

    /// <summary>Gets immutable metadata for the immediate child snapshots.</summary>
    public IReadOnlyList<VirtualBoxSnapshotInfo> Children { get; }
}
