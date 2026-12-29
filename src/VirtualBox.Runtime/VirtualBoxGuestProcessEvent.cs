namespace VirtualBox.Runtime;

/// <summary>An immutable notification received from a guest-process event source.</summary>
public sealed class VirtualBoxGuestProcessEvent
{
    internal VirtualBoxGuestProcessEvent(VirtualBoxGuestProcessEventType type) => Type = type;

    /// <summary>The VirtualBox event category.</summary>
    public VirtualBoxGuestProcessEventType Type { get; }
}
