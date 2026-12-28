namespace VirtualBox.Runtime;

/// <summary>Individual process events accepted by IProcess.WaitForArray.</summary>
public enum VirtualBoxGuestProcessWaitForFlag
{
    None = 0,
    Start = 1,
    Terminate = 2,
    StandardInput = 4,
    StandardOutput = 8,
    StandardError = 16
}
