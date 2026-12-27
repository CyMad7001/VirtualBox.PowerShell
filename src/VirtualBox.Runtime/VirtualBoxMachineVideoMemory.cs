using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Gets the configured virtual video memory size in megabytes.</summary>
    public uint VRAMSize
    {
        get
        {
            var machineDispatch = GetDispatchContext(Adapter);
            switch (machineDispatch.InteropNamespace)
            {
                case "VirtualBox.Interop.V6_1_4":
                {
                    var machine = (VirtualBox.Interop.V6_1_4.IMachine)machineDispatch.RawObject;
                    var result = machine.VRAMSize(out var value);
                    return ReadVRAMSize(result, value, "IMachine.VRAMSize (6.1)");
                }
                case "VirtualBox.Interop.V7_0_6":
                {
                    var machine = (VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject;
                    var result = machine.VRAMSize(out var value);
                    return ReadVRAMSize(result, value, "IMachine.VRAMSize (7.0)");
                }
                case "VirtualBox.Interop.V7_1_8":
                {
                    var machine = (VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject;
                    var result = machine.VRAMSize(out var value);
                    return ReadVRAMSize(result, value, "IMachine.VRAMSize (7.1)");
                }
                case "VirtualBox.Interop.V7_2_24":
                {
                    var machine = (VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject;
                    var result = machine.VRAMSize(out var value);
                    return ReadVRAMSize(result, value, "IMachine.VRAMSize (7.2)");
                }
                default:
                    throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
            }
        }
    }

    /// <summary>Changes the configured virtual video memory size in megabytes. Call <see cref="SaveSettings"/> to persist the change.</summary>
    /// <param name="vramSizeMb">The virtual video memory size in megabytes; must be greater than zero. VirtualBox validates the release- and host-specific maximum.</param>
    public void SetVRAMSize(uint vramSizeMb)
    {
        if (vramSizeMb == 0)
            throw new ArgumentOutOfRangeException(nameof(vramSizeMb), "Video memory size must be at least one megabyte.");

        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => MachineRuntimeOperations.SetUIntProperty(vramSizeMb, value => mutable.VRAMSize(value), "IMachine.VRAMSize (6.1)"),
                mutable => MachineRuntimeOperations.SetUIntProperty(vramSizeMb, value => mutable.VRAMSize(value), "IMachine.VRAMSize (7.0)"),
                mutable => MachineRuntimeOperations.SetUIntProperty(vramSizeMb, value => mutable.VRAMSize(value), "IMachine.VRAMSize (7.1)"),
                mutable => MachineRuntimeOperations.SetUIntProperty(vramSizeMb, value => mutable.VRAMSize(value), "IMachine.VRAMSize (7.2)"));
            return;
        }

        var dispatch = GetDispatchContext(Adapter);
        switch (dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                MachineRuntimeOperations.SetUIntProperty(vramSizeMb, value => ((VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject).VRAMSize(value), "IMachine.VRAMSize (6.1)");
                break;
            case "VirtualBox.Interop.V7_0_6":
                MachineRuntimeOperations.SetUIntProperty(vramSizeMb, value => ((VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject).VRAMSize(value), "IMachine.VRAMSize (7.0)");
                break;
            case "VirtualBox.Interop.V7_1_8":
                MachineRuntimeOperations.SetUIntProperty(vramSizeMb, value => ((VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject).VRAMSize(value), "IMachine.VRAMSize (7.1)");
                break;
            case "VirtualBox.Interop.V7_2_24":
                MachineRuntimeOperations.SetUIntProperty(vramSizeMb, value => ((VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject).VRAMSize(value), "IMachine.VRAMSize (7.2)");
                break;
            default:
                throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    private static uint ReadVRAMSize(int resultCode, uint value, string operation)
    {
        HResult.ThrowIfFailed(resultCode, operation);
        return value;
    }
}
