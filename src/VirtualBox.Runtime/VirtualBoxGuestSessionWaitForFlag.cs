namespace VirtualBox.Runtime;

/// <summary>Individual guest-session events accepted by IGuestSession.WaitForArray.</summary>
public enum VirtualBoxGuestSessionWaitForFlag
{
    None = 0,
    Start = 1,
    Terminate = 2,
    Status = 4
}
