using System;

namespace VirtualBox.Runtime;

/// <summary>Options controlling a guest filesystem-object move (VirtualBox IGuestSession.FsObjMove).</summary>
[Flags]
public enum VirtualBoxGuestFileSystemObjectMoveOptions
{
    None = 0,
    Replace = 1,
    FollowLinks = 2,
    AllowDirectoryMoves = 4
}
