using System;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

internal static class VirtualBoxMachineStorageOperations
{
    internal delegate int AddControllerDelegate<TMachine, TBus>(
        TMachine machine, IntPtr name, TBus bus, out IntPtr controller);

    internal delegate int GetControllerDelegate<TMachine>(
        TMachine machine, IntPtr name, out IntPtr controller);

    internal static void AddController<TMachine, TBus>(
        TMachine machine, string name, TBus bus,
        AddControllerDelegate<TMachine, TBus> add, string operation)
    {
        using var nameHandle = BStrHandle.Allocate(name);
        var result = add(machine, nameHandle.DangerousGetHandle(), bus, out var controllerPointer);
        try
        {
            HResult.ThrowIfFailed(result, operation);
            if (controllerPointer == IntPtr.Zero)
                throw new InvalidOperationException(operation + " succeeded without returning an IStorageController interface.");
        }
        finally
        {
            if (controllerPointer != IntPtr.Zero)
                Marshal.Release(controllerPointer);
        }
    }

    internal static void RemoveController<TMachine>(
        TMachine machine, string name, Func<TMachine, IntPtr, int> remove, string operation)
    {
        using var nameHandle = BStrHandle.Allocate(name);
        HResult.ThrowIfFailed(remove(machine, nameHandle.DangerousGetHandle()), operation);
    }

    internal static void SetControllerBootable<TMachine>(
        TMachine machine, string name, bool bootable,
        Func<TMachine, IntPtr, int, int> setter, string operation)
    {
        using var nameHandle = BStrHandle.Allocate(name);
        HResult.ThrowIfFailed(setter(machine, nameHandle.DangerousGetHandle(), bootable ? 1 : 0), operation);
    }

    internal static void SetControllerProperty<TMachine, TController, TValue>(
        TMachine machine,
        string name,
        TValue value,
        GetControllerDelegate<TMachine> getController,
        Func<IntPtr, TController> createController,
        Func<TController, TValue, int> setter,
        string operation)
        where TController : class
    {
        using var nameHandle = BStrHandle.Allocate(name);
        var getResult = getController(machine, nameHandle.DangerousGetHandle(), out var controllerPointer);
        if (getResult < 0)
        {
            if (controllerPointer != IntPtr.Zero)
                Marshal.Release(controllerPointer);
            HResult.ThrowIfFailed(getResult, "IMachine.GetStorageControllerByName");
        }

        if (controllerPointer == IntPtr.Zero)
            throw new InvalidOperationException("IMachine.GetStorageControllerByName succeeded without returning an IStorageController interface.");

        var controller = createController(controllerPointer);
        try
        {
            HResult.ThrowIfFailed(setter(controller, value), operation);
        }
        finally
        {
            ComObjectMarshaller.Release(controller);
        }
    }
}
