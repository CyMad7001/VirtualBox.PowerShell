namespace VirtualBox.Runtime;

/// <summary>Access granted when opening a guest file.</summary>
public enum VirtualBoxGuestFileAccessMode
{
    ReadOnly = 1,
    WriteOnly = 2,
    ReadWrite = 3,
    AppendOnly = 4,
    AppendRead = 5
}
