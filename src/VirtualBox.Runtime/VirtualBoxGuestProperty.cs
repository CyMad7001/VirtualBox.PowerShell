namespace VirtualBox.Runtime;

/// <summary>Immutable metadata for a VirtualBox machine guest property.</summary>
public sealed class VirtualBoxGuestProperty
{
    internal VirtualBoxGuestProperty(string name, string value, long timeStamp, string flags)
    {
        Name = name;
        Value = value;
        TimeStamp = timeStamp;
        Flags = flags;
    }

    public string Name { get; }
    public string Value { get; }

    /// <summary>Gets the timestamp returned by the VirtualBox guest-property store.</summary>
    public long TimeStamp { get; }

    /// <summary>Gets the comma-separated guest-property flags.</summary>
    public string Flags { get; }
}
