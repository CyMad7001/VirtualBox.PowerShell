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
                    var result = machine.GraphicsAdapter(out var pointer);
                    return ReadVRAMSize<VirtualBox.Interop.V6_1_4.IGraphicsAdapter>(
                        result, pointer,
                        adapter => { var status = adapter.VRAMSize(out var value); return (status, value); },
                        "IMachine.GraphicsAdapter (6.1)", "IGraphicsAdapter.VRAMSize (6.1)");
                }
                case "VirtualBox.Interop.V7_0_6":
                {
                    var machine = (VirtualBox.Interop.V7_0_6.IMachine)machineDispatch.RawObject;
                    var result = machine.GraphicsAdapter(out var pointer);
                    return ReadVRAMSize<VirtualBox.Interop.V7_0_6.IGraphicsAdapter>(
                        result, pointer,
                        adapter => { var status = adapter.VRAMSize(out var value); return (status, value); },
                        "IMachine.GraphicsAdapter (7.0)", "IGraphicsAdapter.VRAMSize (7.0)");
                }
                case "VirtualBox.Interop.V7_1_8":
                {
                    var machine = (VirtualBox.Interop.V7_1_8.IMachine)machineDispatch.RawObject;
                    var result = machine.GraphicsAdapter(out var pointer);
                    return ReadVRAMSize<VirtualBox.Interop.V7_1_8.IGraphicsAdapter>(
                        result, pointer,
                        adapter => { var status = adapter.VRAMSize(out var value); return (status, value); },
                        "IMachine.GraphicsAdapter (7.1)", "IGraphicsAdapter.VRAMSize (7.1)");
                }
                case "VirtualBox.Interop.V7_2_24":
                {
                    var machine = (VirtualBox.Interop.V7_2_24.IMachine)machineDispatch.RawObject;
                    var result = machine.GraphicsAdapter(out var pointer);
                    return ReadVRAMSize<VirtualBox.Interop.V7_2_24.IGraphicsAdapter>(
                        result, pointer,
                        adapter => { var status = adapter.VRAMSize(out var value); return (status, value); },
                        "IMachine.GraphicsAdapter (7.2)", "IGraphicsAdapter.VRAMSize (7.2)");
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
                mutable =>
                {
                    var result = mutable.GraphicsAdapter(out var pointer);
                    SetVRAMSize<VirtualBox.Interop.V6_1_4.IGraphicsAdapter>(result, pointer, vramSizeMb, (adapter, value) => adapter.VRAMSize(value), "IMachine.GraphicsAdapter (6.1)", "IGraphicsAdapter.VRAMSize (6.1)");
                },
                mutable =>
                {
                    var result = mutable.GraphicsAdapter(out var pointer);
                    SetVRAMSize<VirtualBox.Interop.V7_0_6.IGraphicsAdapter>(result, pointer, vramSizeMb, (adapter, value) => adapter.VRAMSize(value), "IMachine.GraphicsAdapter (7.0)", "IGraphicsAdapter.VRAMSize (7.0)");
                },
                mutable =>
                {
                    var result = mutable.GraphicsAdapter(out var pointer);
                    SetVRAMSize<VirtualBox.Interop.V7_1_8.IGraphicsAdapter>(result, pointer, vramSizeMb, (adapter, value) => adapter.VRAMSize(value), "IMachine.GraphicsAdapter (7.1)", "IGraphicsAdapter.VRAMSize (7.1)");
                },
                mutable =>
                {
                    var result = mutable.GraphicsAdapter(out var pointer);
                    SetVRAMSize<VirtualBox.Interop.V7_2_24.IGraphicsAdapter>(result, pointer, vramSizeMb, (adapter, value) => adapter.VRAMSize(value), "IMachine.GraphicsAdapter (7.2)", "IGraphicsAdapter.VRAMSize (7.2)");
                });
            return;
        }

        var dispatch = GetDispatchContext(Adapter);
        switch (dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                var machine = (VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;
                var result = machine.GraphicsAdapter(out var pointer);
                SetVRAMSize<VirtualBox.Interop.V6_1_4.IGraphicsAdapter>(result, pointer, vramSizeMb, (adapter, value) => adapter.VRAMSize(value), "IMachine.GraphicsAdapter (6.1)", "IGraphicsAdapter.VRAMSize (6.1)");
                break;
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                var machine = (VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;
                var result = machine.GraphicsAdapter(out var pointer);
                SetVRAMSize<VirtualBox.Interop.V7_0_6.IGraphicsAdapter>(result, pointer, vramSizeMb, (adapter, value) => adapter.VRAMSize(value), "IMachine.GraphicsAdapter (7.0)", "IGraphicsAdapter.VRAMSize (7.0)");
                break;
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                var machine = (VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;
                var result = machine.GraphicsAdapter(out var pointer);
                SetVRAMSize<VirtualBox.Interop.V7_1_8.IGraphicsAdapter>(result, pointer, vramSizeMb, (adapter, value) => adapter.VRAMSize(value), "IMachine.GraphicsAdapter (7.1)", "IGraphicsAdapter.VRAMSize (7.1)");
                break;
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                var machine = (VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;
                var result = machine.GraphicsAdapter(out var pointer);
                SetVRAMSize<VirtualBox.Interop.V7_2_24.IGraphicsAdapter>(result, pointer, vramSizeMb, (adapter, value) => adapter.VRAMSize(value), "IMachine.GraphicsAdapter (7.2)", "IGraphicsAdapter.VRAMSize (7.2)");
                break;
            }
            default:
                throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    private static uint ReadVRAMSize<TGraphicsAdapter>(
        int resultCode, IntPtr ownedPointer,
        Func<TGraphicsAdapter, (int Result, uint Value)> getter,
        string interfaceOperation, string propertyOperation)
        where TGraphicsAdapter : class
    {
        using var adapter = AdoptGraphicsAdapter<TGraphicsAdapter>(resultCode, ownedPointer, interfaceOperation);
        var result = getter(adapter.Value);
        HResult.ThrowIfFailed(result.Result, propertyOperation);
        return result.Value;
    }

    private static void SetVRAMSize<TGraphicsAdapter>(
        int resultCode, IntPtr ownedPointer, uint value,
        Func<TGraphicsAdapter, uint, int> setter,
        string interfaceOperation, string propertyOperation)
        where TGraphicsAdapter : class
    {
        using var adapter = AdoptGraphicsAdapter<TGraphicsAdapter>(resultCode, ownedPointer, interfaceOperation);
        MachineRuntimeOperations.SetUIntProperty(value, requested => setter(adapter.Value, requested), propertyOperation);
    }

    private static ComObjectLease<TGraphicsAdapter> AdoptGraphicsAdapter<TGraphicsAdapter>(int resultCode, IntPtr ownedPointer, string operation)
        where TGraphicsAdapter : class
    {
        if (resultCode < 0)
        {
            if (ownedPointer != IntPtr.Zero)
            {
                using var abandoned = ComInterfacePointerHandle.Adopt(ownedPointer);
            }
            HResult.ThrowIfFailed(resultCode, operation);
        }

        if (ownedPointer == IntPtr.Zero)
            throw new InvalidOperationException($"{operation} succeeded but returned a null interface pointer.");

        return ComObjectLease<TGraphicsAdapter>.FromOwnedIUnknown(ownedPointer);
    }
}
