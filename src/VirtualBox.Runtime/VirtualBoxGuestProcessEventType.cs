namespace VirtualBox.Runtime;

/// <summary>VirtualBox event categories emitted by an open guest-process event source.</summary>
public enum VirtualBoxGuestProcessEventType
{
    OnGuestProcessRegistered = 82,
    OnGuestProcessStateChanged = 83,
    OnGuestProcessInputNotify = 84,
    OnGuestProcessOutput = 85
}
