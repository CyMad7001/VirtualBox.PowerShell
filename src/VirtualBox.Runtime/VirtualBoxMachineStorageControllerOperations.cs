using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Adds a storage controller to this machine.</summary>
    /// <remarks>Registered machines are write-locked and saved automatically. For an unregistered machine, call SaveSettings after configuring it.</remarks>
    public void AddStorageController(string name, VirtualBoxStorageBus bus)
    {
        ValidateStorageControllerName(name);
        if (!Enum.IsDefined(typeof(VirtualBoxStorageBus), bus))
            throw new ArgumentOutOfRangeException(nameof(bus), bus, "Unknown VirtualBox storage bus.");

        ExecuteMachineWriteOperation(
            mutable => VirtualBoxMachineStorageOperations.AddController(mutable, name, (VirtualBox.Interop.V6_1_4.StorageBus)(int)bus,
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr namePointer, VirtualBox.Interop.V6_1_4.StorageBus busValue, out IntPtr controllerPointer) =>
                    item.AddStorageController(namePointer, busValue, out controllerPointer),
                "IMachine.AddStorageController (6.1)"),
            mutable => VirtualBoxMachineStorageOperations.AddController(mutable, name, (VirtualBox.Interop.V7_0_6.StorageBus)(int)bus,
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr namePointer, VirtualBox.Interop.V7_0_6.StorageBus busValue, out IntPtr controllerPointer) =>
                    item.AddStorageController(namePointer, busValue, out controllerPointer),
                "IMachine.AddStorageController (7.0)"),
            mutable => VirtualBoxMachineStorageOperations.AddController(mutable, name, (VirtualBox.Interop.V7_1_8.StorageBus)(int)bus,
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr namePointer, VirtualBox.Interop.V7_1_8.StorageBus busValue, out IntPtr controllerPointer) =>
                    item.AddStorageController(namePointer, busValue, out controllerPointer),
                "IMachine.AddStorageController (7.1)"),
            mutable => VirtualBoxMachineStorageOperations.AddController(mutable, name, (VirtualBox.Interop.V7_2_24.StorageBus)(int)bus,
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr namePointer, VirtualBox.Interop.V7_2_24.StorageBus busValue, out IntPtr controllerPointer) =>
                    item.AddStorageController(namePointer, busValue, out controllerPointer),
                "IMachine.AddStorageController (7.2)"));
    }

    /// <summary>Removes a storage controller by name.</summary>
    /// <remarks>VirtualBox rejects removal while devices remain attached. Registered machines are write-locked and saved automatically.</remarks>
    public void RemoveStorageController(string name)
    {
        ValidateStorageControllerName(name);
        ExecuteMachineWriteOperation(
            mutable => VirtualBoxMachineStorageOperations.RemoveController(mutable, name, (item, pointer) => item.RemoveStorageController(pointer), "IMachine.RemoveStorageController (6.1)"),
            mutable => VirtualBoxMachineStorageOperations.RemoveController(mutable, name, (item, pointer) => item.RemoveStorageController(pointer), "IMachine.RemoveStorageController (7.0)"),
            mutable => VirtualBoxMachineStorageOperations.RemoveController(mutable, name, (item, pointer) => item.RemoveStorageController(pointer), "IMachine.RemoveStorageController (7.1)"),
            mutable => VirtualBoxMachineStorageOperations.RemoveController(mutable, name, (item, pointer) => item.RemoveStorageController(pointer), "IMachine.RemoveStorageController (7.2)"));
    }

    /// <summary>Sets the port count for a named storage controller.</summary>
    public void SetStorageControllerPortCount(string name, uint portCount)
    {
        ValidateStorageControllerName(name);
        if (portCount == 0)
            throw new ArgumentOutOfRangeException(nameof(portCount), "Storage controller port count must be at least one.");

        ExecuteMachineWriteOperation(
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, portCount,
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IStorageController>(pointer),
                (controller, value) => controller.PortCount(value), "IStorageController.PortCount (6.1)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, portCount,
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IStorageController>(pointer),
                (controller, value) => controller.PortCount(value), "IStorageController.PortCount (7.0)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, portCount,
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IStorageController>(pointer),
                (controller, value) => controller.PortCount(value), "IStorageController.PortCount (7.1)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, portCount,
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IStorageController>(pointer),
                (controller, value) => controller.PortCount(value), "IStorageController.PortCount (7.2)"));
    }

    /// <summary>Sets the controller implementation type for a named storage controller.</summary>
    public void SetStorageControllerType(string name, VirtualBoxStorageControllerType controllerType)
    {
        ValidateStorageControllerName(name);
        if (!Enum.IsDefined(typeof(VirtualBoxStorageControllerType), controllerType))
            throw new ArgumentOutOfRangeException(nameof(controllerType), controllerType, "Unknown VirtualBox storage controller type.");

        ExecuteMachineWriteOperation(
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, (VirtualBox.Interop.V6_1_4.StorageControllerType)(int)controllerType,
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IStorageController>(pointer),
                (controller, value) => controller.ControllerType(value), "IStorageController.ControllerType (6.1)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, (VirtualBox.Interop.V7_0_6.StorageControllerType)(int)controllerType,
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IStorageController>(pointer),
                (controller, value) => controller.ControllerType(value), "IStorageController.ControllerType (7.0)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, (VirtualBox.Interop.V7_1_8.StorageControllerType)(int)controllerType,
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IStorageController>(pointer),
                (controller, value) => controller.ControllerType(value), "IStorageController.ControllerType (7.1)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, (VirtualBox.Interop.V7_2_24.StorageControllerType)(int)controllerType,
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IStorageController>(pointer),
                (controller, value) => controller.ControllerType(value), "IStorageController.ControllerType (7.2)"));
    }

    /// <summary>Enables or disables the host I/O cache for a named storage controller.</summary>
    public void SetStorageControllerUseHostIOCache(string name, bool enabled)
    {
        ValidateStorageControllerName(name);
        ExecuteMachineWriteOperation(
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, enabled ? 1 : 0,
                (VirtualBox.Interop.V6_1_4.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IStorageController>(pointer),
                (controller, value) => controller.UseHostIOCache(value), "IStorageController.UseHostIOCache (6.1)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, enabled ? 1 : 0,
                (VirtualBox.Interop.V7_0_6.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IStorageController>(pointer),
                (controller, value) => controller.UseHostIOCache(value), "IStorageController.UseHostIOCache (7.0)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, enabled ? 1 : 0,
                (VirtualBox.Interop.V7_1_8.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IStorageController>(pointer),
                (controller, value) => controller.UseHostIOCache(value), "IStorageController.UseHostIOCache (7.1)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerProperty(mutable, name, enabled ? 1 : 0,
                (VirtualBox.Interop.V7_2_24.IMachine item, IntPtr pointer, out IntPtr controller) => item.GetStorageControllerByName(pointer, out controller),
                pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IStorageController>(pointer),
                (controller, value) => controller.UseHostIOCache(value), "IStorageController.UseHostIOCache (7.2)"));
    }

    /// <summary>Sets whether the named storage controller is considered bootable.</summary>
    public void SetStorageControllerBootable(string name, bool bootable)
    {
        ValidateStorageControllerName(name);
        ExecuteMachineWriteOperation(
            mutable => VirtualBoxMachineStorageOperations.SetControllerBootable(mutable, name, bootable, (item, pointer, value) => item.SetStorageControllerBootable(pointer, value), "IMachine.SetStorageControllerBootable (6.1)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerBootable(mutable, name, bootable, (item, pointer, value) => item.SetStorageControllerBootable(pointer, value), "IMachine.SetStorageControllerBootable (7.0)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerBootable(mutable, name, bootable, (item, pointer, value) => item.SetStorageControllerBootable(pointer, value), "IMachine.SetStorageControllerBootable (7.1)"),
            mutable => VirtualBoxMachineStorageOperations.SetControllerBootable(mutable, name, bootable, (item, pointer, value) => item.SetStorageControllerBootable(pointer, value), "IMachine.SetStorageControllerBootable (7.2)"));
    }

    private void ExecuteMachineWriteOperation(
        Action<VirtualBox.Interop.V6_1_4.IMachine> operation61,
        Action<VirtualBox.Interop.V7_0_6.IMachine> operation70,
        Action<VirtualBox.Interop.V7_1_8.IMachine> operation71,
        Action<VirtualBox.Interop.V7_2_24.IMachine> operation72)
    {
        if (IsRegistered)
        {
            ExecuteWrite(operation61, operation70, operation71, operation72);
            return;
        }

        var machineDispatch = GetDispatchContext(Adapter);

        switch (machineDispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": operation61(((VirtualBox.Interop.V6_1_4.IMachine)machineDispatch.RawObject)); break;
            case "VirtualBox.Interop.V7_0_6": operation70(((VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject)); break;
            case "VirtualBox.Interop.V7_1_8": operation71(((VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject)); break;
            case "VirtualBox.Interop.V7_2_24": operation72(((VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject)); break;
            default: throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
        }
    }

    private static void ValidateStorageControllerName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A storage controller name is required.", nameof(name));
    }
}
