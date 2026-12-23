namespace VirtualBox.Runtime;

/// <summary>Immutable metadata for a machine-level VirtualBox shared folder.</summary>
public sealed class VirtualBoxSharedFolder
{
    internal VirtualBoxSharedFolder(string name, string hostPath, bool accessible, bool writable, bool autoMount, string autoMountPoint, string lastAccessError, string? symlinkPolicy)
    {
        Name = name;
        HostPath = hostPath;
        Accessible = accessible;
        Writable = writable;
        AutoMount = autoMount;
        AutoMountPoint = autoMountPoint;
        LastAccessError = lastAccessError;
        SymlinkPolicy = symlinkPolicy;
    }

    public string Name { get; }
    public string HostPath { get; }
    public bool Accessible { get; }
    public bool Writable { get; }
    public bool AutoMount { get; }
    public string AutoMountPoint { get; }
    public string LastAccessError { get; }

    /// <summary>Gets the symlink policy, available from VirtualBox 7.1 onward.</summary>
    public string? SymlinkPolicy { get; }
}
