using System;

namespace VirtualBox.Runtime;

/// <summary>Requests guest process output pipes when creating a process.</summary>
[Flags]
public enum VirtualBoxGuestProcessOutputOptions
{
    None = 0,
    CaptureStandardOutput = 16,
    CaptureStandardError = 32
}
