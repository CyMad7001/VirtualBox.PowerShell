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

        switch (Adapter.RawObject)
        {
            case VirtualBox.Interop.V6_1_4.IMachine machine61:
                MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => machine61.SnapshotFolder(pointer), "IMachine.SnapshotFolder (6.1)");
                break;
            case VirtualBox.Interop.V7_0_6.IMachine machine70:
                MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => machine70.SnapshotFolder(pointer), "IMachine.SnapshotFolder (7.0)");
                break;
            case VirtualBox.Interop.V7_1_8.IMachine machine71:
                MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => machine71.SnapshotFolder(pointer), "IMachine.SnapshotFolder (7.1)");
                break;
            case VirtualBox.Interop.V7_2_24.IMachine machine72:
                MachineRuntimeOperations.SetBstrProperty(snapshotFolder, pointer => machine72.SnapshotFolder(pointer), "IMachine.SnapshotFolder (7.2)");
                break;
            default:
                throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }
}
