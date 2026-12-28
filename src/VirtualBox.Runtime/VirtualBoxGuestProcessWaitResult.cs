namespace VirtualBox.Runtime;

/// <summary>Result returned by IProcess.WaitFor and IProcess.WaitForArray.</summary>
public enum VirtualBoxGuestProcessWaitResult
{
    None = 0,
    Start = 1,
    Terminate = 2,
    Status = 3,
    Error = 4,
    Timeout = 5,
    StandardInput = 6,
    StandardOutput = 7,
    StandardError = 8,
    WaitFlagNotSupported = 9
}
