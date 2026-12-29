namespace VirtualBox.Runtime;

/// <summary>Immutable identity information for a file handle in the remote guest-session collection.</summary>
public sealed class VirtualBoxGuestFileHandleInformation
{
    internal VirtualBoxGuestFileHandleInformation(uint id, string filename)
    {
        if (id == 0) throw new System.ArgumentOutOfRangeException(nameof(id));
        Id = id;
        Filename = filename ?? throw new System.ArgumentNullException(nameof(filename));
    }

    /// <summary>The VirtualBox guest file identifier.</summary>
    public uint Id { get; }

    /// <summary>The guest-side filename associated with the open file handle.</summary>
    public string Filename { get; }
}
