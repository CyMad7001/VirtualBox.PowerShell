using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Sets the directory where VirtualBox stores this machine's snapshots.</summary>
    /// <param name="snapshotFolder">An absolute or relative folder path, or an empty string to restore the default.</param>
    public void SetSnapshotFolder(string snapshotFolder)
    {
        if (snapshotFolder is null)
            throw new ArgumentNullException(nameof(snapshotFolder));

        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => mutable.SnapshotFolder(pointer), "IMachine.SnapshotFolder (6.1)"),
                mutable => MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => mutable.SnapshotFolder(pointer), "IMachine.SnapshotFolder (7.0)"),
                mutable => MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => mutable.SnapshotFolder(pointer), "IMachine.SnapshotFolder (7.1)"),
                mutable => MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => mutable.SnapshotFolder(pointer), "IMachine.SnapshotFolder (7.2)"));
            return;
        }

        var machineDispatch = GetDispatchContext(Adapter);

        switch (machineDispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => ((VirtualBox.Interop.V6_1_4.IMachine)machineDispatch.RawObject).SnapshotFolder(pointer), "IMachine.SnapshotFolder (6.1)");
                break;
            case "VirtualBox.Interop.V7_0_6":
                MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => ((VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject).SnapshotFolder(pointer), "IMachine.SnapshotFolder (7.0)");
                break;
            case "VirtualBox.Interop.V7_1_8":
                MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => ((VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject).SnapshotFolder(pointer), "IMachine.SnapshotFolder (7.1)");
                break;
            case "VirtualBox.Interop.V7_2_24":
                MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => ((VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject).SnapshotFolder(pointer), "IMachine.SnapshotFolder (7.2)");
                break;
            default:
                throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }
}
