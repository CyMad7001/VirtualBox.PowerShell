using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Creates or updates a machine-level shared folder.</summary>
    /// <remarks>Registered machines are write-locked and saved automatically. For an unregistered machine, call SaveSettings after configuring it. This configures a machine-level share; runtime-only shares belong to the running console API.</remarks>
    public void CreateSharedFolder(string name, string hostPath, bool writable = true, bool autoMount = false, string autoMountPoint = "")
    {
        ValidateSharedFolderName(name);
        if (hostPath is null) throw new ArgumentNullException(nameof(hostPath));
        if (string.IsNullOrWhiteSpace(hostPath)) throw new ArgumentException("A shared-folder host path is required.", nameof(hostPath));
        if (autoMountPoint is null) throw new ArgumentNullException(nameof(autoMountPoint));

        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => Create(mutable, name, hostPath, writable, autoMount, autoMountPoint, (item, n, path, write, mount, point) => item.CreateSharedFolder(n, path, write, mount, point), "IMachine.CreateSharedFolder (6.1)"),
                mutable => Create(mutable, name, hostPath, writable, autoMount, autoMountPoint, (item, n, path, write, mount, point) => item.CreateSharedFolder(n, path, write, mount, point), "IMachine.CreateSharedFolder (7.0)"),
                mutable => Create(mutable, name, hostPath, writable, autoMount, autoMountPoint, (item, n, path, write, mount, point) => item.CreateSharedFolder(n, path, write, mount, point), "IMachine.CreateSharedFolder (7.1)"),
                mutable => Create(mutable, name, hostPath, writable, autoMount, autoMountPoint, (item, n, path, write, mount, point) => item.CreateSharedFolder(n, path, write, mount, point), "IMachine.CreateSharedFolder (7.2)"));
            return;
        }

        var machineDispatch = GetDispatchContext(Adapter);

        switch (machineDispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                Create(((VirtualBox.Interop.V6_1_4.IMachine)machineDispatch.RawObject), name, hostPath, writable, autoMount, autoMountPoint, (item, n, path, write, mount, point) => item.CreateSharedFolder(n, path, write, mount, point), "IMachine.CreateSharedFolder (6.1)");
                break;
            case "VirtualBox.Interop.V7_0_6":
                Create(((VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject), name, hostPath, writable, autoMount, autoMountPoint, (item, n, path, write, mount, point) => item.CreateSharedFolder(n, path, write, mount, point), "IMachine.CreateSharedFolder (7.0)");
                break;
            case "VirtualBox.Interop.V7_1_8":
                Create(((VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject), name, hostPath, writable, autoMount, autoMountPoint, (item, n, path, write, mount, point) => item.CreateSharedFolder(n, path, write, mount, point), "IMachine.CreateSharedFolder (7.1)");
                break;
            case "VirtualBox.Interop.V7_2_24":
                Create(((VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject), name, hostPath, writable, autoMount, autoMountPoint, (item, n, path, write, mount, point) => item.CreateSharedFolder(n, path, write, mount, point), "IMachine.CreateSharedFolder (7.2)");
                break;
            default:
                throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }

    /// <summary>Removes a machine-level shared folder by name.</summary>
    /// <remarks>Registered machines are write-locked and saved automatically.</remarks>
    public void RemoveSharedFolder(string name)
    {
        ValidateSharedFolderName(name);
        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => Remove(mutable, name, (item, n) => item.RemoveSharedFolder(n), "IMachine.RemoveSharedFolder (6.1)"),
                mutable => Remove(mutable, name, (item, n) => item.RemoveSharedFolder(n), "IMachine.RemoveSharedFolder (7.0)"),
                mutable => Remove(mutable, name, (item, n) => item.RemoveSharedFolder(n), "IMachine.RemoveSharedFolder (7.1)"),
                mutable => Remove(mutable, name, (item, n) => item.RemoveSharedFolder(n), "IMachine.RemoveSharedFolder (7.2)"));
            return;
        }

        var machineDispatch = GetDispatchContext(Adapter);

        switch (machineDispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                Remove(((VirtualBox.Interop.V6_1_4.IMachine)machineDispatch.RawObject), name, (item, n) => item.RemoveSharedFolder(n), "IMachine.RemoveSharedFolder (6.1)");
                break;
            case "VirtualBox.Interop.V7_0_6":
                Remove(((VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject), name, (item, n) => item.RemoveSharedFolder(n), "IMachine.RemoveSharedFolder (7.0)");
                break;
            case "VirtualBox.Interop.V7_1_8":
                Remove(((VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject), name, (item, n) => item.RemoveSharedFolder(n), "IMachine.RemoveSharedFolder (7.1)");
                break;
            case "VirtualBox.Interop.V7_2_24":
                Remove(((VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject), name, (item, n) => item.RemoveSharedFolder(n), "IMachine.RemoveSharedFolder (7.2)");
                break;
            default:
                throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }

    private static void ValidateSharedFolderName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A shared-folder name is required.", nameof(name));
    }

    private static void Create<TMachine>(TMachine machine, string name, string hostPath, bool writable, bool autoMount, string autoMountPoint,
        Func<TMachine, IntPtr, IntPtr, int, int, IntPtr, int> create, string operation)
    {
        using var nameHandle = BStrHandle.Allocate(name);
        using var pathHandle = BStrHandle.Allocate(hostPath);
        using var mountPointHandle = BStrHandle.Allocate(autoMountPoint);
        HResult.ThrowIfFailed(create(machine, nameHandle.DangerousGetHandle(), pathHandle.DangerousGetHandle(), writable ? 1 : 0, autoMount ? 1 : 0, mountPointHandle.DangerousGetHandle()), operation);
    }

    private static void Remove<TMachine>(TMachine machine, string name, Func<TMachine, IntPtr, int> remove, string operation)
    {
        using var nameHandle = BStrHandle.Allocate(name);
        HResult.ThrowIfFailed(remove(machine, nameHandle.DangerousGetHandle()), operation);
    }
}
