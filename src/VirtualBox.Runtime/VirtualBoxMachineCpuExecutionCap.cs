using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Sets the maximum percentage of host CPU execution time available to the guest.</summary>
    /// <param name="cpuExecutionCap">A percentage from 1 through 100.</param>
    public void SetCPUExecutionCap(uint cpuExecutionCap)
    {
        if (cpuExecutionCap is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(cpuExecutionCap), cpuExecutionCap, "CPU execution cap must be between 1 and 100 percent.");

        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => MachineRuntimeOperations.SetUIntProperty(cpuExecutionCap, value => mutable.CPUExecutionCap(value), "IMachine.CPUExecutionCap (6.1)"),
                mutable => MachineRuntimeOperations.SetUIntProperty(cpuExecutionCap, value => mutable.CPUExecutionCap(value), "IMachine.CPUExecutionCap (7.0)"),
                mutable => MachineRuntimeOperations.SetUIntProperty(cpuExecutionCap, value => mutable.CPUExecutionCap(value), "IMachine.CPUExecutionCap (7.1)"),
                mutable => MachineRuntimeOperations.SetUIntProperty(cpuExecutionCap, value => mutable.CPUExecutionCap(value), "IMachine.CPUExecutionCap (7.2)"));
            return;
        }

        switch (Adapter.RawObject)
        {
            case VirtualBox.Interop.V6_1_4.IMachine machine61:
                MachineRuntimeOperations.SetUIntProperty(cpuExecutionCap, value => machine61.CPUExecutionCap(value), "IMachine.CPUExecutionCap (6.1)");
                break;
            case VirtualBox.Interop.V7_0_6.IMachine machine70:
                MachineRuntimeOperations.SetUIntProperty(cpuExecutionCap, value => machine70.CPUExecutionCap(value), "IMachine.CPUExecutionCap (7.0)");
                break;
            case VirtualBox.Interop.V7_1_8.IMachine machine71:
                MachineRuntimeOperations.SetUIntProperty(cpuExecutionCap, value => machine71.CPUExecutionCap(value), "IMachine.CPUExecutionCap (7.1)");
                break;
            case VirtualBox.Interop.V7_2_24.IMachine machine72:
                MachineRuntimeOperations.SetUIntProperty(cpuExecutionCap, value => machine72.CPUExecutionCap(value), "IMachine.CPUExecutionCap (7.2)");
                break;
            default:
                throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }
}
