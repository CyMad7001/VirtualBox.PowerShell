using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Gets the configured boot device at a one-based boot position.</summary>
    public string GetBootOrderDevice(uint position)
    {
        var dispatch=GetDispatchContext(Adapter);
        switch(dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":{var machine=(VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;var hr=machine.GetBootOrder(position,out var device);HResult.ThrowIfFailed(hr,"IMachine.GetBootOrder (6.1)");return device.ToString();}
            case "VirtualBox.Interop.V7_0_6":{var machine=(VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;var hr=machine.GetBootOrder(position,out var device);HResult.ThrowIfFailed(hr,"IMachine.GetBootOrder (7.0)");return device.ToString();}
            case "VirtualBox.Interop.V7_1_8":{var machine=(VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;var hr=machine.GetBootOrder(position,out var device);HResult.ThrowIfFailed(hr,"IMachine.GetBootOrder (7.1)");return device.ToString();}
            case "VirtualBox.Interop.V7_2_24":{var machine=(VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;var hr=machine.GetBootOrder(position,out var device);HResult.ThrowIfFailed(hr,"IMachine.GetBootOrder (7.2)");return device.ToString();}
            default:throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    /// <summary>Sets the boot device at a one-based boot position. Device names are validated against the active release.</summary>
    public void SetBootOrderDevice(uint position,string device)
    {
        if(string.IsNullOrWhiteSpace(device))throw new ArgumentException("A boot device name is required.",nameof(device));
        var dispatch=GetDispatchContext(Adapter);
        switch(dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":_ = ParseBootDevice<VirtualBox.Interop.V6_1_4.DeviceType>(device);break;
            case "VirtualBox.Interop.V7_0_6":_ = ParseBootDevice<VirtualBox.Interop.V7_0_6.DeviceType>(device);break;
            case "VirtualBox.Interop.V7_1_8":_ = ParseBootDevice<VirtualBox.Interop.V7_1_8.DeviceType>(device);break;
            case "VirtualBox.Interop.V7_2_24":_ = ParseBootDevice<VirtualBox.Interop.V7_2_24.DeviceType>(device);break;
            default:throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
        if(IsRegistered)
        {
            ExecuteWrite(
                machine=>HResult.ThrowIfFailed(machine.SetBootOrder(position,ParseBootDevice<VirtualBox.Interop.V6_1_4.DeviceType>(device)),"IMachine.SetBootOrder (6.1)"),
                machine=>HResult.ThrowIfFailed(machine.SetBootOrder(position,ParseBootDevice<VirtualBox.Interop.V7_0_6.DeviceType>(device)),"IMachine.SetBootOrder (7.0)"),
                machine=>HResult.ThrowIfFailed(machine.SetBootOrder(position,ParseBootDevice<VirtualBox.Interop.V7_1_8.DeviceType>(device)),"IMachine.SetBootOrder (7.1)"),
                machine=>HResult.ThrowIfFailed(machine.SetBootOrder(position,ParseBootDevice<VirtualBox.Interop.V7_2_24.DeviceType>(device)),"IMachine.SetBootOrder (7.2)"));
            return;
        }
        switch(dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":HResult.ThrowIfFailed(((VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject).SetBootOrder(position,ParseBootDevice<VirtualBox.Interop.V6_1_4.DeviceType>(device)),"IMachine.SetBootOrder (6.1)");break;
            case "VirtualBox.Interop.V7_0_6":HResult.ThrowIfFailed(((VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject).SetBootOrder(position,ParseBootDevice<VirtualBox.Interop.V7_0_6.DeviceType>(device)),"IMachine.SetBootOrder (7.0)");break;
            case "VirtualBox.Interop.V7_1_8":HResult.ThrowIfFailed(((VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject).SetBootOrder(position,ParseBootDevice<VirtualBox.Interop.V7_1_8.DeviceType>(device)),"IMachine.SetBootOrder (7.1)");break;
            case "VirtualBox.Interop.V7_2_24":HResult.ThrowIfFailed(((VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject).SetBootOrder(position,ParseBootDevice<VirtualBox.Interop.V7_2_24.DeviceType>(device)),"IMachine.SetBootOrder (7.2)");break;
        }
    }

    private static TDevice ParseBootDevice<TDevice>(string value) where TDevice:struct
    {
        if(!Enum.TryParse(value,true,out TDevice parsed)||!Enum.IsDefined(typeof(TDevice),parsed))throw new ArgumentException($"'{value}' is not a supported boot device for this VirtualBox release.",nameof(value));
        return parsed;
    }
}
