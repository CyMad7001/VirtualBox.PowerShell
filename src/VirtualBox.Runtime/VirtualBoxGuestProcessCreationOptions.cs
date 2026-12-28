using System;

namespace VirtualBox.Runtime;

/// <summary>Controls how a process is created by the VirtualBox Guest Control API.</summary>
[Flags]
public enum VirtualBoxGuestProcessCreationOptions : uint
{
    /// <summary>Use the Guest Control API defaults.</summary>
    None = 0,
    /// <summary>Return after the guest process has started instead of waiting for its initial completion state.</summary>
    WaitForProcessStartOnly = 1,
    /// <summary>Ignore orphaned guest processes when applying Guest Control process tracking.</summary>
    IgnoreOrphanedProcesses = 2,
    /// <summary>Start the guest process without displaying a window.</summary>
    Hidden = 4,
    /// <summary>Load the guest user's profile when starting the process.</summary>
    Profile = 8,
    /// <summary>Enable waiting for standard output data.</summary>
    WaitForStandardOutput = 16,
    /// <summary>Enable waiting for standard error data.</summary>
    WaitForStandardError = 32,
    /// <summary>Expand environment variables in process arguments.</summary>
    ExpandArguments = 64,
    /// <summary>Pass arguments without applying the Guest Control quoting transformation.</summary>
    UnquotedArguments = 128
}
