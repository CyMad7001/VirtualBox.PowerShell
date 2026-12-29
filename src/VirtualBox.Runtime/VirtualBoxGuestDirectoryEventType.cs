namespace VirtualBox.Runtime;

/// <summary>VirtualBox event categories emitted by an open guest-directory event source.</summary>
public enum VirtualBoxGuestDirectoryEventType
{
    OnGuestDirectoryRegistered = 119,
    OnGuestDirectoryStateChanged = 120,
    OnGuestDirectoryRead = 121
}
