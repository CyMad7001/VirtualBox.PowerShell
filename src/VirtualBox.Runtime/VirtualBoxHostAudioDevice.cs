namespace VirtualBox.Runtime;

/// <summary>Identifies the kind of host audio device reported by VirtualBox.</summary>
public enum VirtualBoxHostAudioDeviceType
{
    Unknown = 0,
    /// <summary>Built-in device; the upstream XIDL spelling is BuiltLin.</summary>
    BuiltLin = 1,
    ExternalUSB = 2,
    ExternalOther = 3
}

/// <summary>Identifies the direction in which a host audio device is used.</summary>
public enum VirtualBoxHostAudioDirection
{
    Unknown = 0,
    In = 1,
    Out = 2,
    Duplex = 3
}

/// <summary>Describes the current state of a host audio device.</summary>
public enum VirtualBoxHostAudioDeviceState
{
    Unknown = 0,
    Active = 1,
    Disabled = 2,
    NotPresent = 3,
    Unplugged = 4
}

/// <summary>An immutable snapshot of a host audio device reported by VirtualBox.</summary>
public sealed class VirtualBoxHostAudioDevice
{
    internal VirtualBoxHostAudioDevice(string id, string name, VirtualBoxHostAudioDeviceType type,
        VirtualBoxHostAudioDirection usage, bool defaultIn, bool defaultOut, bool isHotPlug,
        VirtualBoxHostAudioDeviceState state)
    {
        Id = id;
        Name = name;
        Type = type;
        Usage = usage;
        DefaultIn = defaultIn;
        DefaultOut = defaultOut;
        IsHotPlug = isHotPlug;
        State = state;
    }

    /// <summary>Gets the VirtualBox audio-device UUID.</summary>
    public string Id { get; }
    /// <summary>Gets the friendly device name.</summary>
    public string Name { get; }
    /// <summary>Gets the audio-device type.</summary>
    public VirtualBoxHostAudioDeviceType Type { get; }
    /// <summary>Gets the device direction (input, output or duplex).</summary>
    public VirtualBoxHostAudioDirection Usage { get; }
    /// <summary>Gets whether the host marks this device as its default input device.</summary>
    public bool DefaultIn { get; }
    /// <summary>Gets whether the host marks this device as its default output device.</summary>
    public bool DefaultOut { get; }
    /// <summary>Gets whether the device can be removed from the host.</summary>
    public bool IsHotPlug { get; }
    /// <summary>Gets the current device state.</summary>
    public VirtualBoxHostAudioDeviceState State { get; }
}
