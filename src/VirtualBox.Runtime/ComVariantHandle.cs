using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace VirtualBox.Runtime;

public sealed class ComVariantHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private const int VariantSize = 16;

    private ComVariantHandle(IntPtr value) : base(true) => SetHandle(value);

    public static ComVariantHandle FromObject(object? value)
    {
        EnsureWindows();
        var pointer = Marshal.AllocHGlobal(VariantSize);
        try
        {
            Marshal.GetNativeVariantForObject(value, pointer);
            return new ComVariantHandle(pointer);
        }
        catch
        {
            Marshal.FreeHGlobal(pointer);
            throw;
        }
    }

    public object? ToManagedObject()
    {
        EnsureWindows();
        using var lease = new SafeHandleLease(this);
        return lease.IsInvalid ? null : Marshal.GetObjectForNativeVariant(lease.DangerousGetHandle());
    }

    protected override bool ReleaseHandle()
    {
        var result = OleAutomation.VariantClear(handle);
        Marshal.FreeHGlobal(handle);
        return result >= 0;
    }

    private static void EnsureWindows()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("VARIANT marshalling requires Windows COM Automation.");
    }
}
