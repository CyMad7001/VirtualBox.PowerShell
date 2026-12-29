namespace VirtualBox.Runtime;

/// <summary>An immutable notification received from a guest-session event source.</summary>
public sealed class VirtualBoxGuestSessionEvent
{
    internal VirtualBoxGuestSessionEvent(VirtualBoxGuestSessionEventType type) => Type = type;

    /// <summary>The VirtualBox event category.</summary>
    public VirtualBoxGuestSessionEventType Type { get; }
}
