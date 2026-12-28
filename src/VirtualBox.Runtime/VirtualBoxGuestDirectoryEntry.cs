namespace VirtualBox.Runtime;

/// <summary>Immutable name and filesystem-object type for one guest directory entry.</summary>
public sealed class VirtualBoxGuestDirectoryEntry
{
    public string Name { get; }
    public VirtualBoxGuestFileSystemObjectType Type { get; }
    /// <summary>Complete filesystem metadata captured while the directory entry was read, when supplied by the adapter.</summary>
    public VirtualBoxGuestFileInformation? Information { get; }

    public VirtualBoxGuestDirectoryEntry(string name, VirtualBoxGuestFileSystemObjectType type, VirtualBoxGuestFileInformation? information = null)
    {
        Name = name ?? throw new System.ArgumentNullException(nameof(name));
        Type = type;
        Information = information;
    }
}
