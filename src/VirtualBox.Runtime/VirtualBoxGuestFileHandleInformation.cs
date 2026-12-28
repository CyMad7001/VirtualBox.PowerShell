namespace VirtualBox.Runtime;

/// <summary>Immutable snapshot of the metadata and current state of an open guest-file handle.</summary>
public sealed class VirtualBoxGuestFileHandleInformation
{
    public uint Id { get; }
    public long InitialSize { get; }
    public long Offset { get; }
    public VirtualBoxGuestFileStatus Status { get; }
    public string FileName { get; }
    public uint CreationMode { get; }
    public VirtualBoxGuestFileOpenAction OpenAction { get; }
    public VirtualBoxGuestFileAccessMode AccessMode { get; }

    public VirtualBoxGuestFileHandleInformation(uint id, long initialSize, long offset,
        VirtualBoxGuestFileStatus status, string fileName, uint creationMode,
        VirtualBoxGuestFileOpenAction openAction, VirtualBoxGuestFileAccessMode accessMode)
    {
        Id = id; InitialSize = initialSize; Offset = offset; Status = status;
        FileName = fileName ?? string.Empty; CreationMode = creationMode;
        OpenAction = openAction; AccessMode = accessMode;
    }
}
