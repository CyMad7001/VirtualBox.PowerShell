using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Gets the configuration of a serial port slot.</summary>
    public VirtualBoxMachineSerialPortConfiguration GetSerialPortConfiguration(uint slot)
    {
        var dispatch=GetDispatchContext(Adapter);
        switch(dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": { var machine=(VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject; var hr=machine.GetSerialPort(slot,out var p); return ReadSerialPortConfiguration<VirtualBox.Interop.V6_1_4.ISerialPort,VirtualBox.Interop.V6_1_4.PortMode,VirtualBox.Interop.V6_1_4.UartType>(hr,p,x=>{var r=x.Slot(out var v);return(r,v);},x=>{var r=x.Enabled(out var v);return(r,v);},x=>{var r=x.IOBase(out var v);return(r,v);},x=>{var r=x.IRQ(out var v);return(r,v);},x=>{var r=x.HostMode(out var v);return(r,v.ToString());},x=>{var r=x.Server(out var v);return(r,v);},x=>{var r=x.Path(out var v);return(r,v);},x=>{var r=x.UartType(out var v);return(r,v.ToString());},"IMachine.GetSerialPort (6.1)"); }
            case "VirtualBox.Interop.V7_0_6": { var machine=(VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject; var hr=machine.GetSerialPort(slot,out var p); return ReadSerialPortConfiguration<VirtualBox.Interop.V7_0_6.ISerialPort,VirtualBox.Interop.V7_0_6.PortMode,VirtualBox.Interop.V7_0_6.UartType>(hr,p,x=>{var r=x.Slot(out var v);return(r,v);},x=>{var r=x.Enabled(out var v);return(r,v);},x=>{var r=x.IOAddress(out var v);return(r,v);},x=>{var r=x.IRQ(out var v);return(r,v);},x=>{var r=x.HostMode(out var v);return(r,v.ToString());},x=>{var r=x.Server(out var v);return(r,v);},x=>{var r=x.Path(out var v);return(r,v);},x=>{var r=x.UartType(out var v);return(r,v.ToString());},"IMachine.GetSerialPort (7.0)"); }
            case "VirtualBox.Interop.V7_1_8": { var machine=(VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject; var hr=machine.GetSerialPort(slot,out var p); return ReadSerialPortConfiguration<VirtualBox.Interop.V7_1_8.ISerialPort,VirtualBox.Interop.V7_1_8.PortMode,VirtualBox.Interop.V7_1_8.UartType>(hr,p,x=>{var r=x.Slot(out var v);return(r,v);},x=>{var r=x.Enabled(out var v);return(r,v);},x=>{var r=x.IOAddress(out var v);return(r,v);},x=>{var r=x.IRQ(out var v);return(r,v);},x=>{var r=x.HostMode(out var v);return(r,v.ToString());},x=>{var r=x.Server(out var v);return(r,v);},x=>{var r=x.Path(out var v);return(r,v);},x=>{var r=x.UartType(out var v);return(r,v.ToString());},"IMachine.GetSerialPort (7.1)"); }
            case "VirtualBox.Interop.V7_2_24": { var machine=(VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject; var hr=machine.GetSerialPort(slot,out var p); return ReadSerialPortConfiguration<VirtualBox.Interop.V7_2_24.ISerialPort,VirtualBox.Interop.V7_2_24.PortMode,VirtualBox.Interop.V7_2_24.UartType>(hr,p,x=>{var r=x.Slot(out var v);return(r,v);},x=>{var r=x.Enabled(out var v);return(r,v);},x=>{var r=x.IOAddress(out var v);return(r,v);},x=>{var r=x.IRQ(out var v);return(r,v);},x=>{var r=x.HostMode(out var v);return(r,v.ToString());},x=>{var r=x.Server(out var v);return(r,v);},x=>{var r=x.Path(out var v);return(r,v);},x=>{var r=x.UartType(out var v);return(r,v.ToString());},"IMachine.GetSerialPort (7.2)"); }
            default: throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    /// <summary>Updates selected serial port settings; null values leave existing settings unchanged.</summary>
    public void SetSerialPortConfiguration(uint slot,bool? enabled=null,uint? ioAddress=null,uint? irq=null,
        string? hostMode=null,bool? server=null,string? path=null,string? uartType=null)
    {
        if(!enabled.HasValue&&!ioAddress.HasValue&&!irq.HasValue&&hostMode is null&&!server.HasValue&&path is null&&uartType is null)
            throw new ArgumentException("Specify at least one serial port setting to update.");
        if(IsRegistered)
        {
            ExecuteWrite(
                machine=>{var hr=machine.GetSerialPort(slot,out var p);ConfigureSerialPort<VirtualBox.Interop.V6_1_4.ISerialPort,VirtualBox.Interop.V6_1_4.PortMode,VirtualBox.Interop.V6_1_4.UartType>(hr,p,enabled,ioAddress,irq,hostMode,server,path,uartType,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.HostMode(v),(x,v)=>x.Server(v),(x,v)=>x.Path(v),(x,v)=>x.UartType(v),"IMachine.GetSerialPort (6.1)");},
                machine=>{var hr=machine.GetSerialPort(slot,out var p);ConfigureSerialPort<VirtualBox.Interop.V7_0_6.ISerialPort,VirtualBox.Interop.V7_0_6.PortMode,VirtualBox.Interop.V7_0_6.UartType>(hr,p,enabled,ioAddress,irq,hostMode,server,path,uartType,(x,v)=>x.Enabled(v),(x,v)=>x.IOAddress(v),(x,v)=>x.IRQ(v),(x,v)=>x.HostMode(v),(x,v)=>x.Server(v),(x,v)=>x.Path(v),(x,v)=>x.UartType(v),"IMachine.GetSerialPort (7.0)");},
                machine=>{var hr=machine.GetSerialPort(slot,out var p);ConfigureSerialPort<VirtualBox.Interop.V7_1_8.ISerialPort,VirtualBox.Interop.V7_1_8.PortMode,VirtualBox.Interop.V7_1_8.UartType>(hr,p,enabled,ioAddress,irq,hostMode,server,path,uartType,(x,v)=>x.Enabled(v),(x,v)=>x.IOAddress(v),(x,v)=>x.IRQ(v),(x,v)=>x.HostMode(v),(x,v)=>x.Server(v),(x,v)=>x.Path(v),(x,v)=>x.UartType(v),"IMachine.GetSerialPort (7.1)");},
                machine=>{var hr=machine.GetSerialPort(slot,out var p);ConfigureSerialPort<VirtualBox.Interop.V7_2_24.ISerialPort,VirtualBox.Interop.V7_2_24.PortMode,VirtualBox.Interop.V7_2_24.UartType>(hr,p,enabled,ioAddress,irq,hostMode,server,path,uartType,(x,v)=>x.Enabled(v),(x,v)=>x.IOAddress(v),(x,v)=>x.IRQ(v),(x,v)=>x.HostMode(v),(x,v)=>x.Server(v),(x,v)=>x.Path(v),(x,v)=>x.UartType(v),"IMachine.GetSerialPort (7.2)");});
            return;
        }
        var dispatch=GetDispatchContext(Adapter);
        switch(dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":{var machine=(VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;var hr=machine.GetSerialPort(slot,out var p);ConfigureSerialPort<VirtualBox.Interop.V6_1_4.ISerialPort,VirtualBox.Interop.V6_1_4.PortMode,VirtualBox.Interop.V6_1_4.UartType>(hr,p,enabled,ioAddress,irq,hostMode,server,path,uartType,(x,v)=>x.Enabled(v),(x,v)=>x.IOBase(v),(x,v)=>x.IRQ(v),(x,v)=>x.HostMode(v),(x,v)=>x.Server(v),(x,v)=>x.Path(v),(x,v)=>x.UartType(v),"IMachine.GetSerialPort (6.1)");break;}
            case "VirtualBox.Interop.V7_0_6":{var machine=(VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;var hr=machine.GetSerialPort(slot,out var p);ConfigureSerialPort<VirtualBox.Interop.V7_0_6.ISerialPort,VirtualBox.Interop.V7_0_6.PortMode,VirtualBox.Interop.V7_0_6.UartType>(hr,p,enabled,ioAddress,irq,hostMode,server,path,uartType,(x,v)=>x.Enabled(v),(x,v)=>x.IOAddress(v),(x,v)=>x.IRQ(v),(x,v)=>x.HostMode(v),(x,v)=>x.Server(v),(x,v)=>x.Path(v),(x,v)=>x.UartType(v),"IMachine.GetSerialPort (7.0)");break;}
            case "VirtualBox.Interop.V7_1_8":{var machine=(VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;var hr=machine.GetSerialPort(slot,out var p);ConfigureSerialPort<VirtualBox.Interop.V7_1_8.ISerialPort,VirtualBox.Interop.V7_1_8.PortMode,VirtualBox.Interop.V7_1_8.UartType>(hr,p,enabled,ioAddress,irq,hostMode,server,path,uartType,(x,v)=>x.Enabled(v),(x,v)=>x.IOAddress(v),(x,v)=>x.IRQ(v),(x,v)=>x.HostMode(v),(x,v)=>x.Server(v),(x,v)=>x.Path(v),(x,v)=>x.UartType(v),"IMachine.GetSerialPort (7.1)");break;}
            case "VirtualBox.Interop.V7_2_24":{var machine=(VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;var hr=machine.GetSerialPort(slot,out var p);ConfigureSerialPort<VirtualBox.Interop.V7_2_24.ISerialPort,VirtualBox.Interop.V7_2_24.PortMode,VirtualBox.Interop.V7_2_24.UartType>(hr,p,enabled,ioAddress,irq,hostMode,server,path,uartType,(x,v)=>x.Enabled(v),(x,v)=>x.IOAddress(v),(x,v)=>x.IRQ(v),(x,v)=>x.HostMode(v),(x,v)=>x.Server(v),(x,v)=>x.Path(v),(x,v)=>x.UartType(v),"IMachine.GetSerialPort (7.2)");break;}
            default:throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    private static VirtualBoxMachineSerialPortConfiguration ReadSerialPortConfiguration<TPort,TMode,TUart>(int resultCode,IntPtr ownedPointer,
        Func<TPort,(int Result,uint Value)> getSlot,Func<TPort,(int Result,int Value)> getEnabled,
        Func<TPort,(int Result,uint Value)> getAddress,Func<TPort,(int Result,uint Value)> getIrq,
        Func<TPort,(int Result,string Value)> getMode,Func<TPort,(int Result,int Value)> getServer,
        Func<TPort,(int Result,IntPtr Value)> getPath,Func<TPort,(int Result,string Value)> getUart,string operation) where TPort:class
    {
        using var port=AdoptSerialPort<TPort>(resultCode,ownedPointer,operation);
        var slot=getSlot(port.Value);HResult.ThrowIfFailed(slot.Result,"ISerialPort.Slot");
        var enabled=getEnabled(port.Value);HResult.ThrowIfFailed(enabled.Result,"ISerialPort.Enabled");
        var address=getAddress(port.Value);HResult.ThrowIfFailed(address.Result,"ISerialPort.IOAddress");
        var irq=getIrq(port.Value);HResult.ThrowIfFailed(irq.Result,"ISerialPort.IRQ");
        var mode=getMode(port.Value);HResult.ThrowIfFailed(mode.Result,"ISerialPort.HostMode");
        var server=getServer(port.Value);HResult.ThrowIfFailed(server.Result,"ISerialPort.Server");
        var pathResult=getPath(port.Value);using var path=BStrHandle.FromOwned(pathResult.Value);HResult.ThrowIfFailed(pathResult.Result,"ISerialPort.Path");
        var uart=getUart(port.Value);HResult.ThrowIfFailed(uart.Result,"ISerialPort.UartType");
        return new VirtualBoxMachineSerialPortConfiguration(slot.Value,enabled.Value!=0,address.Value,irq.Value,mode.Value,server.Value!=0,path.ToManagedString(),uart.Value);
    }

    private static void ConfigureSerialPort<TPort,TMode,TUart>(int resultCode,IntPtr ownedPointer,bool? enabled,uint? address,uint? irq,
        string? hostMode,bool? server,string? path,string? uartType,Func<TPort,int,int> setEnabled,
        Func<TPort,uint,int> setAddress,Func<TPort,uint,int> setIrq,Func<TPort,TMode,int> setMode,
        Func<TPort,int,int> setServer,Func<TPort,IntPtr,int> setPath,Func<TPort,TUart,int> setUart,string operation)
        where TPort:class where TMode:struct where TUart:struct
    {
        using var port=AdoptSerialPort<TPort>(resultCode,ownedPointer,operation);
        if(enabled.HasValue)HResult.ThrowIfFailed(setEnabled(port.Value,enabled.Value?1:0),"ISerialPort.Enabled");
        if(address.HasValue)HResult.ThrowIfFailed(setAddress(port.Value,address.Value),"ISerialPort.IOAddress");
        if(irq.HasValue)HResult.ThrowIfFailed(setIrq(port.Value,irq.Value),"ISerialPort.IRQ");
        if(hostMode is not null)HResult.ThrowIfFailed(setMode(port.Value,ParseSerialEnum<TMode>(hostMode,nameof(hostMode))),"ISerialPort.HostMode");
        if(server.HasValue)HResult.ThrowIfFailed(setServer(port.Value,server.Value?1:0),"ISerialPort.Server");
        if(path is not null){using var value=BStrHandle.Allocate(path);HResult.ThrowIfFailed(setPath(port.Value,value.DangerousGetHandle()),"ISerialPort.Path");}
        if(uartType is not null)HResult.ThrowIfFailed(setUart(port.Value,ParseSerialEnum<TUart>(uartType,nameof(uartType))),"ISerialPort.UartType");
    }

    private static TEnum ParseSerialEnum<TEnum>(string value,string parameterName) where TEnum:struct
    {
        if(!Enum.TryParse(value,true,out TEnum parsed)||!Enum.IsDefined(typeof(TEnum),parsed))throw new ArgumentException($"'{value}' is not a supported {typeof(TEnum).Name} value for this VirtualBox release.",parameterName);
        return parsed;
    }

    private static ComObjectLease<TPort> AdoptSerialPort<TPort>(int resultCode,IntPtr ownedPointer,string operation) where TPort:class
    {
        if(resultCode<0){if(ownedPointer!=IntPtr.Zero){using var abandoned=ComInterfacePointerHandle.Adopt(ownedPointer);}HResult.ThrowIfFailed(resultCode,operation);}
        if(ownedPointer==IntPtr.Zero)throw new InvalidOperationException($"{operation} succeeded but returned a null interface pointer.");
        return ComObjectLease<TPort>.FromOwnedIUnknown(ownedPointer);
    }
}
