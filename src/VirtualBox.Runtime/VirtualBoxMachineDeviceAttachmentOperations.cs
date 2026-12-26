using System;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Attaches a medium to a storage controller, or attaches an empty device when medium is null.</summary>
    /// <remarks>Registered machines are write-locked and saved automatically. For an unregistered machine, call SaveSettings after configuring it.</remarks>
    public void AttachDevice(
        string controllerName,
        int port,
        int device,
        VirtualBoxDeviceType deviceType,
        VirtualBoxMedium? medium = null)
    {
        ValidateStorageControllerName(controllerName);
        if (port < 0) throw new ArgumentOutOfRangeException(nameof(port));
        if (device < 0) throw new ArgumentOutOfRangeException(nameof(device));
        if (!Enum.IsDefined(typeof(VirtualBoxDeviceType), deviceType) || deviceType == VirtualBoxDeviceType.Null)
            throw new ArgumentOutOfRangeException(nameof(deviceType), deviceType, "Unknown VirtualBox device type.");

        ExecuteMachineWriteOperation(
            machine => AttachDeviceV61(machine, controllerName, port, device, deviceType, medium),
            machine => AttachDeviceV70(machine, controllerName, port, device, deviceType, medium),
            machine => AttachDeviceV71(machine, controllerName, port, device, deviceType, medium),
            machine => AttachDeviceV72(machine, controllerName, port, device, deviceType, medium));
    }

    /// <summary>Detaches a device from a storage controller.</summary>
    public void DetachDevice(string controllerName, int port, int device)
    {
        ValidateStorageControllerName(controllerName);
        if (port < 0) throw new ArgumentOutOfRangeException(nameof(port));
        if (device < 0) throw new ArgumentOutOfRangeException(nameof(device));

        ExecuteMachineWriteOperation(
            machine => DetachDeviceV61(machine, controllerName, port, device),
            machine => DetachDeviceV70(machine, controllerName, port, device),
            machine => DetachDeviceV71(machine, controllerName, port, device),
            machine => DetachDeviceV72(machine, controllerName, port, device));
    }

    private static void AttachDeviceV61(VirtualBox.Interop.V6_1_4.IMachine machine, string controllerName, int port, int device, VirtualBoxDeviceType deviceType, VirtualBoxMedium? medium)
    {
        using var nameHandle = BStrHandle.Allocate(controllerName);
        if (medium is null)
        {
            HResult.ThrowIfFailed(machine.AttachDeviceWithoutMedium(nameHandle.DangerousGetHandle(), port, device, (VirtualBox.Interop.V6_1_4.DeviceType)(int)deviceType), "IMachine.AttachDeviceWithoutMedium (6.1)");
            return;
        }
        if (medium.RawObject is not VirtualBox.Interop.V6_1_4.IMedium rawMedium)
            throw new ArgumentException("The medium belongs to a different VirtualBox release family.", nameof(medium));
        var mediumPointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V6_1_4.IMedium>(rawMedium);
        try
        {
            HResult.ThrowIfFailed(machine.AttachDevice(nameHandle.DangerousGetHandle(), port, device, (VirtualBox.Interop.V6_1_4.DeviceType)(int)deviceType, mediumPointer), "IMachine.AttachDevice (6.1)");
        }
        finally
        {
            Marshal.Release(mediumPointer);
        }
    }

    private static void AttachDeviceV70(VirtualBox.Interop.V7_0_6.IMachine machine, string controllerName, int port, int device, VirtualBoxDeviceType deviceType, VirtualBoxMedium? medium)
    {
        using var nameHandle = BStrHandle.Allocate(controllerName);
        if (medium is null)
        {
            HResult.ThrowIfFailed(machine.AttachDeviceWithoutMedium(nameHandle.DangerousGetHandle(), port, device, (VirtualBox.Interop.V7_0_6.DeviceType)(int)deviceType), "IMachine.AttachDeviceWithoutMedium (7.0)");
            return;
        }
        if (medium.RawObject is not VirtualBox.Interop.V7_0_6.IMedium rawMedium)
            throw new ArgumentException("The medium belongs to a different VirtualBox release family.", nameof(medium));
        var mediumPointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V7_0_6.IMedium>(rawMedium);
        try
        {
            HResult.ThrowIfFailed(machine.AttachDevice(nameHandle.DangerousGetHandle(), port, device, (VirtualBox.Interop.V7_0_6.DeviceType)(int)deviceType, mediumPointer), "IMachine.AttachDevice (7.0)");
        }
        finally
        {
            Marshal.Release(mediumPointer);
        }
    }

    private static void AttachDeviceV71(VirtualBox.Interop.V7_1_8.IMachine machine, string controllerName, int port, int device, VirtualBoxDeviceType deviceType, VirtualBoxMedium? medium)
    {
        using var nameHandle = BStrHandle.Allocate(controllerName);
        if (medium is null)
        {
            HResult.ThrowIfFailed(machine.AttachDeviceWithoutMedium(nameHandle.DangerousGetHandle(), port, device, (VirtualBox.Interop.V7_1_8.DeviceType)(int)deviceType), "IMachine.AttachDeviceWithoutMedium (7.1)");
            return;
        }
        if (medium.RawObject is not VirtualBox.Interop.V7_1_8.IMedium rawMedium)
            throw new ArgumentException("The medium belongs to a different VirtualBox release family.", nameof(medium));
        var mediumPointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V7_1_8.IMedium>(rawMedium);
        try
        {
            HResult.ThrowIfFailed(machine.AttachDevice(nameHandle.DangerousGetHandle(), port, device, (VirtualBox.Interop.V7_1_8.DeviceType)(int)deviceType, mediumPointer), "IMachine.AttachDevice (7.1)");
        }
        finally
        {
            Marshal.Release(mediumPointer);
        }
    }

    private static void AttachDeviceV72(VirtualBox.Interop.V7_2_24.IMachine machine, string controllerName, int port, int device, VirtualBoxDeviceType deviceType, VirtualBoxMedium? medium)
    {
        using var nameHandle = BStrHandle.Allocate(controllerName);
        if (medium is null)
        {
            HResult.ThrowIfFailed(machine.AttachDeviceWithoutMedium(nameHandle.DangerousGetHandle(), port, device, (VirtualBox.Interop.V7_2_24.DeviceType)(int)deviceType), "IMachine.AttachDeviceWithoutMedium (7.2)");
            return;
        }
        if (medium.RawObject is not VirtualBox.Interop.V7_2_24.IMedium rawMedium)
            throw new ArgumentException("The medium belongs to a different VirtualBox release family.", nameof(medium));
        var mediumPointer = ComObjectMarshaller.GetInterfacePointer<VirtualBox.Interop.V7_2_24.IMedium>(rawMedium);
        try
        {
            HResult.ThrowIfFailed(machine.AttachDevice(nameHandle.DangerousGetHandle(), port, device, (VirtualBox.Interop.V7_2_24.DeviceType)(int)deviceType, mediumPointer), "IMachine.AttachDevice (7.2)");
        }
        finally
        {
            Marshal.Release(mediumPointer);
        }
    }

    private static void DetachDeviceV61(VirtualBox.Interop.V6_1_4.IMachine machine, string controllerName, int port, int device)
    {
        using var nameHandle = BStrHandle.Allocate(controllerName);
        HResult.ThrowIfFailed(machine.DetachDevice(nameHandle.DangerousGetHandle(), port, device), "IMachine.DetachDevice (6.1)");
    }

    private static void DetachDeviceV70(VirtualBox.Interop.V7_0_6.IMachine machine, string controllerName, int port, int device)
    {
        using var nameHandle = BStrHandle.Allocate(controllerName);
        HResult.ThrowIfFailed(machine.DetachDevice(nameHandle.DangerousGetHandle(), port, device), "IMachine.DetachDevice (7.0)");
    }

    private static void DetachDeviceV71(VirtualBox.Interop.V7_1_8.IMachine machine, string controllerName, int port, int device)
    {
        using var nameHandle = BStrHandle.Allocate(controllerName);
        HResult.ThrowIfFailed(machine.DetachDevice(nameHandle.DangerousGetHandle(), port, device), "IMachine.DetachDevice (7.1)");
    }

    private static void DetachDeviceV72(VirtualBox.Interop.V7_2_24.IMachine machine, string controllerName, int port, int device)
    {
        using var nameHandle = BStrHandle.Allocate(controllerName);
        HResult.ThrowIfFailed(machine.DetachDevice(nameHandle.DangerousGetHandle(), port, device), "IMachine.DetachDevice (7.2)");
    }
}
