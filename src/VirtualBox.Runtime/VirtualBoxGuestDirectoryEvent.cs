namespace VirtualBox.Runtime;

/// <summary>An immutable notification received from a guest-directory event source.</summary>
public sealed class VirtualBoxGuestDirectoryEvent
{
    internal VirtualBoxGuestDirectoryEvent(VirtualBoxGuestDirectoryEventType type) => Type = type;

    /// <summary>The VirtualBox event category.</summary>
    public VirtualBoxGuestDirectoryEventType Type { get; }
}
