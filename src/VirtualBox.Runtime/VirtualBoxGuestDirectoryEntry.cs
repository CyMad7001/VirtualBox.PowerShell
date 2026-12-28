namespace VirtualBox.Runtime;

/// <summary>Immutable name and filesystem-object type for one guest directory entry.</summary>
public sealed class VirtualBoxGuestDirectoryEntry
{
    public string Name { get; }
    public VirtualBoxGuestFileSystemObjectType Type { get; }

    public VirtualBoxGuestDirectoryEntry(string name, VirtualBoxGuestFileSystemObjectType type)
    {
        Name = name ?? throw new System.ArgumentNullException(nameof(name));
        Type = type;
    }
}
