using System;

namespace VirtualBox.Runtime;

public sealed partial class VirtualBoxMachine
{
    /// <summary>Gets a release-neutral snapshot of the virtual machine audio configuration.</summary>
    public VirtualBoxMachineAudioConfiguration GetAudioConfiguration()
    {
        var dispatch = GetDispatchContext(Adapter);
        switch (dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                var machine = (VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject;
                var result = machine.AudioAdapter(out var pointer);
                return ReadAudioConfiguration<VirtualBox.Interop.V6_1_4.IAudioAdapter,
                    VirtualBox.Interop.V6_1_4.AudioControllerType, VirtualBox.Interop.V6_1_4.AudioCodecType,
                    VirtualBox.Interop.V6_1_4.AudioDriverType>(result, pointer,
                    a => { var hr=a.Enabled(out var v); return (hr,v); },
                    a => { var hr=a.EnabledIn(out var v); return (hr,v); },
                    a => { var hr=a.EnabledOut(out var v); return (hr,v); },
                    a => { var hr=a.AudioController(out var v); return (hr,v.ToString()); },
                    a => { var hr=a.AudioCodec(out var v); return (hr,v.ToString()); },
                    a => { var hr=a.AudioDriver(out var v); return (hr,v.ToString()); }, "IMachine.AudioAdapter (6.1)");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                var machine = (VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject;
                var result = machine.AudioSettings(out var settingsPointer);
                using var settings = AdoptAudioSettings<VirtualBox.Interop.V7_0_6.IAudioSettings>(result, settingsPointer, "IMachine.AudioSettings (7.0)");
                var adapterResult = settings.Value.Adapter(out var pointer);
                return ReadAudioConfiguration<VirtualBox.Interop.V7_0_6.IAudioAdapter,
                    VirtualBox.Interop.V7_0_6.AudioControllerType, VirtualBox.Interop.V7_0_6.AudioCodecType,
                    VirtualBox.Interop.V7_0_6.AudioDriverType>(adapterResult, pointer,
                    a => { var hr=a.Enabled(out var v); return (hr,v); },
                    a => { var hr=a.EnabledIn(out var v); return (hr,v); },
                    a => { var hr=a.EnabledOut(out var v); return (hr,v); },
                    a => { var hr=a.AudioController(out var v); return (hr,v.ToString()); },
                    a => { var hr=a.AudioCodec(out var v); return (hr,v.ToString()); },
                    a => { var hr=a.AudioDriver(out var v); return (hr,v.ToString()); }, "IAudioSettings.Adapter (7.0)");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                var machine = (VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject;
                var result = machine.AudioSettings(out var settingsPointer);
                using var settings = AdoptAudioSettings<VirtualBox.Interop.V7_1_8.IAudioSettings>(result, settingsPointer, "IMachine.AudioSettings (7.1)");
                var adapterResult = settings.Value.Adapter(out var pointer);
                return ReadAudioConfiguration<VirtualBox.Interop.V7_1_8.IAudioAdapter,
                    VirtualBox.Interop.V7_1_8.AudioControllerType, VirtualBox.Interop.V7_1_8.AudioCodecType,
                    VirtualBox.Interop.V7_1_8.AudioDriverType>(adapterResult, pointer,
                    a => { var hr=a.Enabled(out var v); return (hr,v); },
                    a => { var hr=a.EnabledIn(out var v); return (hr,v); },
                    a => { var hr=a.EnabledOut(out var v); return (hr,v); },
                    a => { var hr=a.AudioController(out var v); return (hr,v.ToString()); },
                    a => { var hr=a.AudioCodec(out var v); return (hr,v.ToString()); },
                    a => { var hr=a.AudioDriver(out var v); return (hr,v.ToString()); }, "IAudioSettings.Adapter (7.1)");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                var machine = (VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject;
                var result = machine.AudioSettings(out var settingsPointer);
                using var settings = AdoptAudioSettings<VirtualBox.Interop.V7_2_24.IAudioSettings>(result, settingsPointer, "IMachine.AudioSettings (7.2)");
                var adapterResult = settings.Value.Adapter(out var pointer);
                return ReadAudioConfiguration<VirtualBox.Interop.V7_2_24.IAudioAdapter,
                    VirtualBox.Interop.V7_2_24.AudioControllerType, VirtualBox.Interop.V7_2_24.AudioCodecType,
                    VirtualBox.Interop.V7_2_24.AudioDriverType>(adapterResult, pointer,
                    a => { var hr=a.Enabled(out var v); return (hr,v); },
                    a => { var hr=a.EnabledIn(out var v); return (hr,v); },
                    a => { var hr=a.EnabledOut(out var v); return (hr,v); },
                    a => { var hr=a.AudioController(out var v); return (hr,v.ToString()); },
                    a => { var hr=a.AudioCodec(out var v); return (hr,v.ToString()); },
                    a => { var hr=a.AudioDriver(out var v); return (hr,v.ToString()); }, "IAudioSettings.Adapter (7.2)");
            }
            default: throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    /// <summary>Updates selected virtual machine audio settings; null values leave existing settings unchanged.</summary>
    public void SetAudioConfiguration(bool? enabled = null, bool? enabledIn = null, bool? enabledOut = null,
        string? audioController = null, string? audioCodec = null, string? audioDriver = null)
    {
        if (!enabled.HasValue && !enabledIn.HasValue && !enabledOut.HasValue && audioController is null && audioCodec is null && audioDriver is null)
            throw new ArgumentException("Specify at least one audio setting to update.");

        if (IsRegistered)
        {
            ExecuteWrite(
                machine => { var hr=machine.AudioAdapter(out var p); ConfigureAudioAdapter<VirtualBox.Interop.V6_1_4.IAudioAdapter,VirtualBox.Interop.V6_1_4.AudioControllerType,VirtualBox.Interop.V6_1_4.AudioCodecType,VirtualBox.Interop.V6_1_4.AudioDriverType>(hr,p,enabled,enabledIn,enabledOut,audioController,audioCodec,audioDriver,(a,v)=>a.Enabled(v),(a,v)=>a.EnabledIn(v),(a,v)=>a.EnabledOut(v),(a,v)=>a.AudioController(v),(a,v)=>a.AudioCodec(v),(a,v)=>a.AudioDriver(v),"IAudioAdapter (6.1)"); },
                machine => { var hr=machine.AudioSettings(out var sp); using var settings=AdoptAudioSettings<VirtualBox.Interop.V7_0_6.IAudioSettings>(hr,sp,"IMachine.AudioSettings (7.0)"); var ar=settings.Value.Adapter(out var ap); ConfigureAudioAdapter<VirtualBox.Interop.V7_0_6.IAudioAdapter,VirtualBox.Interop.V7_0_6.AudioControllerType,VirtualBox.Interop.V7_0_6.AudioCodecType,VirtualBox.Interop.V7_0_6.AudioDriverType>(ar,ap,enabled,enabledIn,enabledOut,audioController,audioCodec,audioDriver,(a,v)=>a.Enabled(v),(a,v)=>a.EnabledIn(v),(a,v)=>a.EnabledOut(v),(a,v)=>a.AudioController(v),(a,v)=>a.AudioCodec(v),(a,v)=>a.AudioDriver(v),"IAudioSettings.Adapter (7.0)"); },
                machine => { var hr=machine.AudioSettings(out var sp); using var settings=AdoptAudioSettings<VirtualBox.Interop.V7_1_8.IAudioSettings>(hr,sp,"IMachine.AudioSettings (7.1)"); var ar=settings.Value.Adapter(out var ap); ConfigureAudioAdapter<VirtualBox.Interop.V7_1_8.IAudioAdapter,VirtualBox.Interop.V7_1_8.AudioControllerType,VirtualBox.Interop.V7_1_8.AudioCodecType,VirtualBox.Interop.V7_1_8.AudioDriverType>(ar,ap,enabled,enabledIn,enabledOut,audioController,audioCodec,audioDriver,(a,v)=>a.Enabled(v),(a,v)=>a.EnabledIn(v),(a,v)=>a.EnabledOut(v),(a,v)=>a.AudioController(v),(a,v)=>a.AudioCodec(v),(a,v)=>a.AudioDriver(v),"IAudioSettings.Adapter (7.1)"); },
                machine => { var hr=machine.AudioSettings(out var sp); using var settings=AdoptAudioSettings<VirtualBox.Interop.V7_2_24.IAudioSettings>(hr,sp,"IMachine.AudioSettings (7.2)"); var ar=settings.Value.Adapter(out var ap); ConfigureAudioAdapter<VirtualBox.Interop.V7_2_24.IAudioAdapter,VirtualBox.Interop.V7_2_24.AudioControllerType,VirtualBox.Interop.V7_2_24.AudioCodecType,VirtualBox.Interop.V7_2_24.AudioDriverType>(ar,ap,enabled,enabledIn,enabledOut,audioController,audioCodec,audioDriver,(a,v)=>a.Enabled(v),(a,v)=>a.EnabledIn(v),(a,v)=>a.EnabledOut(v),(a,v)=>a.AudioController(v),(a,v)=>a.AudioCodec(v),(a,v)=>a.AudioDriver(v),"IAudioSettings.Adapter (7.2)"); });
            return;
        }

        var dispatch = GetDispatchContext(Adapter);
        switch (dispatch.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": { var machine=(VirtualBox.Interop.V6_1_4.IMachine)dispatch.RawObject; var hr=machine.AudioAdapter(out var p); ConfigureAudioAdapter<VirtualBox.Interop.V6_1_4.IAudioAdapter,VirtualBox.Interop.V6_1_4.AudioControllerType,VirtualBox.Interop.V6_1_4.AudioCodecType,VirtualBox.Interop.V6_1_4.AudioDriverType>(hr,p,enabled,enabledIn,enabledOut,audioController,audioCodec,audioDriver,(a,v)=>a.Enabled(v),(a,v)=>a.EnabledIn(v),(a,v)=>a.EnabledOut(v),(a,v)=>a.AudioController(v),(a,v)=>a.AudioCodec(v),(a,v)=>a.AudioDriver(v),"IAudioAdapter (6.1)"); break; }
            case "VirtualBox.Interop.V7_0_6": { var machine=(VirtualBox.Interop.V7_0_6.IMachine)dispatch.RawObject; var hr=machine.AudioSettings(out var sp); using var settings=AdoptAudioSettings<VirtualBox.Interop.V7_0_6.IAudioSettings>(hr,sp,"IMachine.AudioSettings (7.0)"); var ar=settings.Value.Adapter(out var ap); ConfigureAudioAdapter<VirtualBox.Interop.V7_0_6.IAudioAdapter,VirtualBox.Interop.V7_0_6.AudioControllerType,VirtualBox.Interop.V7_0_6.AudioCodecType,VirtualBox.Interop.V7_0_6.AudioDriverType>(ar,ap,enabled,enabledIn,enabledOut,audioController,audioCodec,audioDriver,(a,v)=>a.Enabled(v),(a,v)=>a.EnabledIn(v),(a,v)=>a.EnabledOut(v),(a,v)=>a.AudioController(v),(a,v)=>a.AudioCodec(v),(a,v)=>a.AudioDriver(v),"IAudioSettings.Adapter (7.0)"); break; }
            case "VirtualBox.Interop.V7_1_8": { var machine=(VirtualBox.Interop.V7_1_8.IMachine)dispatch.RawObject; var hr=machine.AudioSettings(out var sp); using var settings=AdoptAudioSettings<VirtualBox.Interop.V7_1_8.IAudioSettings>(hr,sp,"IMachine.AudioSettings (7.1)"); var ar=settings.Value.Adapter(out var ap); ConfigureAudioAdapter<VirtualBox.Interop.V7_1_8.IAudioAdapter,VirtualBox.Interop.V7_1_8.AudioControllerType,VirtualBox.Interop.V7_1_8.AudioCodecType,VirtualBox.Interop.V7_1_8.AudioDriverType>(ar,ap,enabled,enabledIn,enabledOut,audioController,audioCodec,audioDriver,(a,v)=>a.Enabled(v),(a,v)=>a.EnabledIn(v),(a,v)=>a.EnabledOut(v),(a,v)=>a.AudioController(v),(a,v)=>a.AudioCodec(v),(a,v)=>a.AudioDriver(v),"IAudioSettings.Adapter (7.1)"); break; }
            case "VirtualBox.Interop.V7_2_24": { var machine=(VirtualBox.Interop.V7_2_24.IMachine)dispatch.RawObject; var hr=machine.AudioSettings(out var sp); using var settings=AdoptAudioSettings<VirtualBox.Interop.V7_2_24.IAudioSettings>(hr,sp,"IMachine.AudioSettings (7.2)"); var ar=settings.Value.Adapter(out var ap); ConfigureAudioAdapter<VirtualBox.Interop.V7_2_24.IAudioAdapter,VirtualBox.Interop.V7_2_24.AudioControllerType,VirtualBox.Interop.V7_2_24.AudioCodecType,VirtualBox.Interop.V7_2_24.AudioDriverType>(ar,ap,enabled,enabledIn,enabledOut,audioController,audioCodec,audioDriver,(a,v)=>a.Enabled(v),(a,v)=>a.EnabledIn(v),(a,v)=>a.EnabledOut(v),(a,v)=>a.AudioController(v),(a,v)=>a.AudioCodec(v),(a,v)=>a.AudioDriver(v),"IAudioSettings.Adapter (7.2)"); break; }
            default: throw new NotSupportedException("The machine adapter does not identify a supported VirtualBox release family.");
        }
    }

    private static VirtualBoxMachineAudioConfiguration ReadAudioConfiguration<TAdapter,TController,TCodec,TDriver>(
        int resultCode, IntPtr ownedPointer,
        Func<TAdapter,(int Result,int Value)> getEnabled,
        Func<TAdapter,(int Result,int Value)> getEnabledIn,
        Func<TAdapter,(int Result,int Value)> getEnabledOut,
        Func<TAdapter,(int Result,string Value)> getController,
        Func<TAdapter,(int Result,string Value)> getCodec,
        Func<TAdapter,(int Result,string Value)> getDriver,
        string operation)
        where TAdapter:class
    {
        using var adapter=AdoptAudioAdapter<TAdapter>(resultCode,ownedPointer,operation);
        var enabled=getEnabled(adapter.Value); HResult.ThrowIfFailed(enabled.Result,"IAudioAdapter.Enabled");
        var enabledIn=getEnabledIn(adapter.Value); HResult.ThrowIfFailed(enabledIn.Result,"IAudioAdapter.EnabledIn");
        var enabledOut=getEnabledOut(adapter.Value); HResult.ThrowIfFailed(enabledOut.Result,"IAudioAdapter.EnabledOut");
        var controller=getController(adapter.Value); HResult.ThrowIfFailed(controller.Result,"IAudioAdapter.AudioController");
        var codec=getCodec(adapter.Value); HResult.ThrowIfFailed(codec.Result,"IAudioAdapter.AudioCodec");
        var driver=getDriver(adapter.Value); HResult.ThrowIfFailed(driver.Result,"IAudioAdapter.AudioDriver");
        return new VirtualBoxMachineAudioConfiguration(enabled.Value!=0,enabledIn.Value!=0,enabledOut.Value!=0,controller.Value,codec.Value,driver.Value);
    }

    private static void ConfigureAudioAdapter<TAdapter,TController,TCodec,TDriver>(int resultCode,IntPtr ownedPointer,
        bool? enabled,bool? enabledIn,bool? enabledOut,string? controller,string? codec,string? driver,
        Func<TAdapter,int,int> setEnabled,Func<TAdapter,int,int> setEnabledIn,Func<TAdapter,int,int> setEnabledOut,
        Func<TAdapter,TController,int> setController,Func<TAdapter,TCodec,int> setCodec,Func<TAdapter,TDriver,int> setDriver,string operation)
        where TAdapter:class where TController:struct where TCodec:struct where TDriver:struct
    {
        using var adapter=AdoptAudioAdapter<TAdapter>(resultCode,ownedPointer,operation);
        if(enabled.HasValue) HResult.ThrowIfFailed(setEnabled(adapter.Value,enabled.Value?1:0),"IAudioAdapter.Enabled");
        if(enabledIn.HasValue) HResult.ThrowIfFailed(setEnabledIn(adapter.Value,enabledIn.Value?1:0),"IAudioAdapter.EnabledIn");
        if(enabledOut.HasValue) HResult.ThrowIfFailed(setEnabledOut(adapter.Value,enabledOut.Value?1:0),"IAudioAdapter.EnabledOut");
        if(controller is not null) HResult.ThrowIfFailed(setController(adapter.Value,ParseAudioEnum<TController>(controller,nameof(controller))),"IAudioAdapter.AudioController");
        if(codec is not null) HResult.ThrowIfFailed(setCodec(adapter.Value,ParseAudioEnum<TCodec>(codec,nameof(codec))),"IAudioAdapter.AudioCodec");
        if(driver is not null) HResult.ThrowIfFailed(setDriver(adapter.Value,ParseAudioEnum<TDriver>(driver,nameof(driver))),"IAudioAdapter.AudioDriver");
    }

    private static TEnum ParseAudioEnum<TEnum>(string value,string parameterName) where TEnum:struct
    {
        if(!Enum.TryParse(value,true,out TEnum parsed) || !Enum.IsDefined(typeof(TEnum),parsed))
            throw new ArgumentException($"'{value}' is not a supported {typeof(TEnum).Name} value for this VirtualBox release.",parameterName);
        return parsed;
    }

    private static ComObjectLease<TAdapter> AdoptAudioAdapter<TAdapter>(int resultCode,IntPtr ownedPointer,string operation) where TAdapter:class
    {
        if(resultCode<0){ if(ownedPointer!=IntPtr.Zero){using var abandoned=ComInterfacePointerHandle.Adopt(ownedPointer);} HResult.ThrowIfFailed(resultCode,operation); }
        if(ownedPointer==IntPtr.Zero) throw new InvalidOperationException($"{operation} succeeded but returned a null interface pointer.");
        return ComObjectLease<TAdapter>.FromOwnedIUnknown(ownedPointer);
    }

    private static ComObjectLease<TSettings> AdoptAudioSettings<TSettings>(int resultCode,IntPtr ownedPointer,string operation) where TSettings:class
    {
        if(resultCode<0){ if(ownedPointer!=IntPtr.Zero){using var abandoned=ComInterfacePointerHandle.Adopt(ownedPointer);} HResult.ThrowIfFailed(resultCode,operation); }
        if(ownedPointer==IntPtr.Zero) throw new InvalidOperationException($"{operation} succeeded but returned a null interface pointer.");
        return ComObjectLease<TSettings>.FromOwnedIUnknown(ownedPointer);
    }
}
