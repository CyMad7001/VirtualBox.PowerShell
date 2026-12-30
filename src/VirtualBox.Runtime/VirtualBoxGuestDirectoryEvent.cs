using System;

namespace VirtualBox.Runtime;

/// <summary>An immutable notification and event-specific payload received from a guest-directory event source.</summary>
public sealed class VirtualBoxGuestDirectoryEvent
{
    internal VirtualBoxGuestDirectoryEvent(VirtualBoxGuestDirectoryEventType type, bool? registered = null,
        int? status = null, VirtualBoxErrorInfo? error = null, string? path = null,
        VirtualBoxGuestFileInformation? objectInformation = null, string? owner = null, string? groups = null)
    {
        Type = type;
        Registered = registered;
        Status = status;
        Error = error;
        Path = path;
        ObjectInformation = objectInformation;
        Owner = owner;
        Groups = groups;
    }

    /// <summary>The VirtualBox event category.</summary>
    public VirtualBoxGuestDirectoryEventType Type { get; }

    /// <summary>The registration state for OnGuestDirectoryRegistered; null for other event categories.</summary>
    public bool? Registered { get; }

    /// <summary>The raw VirtualBox DirectoryStatus value for OnGuestDirectoryStateChanged.</summary>
    public int? Status { get; }

    /// <summary>The structured state-change error information, when supplied by VirtualBox.</summary>
    public VirtualBoxErrorInfo? Error { get; }

    /// <summary>The human-readable state-change error text, when supplied by VirtualBox.</summary>
    public string? ErrorMessage => Error?.Text;

    /// <summary>The guest path reported by OnGuestDirectoryRead.</summary>
    public string? Path { get; }

    /// <summary>An immutable filesystem metadata snapshot for the object reported by OnGuestDirectoryRead.</summary>
    public VirtualBoxGuestFileInformation? ObjectInformation { get; }

    /// <summary>The owner reported by OnGuestDirectoryRead.</summary>
    public string? Owner { get; }

    /// <summary>The raw groups string reported by OnGuestDirectoryRead by the current VirtualBox COM contract.</summary>
    public string? Groups { get; }
}
