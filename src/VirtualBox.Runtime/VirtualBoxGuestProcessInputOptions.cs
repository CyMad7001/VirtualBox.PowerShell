using System;

namespace VirtualBox.Runtime;

/// <summary>Flags accepted by IProcess.Write for guest standard input.</summary>
[Flags]
public enum VirtualBoxGuestProcessInputOptions
{
    None = 0,
    EndOfFile = 1
}
