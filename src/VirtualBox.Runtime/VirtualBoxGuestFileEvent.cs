namespace VirtualBox.Runtime;

/// <summary>An immutable notification received from an open guest-file event source.</summary>
public sealed class VirtualBoxGuestFileEvent
{
    internal VirtualBoxGuestFileEvent(VirtualBoxGuestFileEventType type) => Type = type;

    /// <summary>The VirtualBox event type.</summary>
    public VirtualBoxGuestFileEventType Type { get; }
}
