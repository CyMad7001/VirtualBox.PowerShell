namespace VirtualBox.Runtime;

/// <summary>An immutable notification and event-specific payload received from a guest-process event source.</summary>
public sealed class VirtualBoxGuestProcessEvent
{
    private readonly byte[]? _data;

    internal VirtualBoxGuestProcessEvent(VirtualBoxGuestProcessEventType type, uint? processId = null,
        bool? registered = null, int? status = null, string? error = null, int? inputStatus = null,
        uint? handle = null, uint? processed = null, byte[]? data = null)
    {
        Type = type;
        ProcessId = processId;
        Registered = registered;
        Status = status;
        Error = error;
        InputStatus = inputStatus;
        Handle = handle;
        Processed = processed;
        _data = data is null ? null : (byte[])data.Clone();
    }

    /// <summary>The VirtualBox event category.</summary>
    public VirtualBoxGuestProcessEventType Type { get; }

    /// <summary>The guest process identifier carried by IGuestProcessEvent.</summary>
    public uint? ProcessId { get; }

    /// <summary>The registration state for OnGuestProcessRegistered; null for other event categories.</summary>
    public bool? Registered { get; }

    /// <summary>The raw VirtualBox ProcessStatus value for OnGuestProcessStateChanged.</summary>
    public int? Status { get; }

    /// <summary>The state-change error string, when supplied by VirtualBox.</summary>
    public string? Error { get; }

    /// <summary>The raw VirtualBox ProcessInputStatus value for OnGuestProcessInputNotify.</summary>
    public int? InputStatus { get; }

    /// <summary>The guest process I/O stream handle for input/output notifications.</summary>
    public uint? Handle { get; }

    /// <summary>The number of bytes processed for input/output notifications.</summary>
    public uint? Processed { get; }

    /// <summary>A defensive copy of the output bytes for OnGuestProcessOutput.</summary>
    public byte[]? Data => _data is null ? null : (byte[])_data.Clone();
}
