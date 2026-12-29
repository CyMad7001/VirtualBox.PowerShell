namespace VirtualBox.Runtime;

/// <summary>Controls which concurrent guest-file access modes are permitted while a file is open.</summary>
public enum VirtualBoxGuestFileSharingMode
{
    Read = 1,
    Write = 2,
    ReadWrite = 3,
    Delete = 4,
    ReadDelete = 5,
    WriteDelete = 6,
    All = 7
}
