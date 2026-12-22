using System;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

/// <summary>
/// Maps a release-specific MachineState enum name into the stable runtime enum.
/// VirtualBox 6.1 and 7.x use different numeric values for some states, so the
/// underlying integer must never be cast directly between release families.
/// </summary>
internal static class MachineStateCompatibilityMapper
{
    public static MachineState FromReleaseName(string stateName)
    {
        if (string.IsNullOrWhiteSpace(stateName))
            throw new ArgumentException("A machine state name is required.", nameof(stateName));

        if (!Enum.TryParse(stateName, ignoreCase: false, out MachineState state) ||
            !Enum.IsDefined(typeof(MachineState), state) ||
            Array.IndexOf(Enum.GetNames(typeof(MachineState)), stateName) < 0)
        {
            throw new NotSupportedException(
                $"The VirtualBox machine state '{stateName}' is not represented by the runtime state contract.");
        }

        return state;
    }
}
