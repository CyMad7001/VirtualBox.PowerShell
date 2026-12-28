namespace VirtualBox.Runtime;

/// <summary>VirtualBox event types emitted by an open guest-file object.</summary>
public enum VirtualBoxGuestFileEventType
{
    OnGuestFileStateChanged = 87,
    OnGuestFileOffsetChanged = 88,
    OnGuestFileRead = 89,
    OnGuestFileWrite = 90,
    OnGuestFileSizeChanged = 103
}
