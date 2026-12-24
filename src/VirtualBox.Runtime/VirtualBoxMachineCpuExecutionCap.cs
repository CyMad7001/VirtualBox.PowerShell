using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>
    /// Sets the maximum percentage of host CPU execution time available to the guest.
    /// </summary>
    /// <param name="cpuExecutionCap">A percentage from 1 through 100.</param>
    /// <remarks>
    /// VirtualBox may reject the change when the machine is in a state that does not
    /// permit configuration updates. Call <see cref="SaveSettings"/> after batching
    /// changes with other machine settings.
    /// </remarks>
    public void SetCPUExecutionCap(uint cpuExecutionCap)
    {
        if (cpuExecutionCap is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cpuExecutionCap),
                cpuExecutionCap,
                "CPU execution cap must be between 1 and 100 percent.");
        }

        switch (Adapter.RawObject)
        {
            case VirtualBox.Interop.V6_1_4.IMachine machine61:
                MachineRuntimeOperations.SetUIntProperty(
                    cpuExecutionCap,
                    value => machine61.CPUExecutionCap(value),
                    "IMachine.CPUExecutionCap (6.1)");
                break;
            case VirtualBox.Interop.V7_0_6.IMachine machine70:
                MachineRuntimeOperations.SetUIntProperty(
                    cpuExecutionCap,
                    value => machine70.CPUExecutionCap(value),
                    "IMachine.CPUExecutionCap (7.0)");
                break;
            case VirtualBox.Interop.V7_1_8.IMachine machine71:
                MachineRuntimeOperations.SetUIntProperty(
                    cpuExecutionCap,
                    value => machine71.CPUExecutionCap(value),
                    "IMachine.CPUExecutionCap (7.1)");
                break;
            case VirtualBox.Interop.V7_2_24.IMachine machine72:
                MachineRuntimeOperations.SetUIntProperty(
                    cpuExecutionCap,
                    value => machine72.CPUExecutionCap(value),
                    "IMachine.CPUExecutionCap (7.2)");
                break;
            default:
                throw new NotSupportedException(
                    "The machine COM interface does not match a supported VirtualBox release family.");
        }
    }
}
