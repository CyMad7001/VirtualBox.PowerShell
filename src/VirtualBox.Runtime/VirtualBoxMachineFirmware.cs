using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Gets a release-neutral snapshot of machine firmware settings.</summary>
    public VirtualBoxMachineFirmwareConfiguration GetFirmwareConfiguration()
    {
        var dispatch=GetDispatchContext(Adapter);
        switch(dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                var machine=(VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;var hr=machine.BIOSSettings(out var p);
                return ReadLegacyFirmware<VirtualBox.Interop.V6_1_4.IBIOSSettings>(hr,p,
                    x=>{var r=x.BootMenuMode(out var v);return(r,v.ToString());},
                    x=>{var r=x.ACPIEnabled(out var v);return(r,v);},x=>{var r=x.IOAPICEnabled(out var v);return(r,v);},
                    x=>{var r=x.APICMode(out var v);return(r,v.ToString());},x=>{var r=x.TimeOffset(out var v);return(r,v);},
                    x=>{var r=x.PXEDebugEnabled(out var v);return(r,v);},"IMachine.BIOSSettings (6.1)");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                var machine=(VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;var hr=machine.BIOSSettings(out var p);
                return ReadLegacyFirmware<VirtualBox.Interop.V7_0_6.IBIOSSettings>(hr,p,
                    x=>{var r=x.BootMenuMode(out var v);return(r,v.ToString());},
                    x=>{var r=x.ACPIEnabled(out var v);return(r,v);},x=>{var r=x.IOAPICEnabled(out var v);return(r,v);},
                    x=>{var r=x.APICMode(out var v);return(r,v.ToString());},x=>{var r=x.TimeOffset(out var v);return(r,v);},
                    x=>{var r=x.PXEDebugEnabled(out var v);return(r,v);},"IMachine.BIOSSettings (7.0)");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                var machine=(VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;var hr=machine.FirmwareSettings(out var p);
                return ReadModernFirmware<VirtualBox.Interop.V7_1_8.IFirmwareSettings>(hr,p,
                    x=>{var r=x.FirmwareType(out var v);return(r,v.ToString());},x=>{var r=x.BootMenuMode(out var v);return(r,v.ToString());},
                    x=>{var r=x.ACPIEnabled(out var v);return(r,v);},x=>{var r=x.IOAPICEnabled(out var v);return(r,v);},"IMachine.FirmwareSettings (7.1)");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                var machine=(VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;var hr=machine.FirmwareSettings(out var p);
                return ReadModernFirmware<VirtualBox.Interop.V7_2_24.IFirmwareSettings>(hr,p,
                    x=>{var r=x.FirmwareType(out var v);return(r,v.ToString());},x=>{var r=x.BootMenuMode(out var v);return(r,v.ToString());},
                    x=>{var r=x.ACPIEnabled(out var v);return(r,v);},x=>{var r=x.IOAPICEnabled(out var v);return(r,v);},"IMachine.FirmwareSettings (7.2)");
            }
            default:throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    /// <summary>Updates selected firmware settings. The available fields depend on the VirtualBox release.</summary>
    public void SetFirmwareConfiguration(bool? acpiEnabled=null,bool? ioApicEnabled=null,string? bootMenuMode=null,
        string? firmwareType=null,string? apicMode=null,long? timeOffset=null,bool? pxeDebugEnabled=null)
    {
        if(!acpiEnabled.HasValue&&!ioApicEnabled.HasValue&&bootMenuMode is null&&firmwareType is null&&apicMode is null&&!timeOffset.HasValue&&!pxeDebugEnabled.HasValue)
            throw new ArgumentException("Specify at least one firmware setting to update.");
        var dispatch=GetDispatchContext(Adapter);
        if(dispatch.InteropNamespace is "VirtualBox.Interop.V6_1_4" or "VirtualBox.Interop.V7_0_6")
        {
            if(firmwareType is not null)throw new NotSupportedException("FirmwareType is not exposed by the legacy BIOS settings API in this VirtualBox release.");
        }
        else if(dispatch.InteropNamespace is "VirtualBox.Interop.V7_1_8" or "VirtualBox.Interop.V7_2_24")
        {
            if(apicMode is not null||timeOffset.HasValue||pxeDebugEnabled.HasValue)
                throw new NotSupportedException("APICMode, TimeOffset and PXEDebugEnabled are not exposed by the firmware settings API in this VirtualBox release.");
        }
        else throw new NotSupportedException($"No firmware settings adapter is registered for '{dispatch.InteropNamespace}'.");

        if(IsRegistered)
        {
            ExecuteWrite(
                machine=>{var hr=machine.BIOSSettings(out var p);ConfigureLegacyFirmware<VirtualBox.Interop.V6_1_4.IBIOSSettings,VirtualBox.Interop.V6_1_4.BIOSBootMenuMode,VirtualBox.Interop.V6_1_4.APICMode>(hr,p,acpiEnabled,ioApicEnabled,bootMenuMode,apicMode,timeOffset,pxeDebugEnabled,(x,v)=>x.ACPIEnabled(v),(x,v)=>x.IOAPICEnabled(v),(x,v)=>x.BootMenuMode(v),(x,v)=>x.APICMode(v),(x,v)=>x.TimeOffset(v),(x,v)=>x.PXEDebugEnabled(v),"IMachine.BIOSSettings (6.1)");},
                machine=>{var hr=machine.BIOSSettings(out var p);ConfigureLegacyFirmware<VirtualBox.Interop.V7_0_6.IBIOSSettings,VirtualBox.Interop.V7_0_6.BIOSBootMenuMode,VirtualBox.Interop.V7_0_6.APICMode>(hr,p,acpiEnabled,ioApicEnabled,bootMenuMode,apicMode,timeOffset,pxeDebugEnabled,(x,v)=>x.ACPIEnabled(v),(x,v)=>x.IOAPICEnabled(v),(x,v)=>x.BootMenuMode(v),(x,v)=>x.APICMode(v),(x,v)=>x.TimeOffset(v),(x,v)=>x.PXEDebugEnabled(v),"IMachine.BIOSSettings (7.0)");},
                machine=>{var hr=machine.FirmwareSettings(out var p);ConfigureModernFirmware<VirtualBox.Interop.V7_1_8.IFirmwareSettings,VirtualBox.Interop.V7_1_8.FirmwareType,VirtualBox.Interop.V7_1_8.FirmwareBootMenuMode>(hr,p,acpiEnabled,ioApicEnabled,bootMenuMode,firmwareType,(x,v)=>x.ACPIEnabled(v),(x,v)=>x.IOAPICEnabled(v),(x,v)=>x.BootMenuMode(v),(x,v)=>x.FirmwareType(v),"IMachine.FirmwareSettings (7.1)");},
                machine=>{var hr=machine.FirmwareSettings(out var p);ConfigureModernFirmware<VirtualBox.Interop.V7_2_24.IFirmwareSettings,VirtualBox.Interop.V7_2_24.FirmwareType,VirtualBox.Interop.V7_2_24.FirmwareBootMenuMode>(hr,p,acpiEnabled,ioApicEnabled,bootMenuMode,firmwareType,(x,v)=>x.ACPIEnabled(v),(x,v)=>x.IOAPICEnabled(v),(x,v)=>x.BootMenuMode(v),(x,v)=>x.FirmwareType(v),"IMachine.FirmwareSettings (7.2)");});
            return;
        }
        switch(dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":{var machine=(VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;var hr=machine.BIOSSettings(out var p);ConfigureLegacyFirmware<VirtualBox.Interop.V6_1_4.IBIOSSettings,VirtualBox.Interop.V6_1_4.BIOSBootMenuMode,VirtualBox.Interop.V6_1_4.APICMode>(hr,p,acpiEnabled,ioApicEnabled,bootMenuMode,apicMode,timeOffset,pxeDebugEnabled,(x,v)=>x.ACPIEnabled(v),(x,v)=>x.IOAPICEnabled(v),(x,v)=>x.BootMenuMode(v),(x,v)=>x.APICMode(v),(x,v)=>x.TimeOffset(v),(x,v)=>x.PXEDebugEnabled(v),"IMachine.BIOSSettings (6.1)");break;}
            case "VirtualBox.Interop.V7_0_6":{var machine=(VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;var hr=machine.BIOSSettings(out var p);ConfigureLegacyFirmware<VirtualBox.Interop.V7_0_6.IBIOSSettings,VirtualBox.Interop.V7_0_6.BIOSBootMenuMode,VirtualBox.Interop.V7_0_6.APICMode>(hr,p,acpiEnabled,ioApicEnabled,bootMenuMode,apicMode,timeOffset,pxeDebugEnabled,(x,v)=>x.ACPIEnabled(v),(x,v)=>x.IOAPICEnabled(v),(x,v)=>x.BootMenuMode(v),(x,v)=>x.APICMode(v),(x,v)=>x.TimeOffset(v),(x,v)=>x.PXEDebugEnabled(v),"IMachine.BIOSSettings (7.0)");break;}
            case "VirtualBox.Interop.V7_1_8":{var machine=(VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;var hr=machine.FirmwareSettings(out var p);ConfigureModernFirmware<VirtualBox.Interop.V7_1_8.IFirmwareSettings,VirtualBox.Interop.V7_1_8.FirmwareType,VirtualBox.Interop.V7_1_8.FirmwareBootMenuMode>(hr,p,acpiEnabled,ioApicEnabled,bootMenuMode,firmwareType,(x,v)=>x.ACPIEnabled(v),(x,v)=>x.IOAPICEnabled(v),(x,v)=>x.BootMenuMode(v),(x,v)=>x.FirmwareType(v),"IMachine.FirmwareSettings (7.1)");break;}
            case "VirtualBox.Interop.V7_2_24":{var machine=(VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;var hr=machine.FirmwareSettings(out var p);ConfigureModernFirmware<VirtualBox.Interop.V7_2_24.IFirmwareSettings,VirtualBox.Interop.V7_2_24.FirmwareType,VirtualBox.Interop.V7_2_24.FirmwareBootMenuMode>(hr,p,acpiEnabled,ioApicEnabled,bootMenuMode,firmwareType,(x,v)=>x.ACPIEnabled(v),(x,v)=>x.IOAPICEnabled(v),(x,v)=>x.BootMenuMode(v),(x,v)=>x.FirmwareType(v),"IMachine.FirmwareSettings (7.2)");break;}
        }
    }

    private static VirtualBoxMachineFirmwareConfiguration ReadLegacyFirmware<T>(int hr,IntPtr pointer,Func<T,(int Result,string Value)> getMenu,
        Func<T,(int Result,int Value)> getAcpi,Func<T,(int Result,int Value)> getIoApic,Func<T,(int Result,string Value)> getApic,
        Func<T,(int Result,long Value)> getOffset,Func<T,(int Result,int Value)> getPxe,string operation) where T:class
    {
        using var settings=AdoptFirmwareSettings<T>(hr,pointer,operation);
        var menu=getMenu(settings.Value);HResult.ThrowIfFailed(menu.Result,"IBIOSSettings.BootMenuMode");
        var acpi=getAcpi(settings.Value);HResult.ThrowIfFailed(acpi.Result,"IBIOSSettings.ACPIEnabled");
        var io=getIoApic(settings.Value);HResult.ThrowIfFailed(io.Result,"IBIOSSettings.IOAPICEnabled");
        var apic=getApic(settings.Value);HResult.ThrowIfFailed(apic.Result,"IBIOSSettings.APICMode");
        var offset=getOffset(settings.Value);HResult.ThrowIfFailed(offset.Result,"IBIOSSettings.TimeOffset");
        var pxe=getPxe(settings.Value);HResult.ThrowIfFailed(pxe.Result,"IBIOSSettings.PXEDebugEnabled");
        return new VirtualBoxMachineFirmwareConfiguration(null,menu.Value,acpi.Value!=0,io.Value!=0,apic.Value,offset.Value,pxe.Value!=0);
    }

    private static VirtualBoxMachineFirmwareConfiguration ReadModernFirmware<T>(int hr,IntPtr pointer,Func<T,(int Result,string Value)> getType,
        Func<T,(int Result,string Value)> getMenu,Func<T,(int Result,int Value)> getAcpi,Func<T,(int Result,int Value)> getIoApic,string operation) where T:class
    {
        using var settings=AdoptFirmwareSettings<T>(hr,pointer,operation);
        var type=getType(settings.Value);HResult.ThrowIfFailed(type.Result,"IFirmwareSettings.FirmwareType");
        var menu=getMenu(settings.Value);HResult.ThrowIfFailed(menu.Result,"IFirmwareSettings.BootMenuMode");
        var acpi=getAcpi(settings.Value);HResult.ThrowIfFailed(acpi.Result,"IFirmwareSettings.ACPIEnabled");
        var io=getIoApic(settings.Value);HResult.ThrowIfFailed(io.Result,"IFirmwareSettings.IOAPICEnabled");
        return new VirtualBoxMachineFirmwareConfiguration(type.Value,menu.Value,acpi.Value!=0,io.Value!=0,null,null,null);
    }

    private static void ConfigureLegacyFirmware<T,TMenu,TApic>(int hr,IntPtr pointer,bool? acpi,bool? ioApic,string? bootMenu,string? apicMode,
        long? timeOffset,bool? pxe,Func<T,int,int> setAcpi,Func<T,int,int> setIoApic,Func<T,TMenu,int> setMenu,Func<T,TApic,int> setApic,
        Func<T,long,int> setOffset,Func<T,int,int> setPxe,string operation) where T:class where TMenu:struct where TApic:struct
    {
        var menuValue=bootMenu is null?(TMenu?)null:ParseFirmwareEnum<TMenu>(bootMenu,nameof(bootMenu));
        var apicValue=apicMode is null?(TApic?)null:ParseFirmwareEnum<TApic>(apicMode,nameof(apicMode));
        using var settings=AdoptFirmwareSettings<T>(hr,pointer,operation);
        if(acpi.HasValue)HResult.ThrowIfFailed(setAcpi(settings.Value,acpi.Value?1:0),"IBIOSSettings.ACPIEnabled");
        if(ioApic.HasValue)HResult.ThrowIfFailed(setIoApic(settings.Value,ioApic.Value?1:0),"IBIOSSettings.IOAPICEnabled");
        if(menuValue.HasValue)HResult.ThrowIfFailed(setMenu(settings.Value,menuValue.Value),"IBIOSSettings.BootMenuMode");
        if(apicValue.HasValue)HResult.ThrowIfFailed(setApic(settings.Value,apicValue.Value),"IBIOSSettings.APICMode");
        if(timeOffset.HasValue)HResult.ThrowIfFailed(setOffset(settings.Value,timeOffset.Value),"IBIOSSettings.TimeOffset");
        if(pxe.HasValue)HResult.ThrowIfFailed(setPxe(settings.Value,pxe.Value?1:0),"IBIOSSettings.PXEDebugEnabled");
    }

    private static void ConfigureModernFirmware<T,TFirmware,TMenu>(int hr,IntPtr pointer,bool? acpi,bool? ioApic,string? bootMenu,string? firmwareType,
        Func<T,int,int> setAcpi,Func<T,int,int> setIoApic,Func<T,TMenu,int> setMenu,Func<T,TFirmware,int> setType,string operation)
        where T:class where TFirmware:struct where TMenu:struct
    {
        var menuValue=bootMenu is null?(TMenu?)null:ParseFirmwareEnum<TMenu>(bootMenu,nameof(bootMenu));
        var typeValue=firmwareType is null?(TFirmware?)null:ParseFirmwareEnum<TFirmware>(firmwareType,nameof(firmwareType));
        using var settings=AdoptFirmwareSettings<T>(hr,pointer,operation);
        if(acpi.HasValue)HResult.ThrowIfFailed(setAcpi(settings.Value,acpi.Value?1:0),"IFirmwareSettings.ACPIEnabled");
        if(ioApic.HasValue)HResult.ThrowIfFailed(setIoApic(settings.Value,ioApic.Value?1:0),"IFirmwareSettings.IOAPICEnabled");
        if(menuValue.HasValue)HResult.ThrowIfFailed(setMenu(settings.Value,menuValue.Value),"IFirmwareSettings.BootMenuMode");
        if(typeValue.HasValue)HResult.ThrowIfFailed(setType(settings.Value,typeValue.Value),"IFirmwareSettings.FirmwareType");
    }

    private static TEnum ParseFirmwareEnum<TEnum>(string value,string parameterName) where TEnum:struct
    {
        if(!Enum.TryParse(value,true,out TEnum parsed)||!Enum.IsDefined(typeof(TEnum),parsed))throw new ArgumentException($"'{value}' is not a supported {typeof(TEnum).Name} value for this VirtualBox release.",parameterName);
        return parsed;
    }

    private static ComObjectLease<T> AdoptFirmwareSettings<T>(int resultCode,IntPtr ownedPointer,string operation) where T:class
    {
        if(resultCode<0){if(ownedPointer!=IntPtr.Zero){using var abandoned=ComInterfacePointerHandle.Adopt(ownedPointer);}HResult.ThrowIfFailed(resultCode,operation);}
        if(ownedPointer==IntPtr.Zero)throw new InvalidOperationException($"{operation} succeeded but returned a null interface pointer.");
        return ComObjectLease<T>.FromOwnedIUnknown(ownedPointer);
    }
}
