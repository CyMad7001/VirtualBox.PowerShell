namespace VirtualBox.Runtime;

/// <summary>An immutable snapshot of a host video-input device reported by VirtualBox.</summary>
public sealed class VirtualBoxHostVideoInputDevice
{
    internal VirtualBoxHostVideoInputDevice(string name, string path, string alias)
    {
        Name = name;
        Path = path;
        Alias = alias;
    }

    /// <summary>Gets the video-input device name.</summary>
    public string Name { get; }
    /// <summary>Gets the host device path.</summary>
    public string Path { get; }
    /// <summary>Gets the device alias.</summary>
    public string Alias { get; }
}
