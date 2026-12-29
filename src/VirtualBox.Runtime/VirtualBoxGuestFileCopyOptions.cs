using System;

namespace VirtualBox.Runtime;

/// <summary>Controls guest-to-guest file copy behavior.</summary>
[Flags]
public enum VirtualBoxGuestFileCopyOptions
{
    None = 0,
    NoReplace = 1,
    FollowLinks = 2,
    Update = 4
}
