using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Adds a USB controller and returns an independently owned, release-matched COM interface lease.</summary>
    /// <typeparam name="TInterface">A generated COM interface implemented by the USB controller, normally IUSBController.</typeparam>
    /// <remarks>Registered machines are write-locked and saved automatically. For an unregistered machine, call SaveSettings before registering it. Dispose the returned lease.</remarks>
    public ComObjectLease<TInterface> AddUsbControllerInterface<TInterface>(string name, VirtualBoxUsbControllerType type)
        where TInterface : class
    {
        ValidateUsbControllerName(name);
        if (!Enum.IsDefined(typeof(VirtualBoxUsbControllerType), type))
            throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown VirtualBox USB controller type.");
        ValidateUsbControllerInterfaceType<TInterface>();
        if (!string.Equals(typeof(TInterface).Namespace, InteropNamespace, StringComparison.Ordinal))
            throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this machine.", nameof(TInterface));

        ComObjectLease<TInterface>? lease = null;
        try
        {
            ExecuteMachineWriteOperation(
                machine =>
                {
                    using var nameHandle = BStrHandle.Allocate(name);
                    var result = machine.AddUSBController(nameHandle.DangerousGetHandle(), (VirtualBox.Interop.V6_1_4.USBControllerType)(int)type, out var pointer);
                    lease = CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.AddUSBController (6.1)");
                },
                machine =>
                {
                    using var nameHandle = BStrHandle.Allocate(name);
                    var result = machine.AddUSBController(nameHandle.DangerousGetHandle(), (VirtualBox.Interop.V7_0_6.USBControllerType)(int)type, out var pointer);
                    lease = CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.AddUSBController (7.0)");
                },
                machine =>
                {
                    using var nameHandle = BStrHandle.Allocate(name);
                    var result = machine.AddUSBController(nameHandle.DangerousGetHandle(), (VirtualBox.Interop.V7_1_8.USBControllerType)(int)type, out var pointer);
                    lease = CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.AddUSBController (7.1)");
                },
                machine =>
                {
                    using var nameHandle = BStrHandle.Allocate(name);
                    var result = machine.AddUSBController(nameHandle.DangerousGetHandle(), (VirtualBox.Interop.V7_2_24.USBControllerType)(int)type, out var pointer);
                    lease = CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.AddUSBController (7.2)");
                });

            return lease ?? throw new InvalidOperationException("Adding a USB controller did not return a COM interface lease.");
        }
        catch
        {
            lease?.Dispose();
            throw;
        }
    }

    /// <summary>Gets an independently owned, release-matched COM interface lease for a USB controller by name.</summary>
    /// <typeparam name="TInterface">A generated COM interface implemented by the USB controller, normally IUSBController.</typeparam>
    /// <remarks>The requested interface must belong to the same generated release namespace as this machine. Dispose the returned lease.</remarks>
    public ComObjectLease<TInterface> GetUsbControllerInterface<TInterface>(string name) where TInterface : class
    {
        ValidateUsbControllerName(name);
        ValidateUsbControllerInterfaceType<TInterface>();

        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));
            var interopNamespace = InteropNamespace;
            if (!string.Equals(typeof(TInterface).Namespace, interopNamespace, StringComparison.Ordinal))
                throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this machine.", nameof(TInterface));

            using var nameHandle = BStrHandle.Allocate(name);
            var namePointer = nameHandle.DangerousGetHandle();
            int result;
            IntPtr pointer;
            switch (interopNamespace)
            {
                case "VirtualBox.Interop.V6_1_4":
                    result = ((VirtualBox.Interop.V6_1_4.IMachine)adapter.RawObject).GetUSBControllerByName(namePointer, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetUSBControllerByName (6.1)");
                case "VirtualBox.Interop.V7_0_6":
                    result = ((VirtualBox.Interop.V7_0_6.IMachine)adapter.RawObject).GetUSBControllerByName(namePointer, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetUSBControllerByName (7.0)");
                case "VirtualBox.Interop.V7_1_8":
                    result = ((VirtualBox.Interop.V7_1_8.IMachine)adapter.RawObject).GetUSBControllerByName(namePointer, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetUSBControllerByName (7.1)");
                case "VirtualBox.Interop.V7_2_24":
                    result = ((VirtualBox.Interop.V7_2_24.IMachine)adapter.RawObject).GetUSBControllerByName(namePointer, out pointer);
                    return CreateOwnedInterfaceLease<TInterface>(result, pointer, "IMachine.GetUSBControllerByName (7.2)");
                default:
                    throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
            }
        }
    }

    /// <summary>Gets the number of USB controllers of the specified type.</summary>
    public uint GetUsbControllerCountByType(VirtualBoxUsbControllerType type)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxUsbControllerType), type))
            throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown VirtualBox USB controller type.");

        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxMachine));
            switch (adapter.RawObject)
            {
                case VirtualBox.Interop.V6_1_4.IMachine machine61:
                {
                    var result = machine61.GetUSBControllerCountByType((VirtualBox.Interop.V6_1_4.USBControllerType)(int)type, out var count);
                    HResult.ThrowIfFailed(result, "IMachine.GetUSBControllerCountByType (6.1)");
                    return count;
                }
                case VirtualBox.Interop.V7_0_6.IMachine machine70:
                {
                    var result = machine70.GetUSBControllerCountByType((VirtualBox.Interop.V7_0_6.USBControllerType)(int)type, out var count);
                    HResult.ThrowIfFailed(result, "IMachine.GetUSBControllerCountByType (7.0)");
                    return count;
                }
                case VirtualBox.Interop.V7_1_8.IMachine machine71:
                {
                    var result = machine71.GetUSBControllerCountByType((VirtualBox.Interop.V7_1_8.USBControllerType)(int)type, out var count);
                    HResult.ThrowIfFailed(result, "IMachine.GetUSBControllerCountByType (7.1)");
                    return count;
                }
                case VirtualBox.Interop.V7_2_24.IMachine machine72:
                {
                    var result = machine72.GetUSBControllerCountByType((VirtualBox.Interop.V7_2_24.USBControllerType)(int)type, out var count);
                    HResult.ThrowIfFailed(result, "IMachine.GetUSBControllerCountByType (7.2)");
                    return count;
                }
                default:
                    throw new NotSupportedException("The machine COM interface does not match a supported VirtualBox release family.");
            }
        }
    }

    /// <summary>Removes a USB controller by name.</summary>
    /// <remarks>Registered machines are write-locked and saved automatically.</remarks>
    public void RemoveUsbController(string name)
    {
        ValidateUsbControllerName(name);
        ExecuteMachineWriteOperation(
            machine => { using var handle = BStrHandle.Allocate(name); HResult.ThrowIfFailed(machine.RemoveUSBController(handle.DangerousGetHandle()), "IMachine.RemoveUSBController (6.1)"); },
            machine => { using var handle = BStrHandle.Allocate(name); HResult.ThrowIfFailed(machine.RemoveUSBController(handle.DangerousGetHandle()), "IMachine.RemoveUSBController (7.0)"); },
            machine => { using var handle = BStrHandle.Allocate(name); HResult.ThrowIfFailed(machine.RemoveUSBController(handle.DangerousGetHandle()), "IMachine.RemoveUSBController (7.1)"); },
            machine => { using var handle = BStrHandle.Allocate(name); HResult.ThrowIfFailed(machine.RemoveUSBController(handle.DangerousGetHandle()), "IMachine.RemoveUSBController (7.2)"); });
    }

    private static void ValidateUsbControllerName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("A USB controller name is required.", nameof(name));
    }

    private static void ValidateUsbControllerInterfaceType<TInterface>()
        where TInterface : class
    {
        var type = typeof(TInterface);
        if (!type.IsInterface || !type.IsImport ||
            !Attribute.IsDefined(type, typeof(System.Runtime.InteropServices.GuidAttribute), inherit: false))
            throw new ArgumentException("The requested type must be a generated COM interface with an explicit Guid attribute.", nameof(TInterface));
    }

}
