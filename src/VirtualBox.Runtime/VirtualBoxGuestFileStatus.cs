namespace VirtualBox.Runtime;

/// <summary>Lifecycle status reported by an open VirtualBox guest-file handle.</summary>
public enum VirtualBoxGuestFileStatus
{
    Undefined = 0,
    Opening = 10,
    Open = 100,
    Closing = 150,
    Closed = 200,
    Down = 600,
    Error = 800
}
