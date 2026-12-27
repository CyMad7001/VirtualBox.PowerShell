using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Gets the configuration of a parallel port slot.</summary>
    public VirtualBoxMachineParallelPortConfiguration GetParallelPortConfiguration(uint slot)
    {
        var dispatch=GetDispatchContext(Adapter);
        switch(dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":{var machine=(VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;var hr=machine.GetParallelPort(slot,out var p);return ReadParallelPortConfiguration<VirtualBox.Interop.V6_1_4.IParallelPort>(hr,p,x=>{var r=x.Slot(out var v);return(r,v);},x=>{var r=x.Enabled(out var v);return(r,v);},x=>{var r=x.IOBase(out var v);return(r,v);},x=>{var r=x.IRQ(out var v);return(r,v);},x=>{var r=x.Path(out var v);return(r,v);},"IMachine.GetParallelPort (6.1)");}
            case "VirtualBox.Interop.V7_0_6":{var machine=(VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;var hr=machine.GetParallelPort(slot,out var p);return ReadParallelPortConfiguration<VirtualBox.Interop.V7_0_6.IParallelPort>(hr,p,x=>{var r=x.Slot(out var v);return(r,v);},x=>{var r=x.Enabled(out var v);return(r,v);},x=>{var r=x.IOBase(out var v);return(r,v);},x=>{var r=x.IRQ(out var v);return(r,v);},x=>{var r=x.Path(out var v);return(r,v);},"IMachine.GetParallelPort (7.0)");}
            case "VirtualBox.Interop.V7_1_8":{var machine=(VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;var hr=machine.GetParallelPort(slot,out var p);return ReadParallelPortConfiguration<VirtualBox.Interop.V7_1_8.IParallelPort>(hr,p,x=>{var r=x.Slot(out var v);return(r,v);},x=>{var r=x.Enabled(out var v);return(r,v);},x=>{var r=x.IOBase(out var v);return(r,v);},x=>{var r=x.IRQ(out var v);return(r,v);},x=>{var r=x.Path(out var v);return(r,v);},"IMachine.GetParallelPort (7.1)");}
            case "VirtualBox.Interop.V7_2_24":{var machine=(VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;var hr=machine.GetParallelPort(slot,out var p);return ReadParallelPortConfiguration<VirtualBox.Interop.V7_2_24.IParallelPort>(hr,p,x=>{var r=x.Slot(out var v);return(r,v);},x=>{var r=x.Enabled(out var v);return(r,v);},x=>{var r=x.IOBase(out var v);return(r,v);},x=>{var r=x.IRQ(out var v);return(r,v);},x=>{var r=x.Path(out var v);return(r,v);},"IMachine.GetParallelPort (7.2)");}
            default:throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    /// <summary>Updates selected parallel port settings; null values leave existing settings unchanged.</summary>
    public void SetParallelPortConfiguration(uint slot,bool? enabled=null,uint? ioBase=null,uint? irq=null,string? path=null)
    {
        if(!enabled.HasValue&&!ioBase.HasValue&&!irq.HasValue&&path is null)throw new ArgumentException("Specify at least one parallel port setting to update.");
        if(IsRegistered)
        {
            ExecuteWrite(
                machine=>{var hr=machine.GetParallelPort(slot,out var p);ConfigureParallelPort<VirtualBox.Interop.V6_1_4.IParallelPort>(hr,p,enabled,ioBase,irq,path,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.Path(v),"IMachine.GetParallelPort (6.1)");},
                machine=>{var hr=machine.GetParallelPort(slot,out var p);ConfigureParallelPort<VirtualBox.Interop.V7_0_6.IParallelPort>(hr,p,enabled,ioBase,irq,path,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.Path(v),"IMachine.GetParallelPort (7.0)");},
                machine=>{var hr=machine.GetParallelPort(slot,out var p);ConfigureParallelPort<VirtualBox.Interop.V7_1_8.IParallelPort>(hr,p,enabled,ioBase,irq,path,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.Path(v),"IMachine.GetParallelPort (7.1)");},
                machine=>{var hr=machine.GetParallelPort(slot,out var p);ConfigureParallelPort<VirtualBox.Interop.V7_2_24.IParallelPort>(hr,p,enabled,ioBase,irq,path,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.Path(v),"IMachine.GetParallelPort (7.2)");});
            return;
        }
        var dispatch=GetDispatchContext(Adapter);
        switch(dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":{var machine=(VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;var hr=machine.GetParallelPort(slot,out var p);ConfigureParallelPort<VirtualBox.Interop.V6_1_4.IParallelPort>(hr,p,enabled,ioBase,irq,path,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.Path(v),"IMachine.GetParallelPort (6.1)");break;}
            case "VirtualBox.Interop.V7_0_6":{var machine=(VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;var hr=machine.GetParallelPort(slot,out var p);ConfigureParallelPort<VirtualBox.Interop.V7_0_6.IParallelPort>(hr,p,enabled,ioBase,irq,path,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.Path(v),"IMachine.GetParallelPort (7.0)");break;}
            case "VirtualBox.Interop.V7_1_8":{var machine=(VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;var hr=machine.GetParallelPort(slot,out var p);ConfigureParallelPort<VirtualBox.Interop.V7_1_8.IParallelPort>(hr,p,enabled,ioBase,irq,path,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.Path(v),"IMachine.GetParallelPort (7.1)");break;}
            case "VirtualBox.Interop.V7_2_24":{var machine=(VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;var hr=machine.GetParallelPort(slot,out var p);ConfigureParallelPort<VirtualBox.Interop.V7_2_24.IParallelPort>(hr,p,enabled,ioBase,irq,path,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.Path(v),"IMachine.GetParallelPort (7.2)");break;}
            default:throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    private static VirtualBoxMachineParallelPortConfiguration ReadParallelPortConfiguration<TPort>(int resultCode,IntPtr ownedPointer,
        Func<TPort,(int Result,uint Value)> getSlot,Func<TPort,(int Result,int Value)> getEnabled,
        Func<TPort,(int Result,uint Value)> getIoBase,Func<TPort,(int Result,uint Value)> getIrq,
        Func<TPort,(int Result,IntPtr Value)> getPath,string operation) where TPort:class
    {
        using var port=AdoptParallelPort<TPort>(resultCode,ownedPointer,operation);
        var slot=getSlot(port.Value);HResult.ThrowIfFailed(slot.Result,"IParallelPort.Slot");
        var enabled=getEnabled(port.Value);HResult.ThrowIfFailed(enabled.Result,"IParallelPort.Enabled");
        var io=getIoBase(port.Value);HResult.ThrowIfFailed(io.Result,"IParallelPort.IOBase");
        var irq=getIrq(port.Value);HResult.ThrowIfFailed(irq.Result,"IParallelPort.IRQ");
        var pathResult=getPath(port.Value);using var path=BStrHandle.FromOwned(pathResult.Value);HResult.ThrowIfFailed(pathResult.Result,"IParallelPort.Path");
        return new VirtualBoxMachineParallelPortConfiguration(slot.Value,enabled.Value!=0,io.Value,irq.Value,path.ToManagedString());
    }

    private static void ConfigureParallelPort<TPort>(int resultCode,IntPtr ownedPointer,bool? enabled,uint? ioBase,uint? irq,string? path,
        Func<TPort,int,int> setEnabled,Func<TPort,uint,int> setIoBase,Func<TPort,uint,int> setIrq,Func<TPort,IntPtr,int> setPath,string operation) where TPort:class
    {
        using var port=AdoptParallelPort<TPort>(resultCode,ownedPointer,operation);
        if(enabled.HasValue)HResult.ThrowIfFailed(setEnabled(port.Value,enabled.Value?1:0),"IParallelPort.Enabled");
        if(ioBase.HasValue)HResult.ThrowIfFailed(setIoBase(port.Value,ioBase.Value),"IParallelPort.IOBase");
        if(irq.HasValue)HResult.ThrowIfFailed(setIrq(port.Value,irq.Value),"IParallelPort.IRQ");
        if(path is not null){using var value=BStrHandle.Allocate(path);HResult.ThrowIfFailed(setPath(port.Value,value.DangerousGetHandle()),"IParallelPort.Path");}
    }

    private static ComObjectLease<TPort> AdoptParallelPort<TPort>(int resultCode,IntPtr ownedPointer,string operation) where TPort:class
    {
        if(resultCode<0){if(ownedPointer!=IntPtr.Zero){using var abandoned=ComInterfacePointerHandle.Adopt(ownedPointer);}HResult.ThrowIfFailed(resultCode,operation);}
        if(ownedPointer==IntPtr.Zero)throw new InvalidOperationException($"{operation} succeeded but returned a null interface pointer.");
        return ComObjectLease<TPort>.FromOwnedIUnknown(ownedPointer);
    }
}
