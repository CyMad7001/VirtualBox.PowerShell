namespace VirtualBox.Runtime;

/// <summary>Represents the VirtualBox Guest Control status of a guest process.</summary>
/// <remarks>Values are identical in the VirtualBox 6.1.4, 7.0.6, 7.1.8 and 7.2.24 Main API contracts.</remarks>
public enum VirtualBoxGuestProcessStatus
{
    Undefined = 0,
    Starting = 10,
    Started = 100,
    Paused = 110,
    Terminating = 480,
    TerminatedNormally = 500,
    TerminatedSignal = 510,
    TerminatedAbnormally = 511,
    TimedOutKilled = 512,
    TimedOutAbnormally = 513,
    Down = 600,
    Error = 800
}
