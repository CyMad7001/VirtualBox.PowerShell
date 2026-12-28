namespace VirtualBox.Runtime;

/// <summary>Target kind used when creating a guest symbolic link (relevant primarily to Windows guests).</summary>
public enum VirtualBoxGuestSymbolicLinkType
{
    Unknown = 0,
    Directory = 1,
    File = 2
}
