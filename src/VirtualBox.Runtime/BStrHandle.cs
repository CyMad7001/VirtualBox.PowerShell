using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace VirtualBox.Runtime;

public sealed class BStrHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private BStrHandle(IntPtr value) : base(true) => SetHandle(value);

    public static BStrHandle Allocate(string value)
    {
        if (value is null) throw new ArgumentNullException(nameof(value));
        EnsureWindows();
        return new BStrHandle(Marshal.StringToBSTR(value));
    }

    public static BStrHandle FromOwned(IntPtr value) => new(value);

    public string ToManagedString()
    {
        using var lease = new SafeHandleLease(this);
        return lease.IsInvalid ? string.Empty : Marshal.PtrToStringBSTR(lease.DangerousGetHandle()) ?? string.Empty;
    }

    protected override bool ReleaseHandle()
    {
        Marshal.FreeBSTR(handle);
        return true;
    }

    private static void EnsureWindows()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("BSTR marshalling requires Windows COM Automation.");
    }
}
