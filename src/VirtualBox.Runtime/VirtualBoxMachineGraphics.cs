using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Gets the configured number of virtual monitors.</summary>
    public uint MonitorCount
    {
        get
        {
            var dispatch = GetDispatchContext(Adapter);
            switch (dispatch.InteropNamespace)
            {
                case "VirtualBox.Interop.V6_1_4":
                {
                    var machine = (VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;
                    var result = machine.GraphicsAdapter(out var pointer);
                    return ReadMonitorCount<VirtualBox.Interop.V6_1_4.IGraphicsAdapter>(result, pointer, a => { var hr=a.MonitorCount(out var value); return (hr,value); }, "IMachine.GraphicsAdapter (6.1)", "IGraphicsAdapter.MonitorCount (6.1)");
                }
                case "VirtualBox.Interop.V7_0_6":
                {
                    var machine = (VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;
                    var result = machine.GraphicsAdapter(out var pointer);
                    return ReadMonitorCount<VirtualBox.Interop.V7_0_6.IGraphicsAdapter>(result, pointer, a => { var hr=a.MonitorCount(out var value); return (hr,value); }, "IMachine.GraphicsAdapter (7.0)", "IGraphicsAdapter.MonitorCount (7.0)");
                }
                case "VirtualBox.Interop.V7_1_8":
                {
                    var machine = (VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;
                    var result = machine.GraphicsAdapter(out var pointer);
                    return ReadMonitorCount<VirtualBox.Interop.V7_1_8.IGraphicsAdapter>(result, pointer, a => { var hr=a.MonitorCount(out var value); return (hr,value); }, "IMachine.GraphicsAdapter (7.1)", "IGraphicsAdapter.MonitorCount (7.1)");
                }
                case "VirtualBox.Interop.V7_2_24":
                {
                    var machine = (VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;
                    var result = machine.GraphicsAdapter(out var pointer);
                    return ReadMonitorCount<VirtualBox.Interop.V7_2_24.IGraphicsAdapter>(result, pointer, a => { var hr=a.MonitorCount(out var value); return (hr,value); }, "IMachine.GraphicsAdapter (7.2)", "IGraphicsAdapter.MonitorCount (7.2)");
                }
                default: throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
            }
        }
    }

    /// <summary>Gets the configured video memory and monitor count.</summary>
    public VirtualBoxMachineGraphicsConfiguration GetGraphicsConfiguration() =>
        new VirtualBoxMachineGraphicsConfiguration(VRAMSize, MonitorCount);

    /// <summary>Changes the configured number of virtual monitors. Call SaveSettings to persist the change.</summary>
    public void SetMonitorCount(uint monitorCount)
    {
        if (monitorCount == 0) throw new ArgumentOutOfRangeException(nameof(monitorCount), "A virtual machine must have at least one monitor.");
        if (IsRegistered)
        {
            ExecuteWrite(
                mutable => { var hr=mutable.GraphicsAdapter(out var p); SetMonitorCount<VirtualBox.Interop.V6_1_4.IGraphicsAdapter>(hr,p,monitorCount,(a,v)=>a.MonitorCount(v),"IMachine.GraphicsAdapter (6.1)","IGraphicsAdapter.MonitorCount (6.1)"); },
                mutable => { var hr=mutable.GraphicsAdapter(out var p); SetMonitorCount<VirtualBox.Interop.V7_0_6.IGraphicsAdapter>(hr,p,monitorCount,(a,v)=>a.MonitorCount(v),"IMachine.GraphicsAdapter (7.0)","IGraphicsAdapter.MonitorCount (7.0)"); },
                mutable => { var hr=mutable.GraphicsAdapter(out var p); SetMonitorCount<VirtualBox.Interop.V7_1_8.IGraphicsAdapter>(hr,p,monitorCount,(a,v)=>a.MonitorCount(v),"IMachine.GraphicsAdapter (7.1)","IGraphicsAdapter.MonitorCount (7.1)"); },
                mutable => { var hr=mutable.GraphicsAdapter(out var p); SetMonitorCount<VirtualBox.Interop.V7_2_24.IGraphicsAdapter>(hr,p,monitorCount,(a,v)=>a.MonitorCount(v),"IMachine.GraphicsAdapter (7.2)","IGraphicsAdapter.MonitorCount (7.2)"); });
            return;
        }

        var dispatch = GetDispatchContext(Adapter);
        switch (dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": { var machine=(VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject; var hr=machine.GraphicsAdapter(out var p); SetMonitorCount<VirtualBox.Interop.V6_1_4.IGraphicsAdapter>(hr,p,monitorCount,(a,v)=>a.MonitorCount(v),"IMachine.GraphicsAdapter (6.1)","IGraphicsAdapter.MonitorCount (6.1)"); break; }
            case "VirtualBox.Interop.V7_0_6": { var machine=(VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject; var hr=machine.GraphicsAdapter(out var p); SetMonitorCount<VirtualBox.Interop.V7_0_6.IGraphicsAdapter>(hr,p,monitorCount,(a,v)=>a.MonitorCount(v),"IMachine.GraphicsAdapter (7.0)","IGraphicsAdapter.MonitorCount (7.0)"); break; }
            case "VirtualBox.Interop.V7_1_8": { var machine=(VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject; var hr=machine.GraphicsAdapter(out var p); SetMonitorCount<VirtualBox.Interop.V7_1_8.IGraphicsAdapter>(hr,p,monitorCount,(a,v)=>a.MonitorCount(v),"IMachine.GraphicsAdapter (7.1)","IGraphicsAdapter.MonitorCount (7.1)"); break; }
            case "VirtualBox.Interop.V7_2_24": { var machine=(VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject; var hr=machine.GraphicsAdapter(out var p); SetMonitorCount<VirtualBox.Interop.V7_2_24.IGraphicsAdapter>(hr,p,monitorCount,(a,v)=>a.MonitorCount(v),"IMachine.GraphicsAdapter (7.2)","IGraphicsAdapter.MonitorCount (7.2)"); break; }
            default: throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    private static uint ReadMonitorCount<TGraphicsAdapter>(int resultCode, IntPtr ownedPointer,
        Func<TGraphicsAdapter,(int Result,uint Value)> getter, string interfaceOperation, string propertyOperation)
        where TGraphicsAdapter : class
    {
        using var adapter = AdoptGraphicsAdapter<TGraphicsAdapter>(resultCode, ownedPointer, interfaceOperation);
        var result = getter(adapter.Value);
        HResult.ThrowIfFailed(result.Result, propertyOperation);
        return result.Value;
    }

    private static void SetMonitorCount<TGraphicsAdapter>(int resultCode, IntPtr ownedPointer, uint value,
        Func<TGraphicsAdapter,uint,int> setter, string interfaceOperation, string propertyOperation)
        where TGraphicsAdapter : class
    {
        using var adapter = AdoptGraphicsAdapter<TGraphicsAdapter>(resultCode, ownedPointer, interfaceOperation);
        MachineRuntimeOperations.SetUIntProperty(value, requested => setter(adapter.Value, requested), propertyOperation);
    }
}
