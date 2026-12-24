using System;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32.SafeHandles;

namespace VirtualBox.Runtime;

/// <summary>Owns a password BSTR that is zeroed before it is freed.</summary>
public sealed class SecureBStrHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private SecureBStrHandle(IntPtr value) : base(true) => SetHandle(value);

    /// <summary>Allocates a BSTR directly from a SecureString without creating a managed plaintext string.</summary>
    public static SecureBStrHandle Allocate(SecureString? value)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("BSTR marshalling requires Windows COM Automation.");
        return new SecureBStrHandle(value is null ? Marshal.StringToBSTR(string.Empty) : Marshal.SecureStringToBSTR(value));
    }

    protected override bool ReleaseHandle()
    {
        Marshal.ZeroFreeBSTR(handle);
        return true;
    }
}
