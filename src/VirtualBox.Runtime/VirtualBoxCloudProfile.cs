namespace VirtualBox.Runtime;

/// <summary>Immutable identity metadata for a VirtualBox cloud profile.</summary>
public sealed class VirtualBoxCloudProfile
{
    public VirtualBoxCloudProfile(string name, string providerId)
    {
        Name = name ?? string.Empty;
        ProviderId = providerId ?? string.Empty;
    }

    public string Name { get; }
    public string ProviderId { get; }
}
