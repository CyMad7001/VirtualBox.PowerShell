namespace VirtualBox.Runtime;

/// <summary>Immutable metadata describing an installed VirtualBox extension pack.</summary>
public sealed class VirtualBoxExtensionPack
{
    public VirtualBoxExtensionPack(string name, string description, string version, uint revision,
        string edition, bool usable, string whyUnusable)
    {
        Name = name ?? string.Empty;
        Description = description ?? string.Empty;
        Version = version ?? string.Empty;
        Revision = revision;
        Edition = edition ?? string.Empty;
        Usable = usable;
        WhyUnusable = whyUnusable ?? string.Empty;
    }

    public string Name { get; }
    public string Description { get; }
    public string Version { get; }
    public uint Revision { get; }
    public string Edition { get; }
    public bool Usable { get; }
    public string WhyUnusable { get; }
}
