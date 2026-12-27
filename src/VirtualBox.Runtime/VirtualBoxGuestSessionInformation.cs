namespace VirtualBox.Runtime;

/// <summary>Immutable identity and status of an authenticated guest session.</summary>
public sealed class VirtualBoxGuestSessionInformation
{
    public VirtualBoxGuestSessionInformation(string user,string domain,string name,uint timeout,string status)
    {User=user??string.Empty;Domain=domain??string.Empty;Name=name??string.Empty;Timeout=timeout;Status=status??string.Empty;}
    public string User { get; }
    public string Domain { get; }
    public string Name { get; }
    public uint Timeout { get; }
    public string Status { get; }
}
