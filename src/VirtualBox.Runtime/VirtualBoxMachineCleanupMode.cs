namespace VirtualBox.Runtime;

/// <summary>Controls which media are returned for deletion when a machine is unregistered.</summary>
public enum VirtualBoxMachineCleanupMode
{
    /// <summary>Unregister the machine without detaching or deleting its attached media files.</summary>
    UnregisterOnly = 1,
    /// <summary>Detach all media and return none of them for deletion.</summary>
    DetachAllReturnNone = 2,
    /// <summary>Detach all media and return only hard disks for deletion.</summary>
    DetachAllReturnHardDisksOnly = 3,
    /// <summary>Detach all media and return all of them for deletion.</summary>
    Full = 4,
    /// <summary>Detach all media and return hard disks plus VM removable media for deletion. Supported by VirtualBox 7.0 and later.</summary>
    DetachAllReturnHardDisksAndVMRemovable = 5
}
