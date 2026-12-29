namespace VirtualBox.Runtime;

/// <summary>VirtualBox event categories exposed by a guest-session event source.</summary>
public enum VirtualBoxGuestSessionEventType
{
    OnGuestSessionStateChanged = 80,
    OnGuestProcessRegistered = 82,
    OnGuestProcessStateChanged = 83,
    OnGuestProcessInputNotify = 84,
    OnGuestProcessOutput = 85
}
