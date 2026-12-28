namespace VirtualBox.Runtime;

/// <summary>Result returned by IGuestSession.WaitFor and IGuestSession.WaitForArray.</summary>
public enum VirtualBoxGuestSessionWaitResult
{
    None = 0,
    Start = 1,
    Terminate = 2,
    Status = 3,
    Error = 4,
    Timeout = 5,
    WaitFlagNotSupported = 6
}
