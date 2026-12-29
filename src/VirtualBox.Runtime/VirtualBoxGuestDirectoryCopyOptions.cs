using System;

namespace VirtualBox.Runtime;

/// <summary>Controls guest-to-guest directory copy behavior.</summary>
[Flags]
public enum VirtualBoxGuestDirectoryCopyOptions
{
    None = 0,
    CopyIntoExisting = 1,
    Recursive = 2,
    FollowLinks = 4
}
