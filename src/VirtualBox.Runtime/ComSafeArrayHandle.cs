using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace VirtualBox.Runtime;

public sealed class ComSafeArrayHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private ComSafeArrayHandle(IntPtr value) : base(true) => SetHandle(value);

    public static ComSafeArrayHandle FromOwned(IntPtr value) => new(value);

    protected override bool ReleaseHandle() => OleAutomation.SafeArrayDestroy(handle) >= 0;
}
