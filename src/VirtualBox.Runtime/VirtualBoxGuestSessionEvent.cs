namespace VirtualBox.Runtime;

/// <summary>An immutable notification and event-specific payload received from a guest-session event source.</summary>
public sealed class VirtualBoxGuestSessionEvent
{
    internal VirtualBoxGuestSessionEvent(VirtualBoxGuestSessionEventType type, uint? sessionId = null,
        bool? registered = null, int? status = null, VirtualBoxErrorInfo? error = null)
    {
        Type = type;
        SessionId = sessionId;
        Registered = registered;
        Status = status;
        Error = error;
    }

    /// <summary>The VirtualBox event category.</summary>
    public VirtualBoxGuestSessionEventType Type { get; }

    /// <summary>The guest-session identifier associated with the event.</summary>
    public uint? SessionId { get; }

    /// <summary>The registration state for OnGuestSessionRegistered; null for other event categories.</summary>
    public bool? Registered { get; }

    /// <summary>The raw VirtualBox GuestSessionStatus value for OnGuestSessionStateChanged.</summary>
    public int? Status { get; }

    /// <summary>The structured state-change error information, when supplied by VirtualBox.</summary>
    public VirtualBoxErrorInfo? Error { get; }

    /// <summary>The human-readable state-change error text, when supplied by VirtualBox.</summary>
    public string? ErrorMessage => Error?.Text;
}
