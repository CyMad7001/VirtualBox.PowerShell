using System;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

/// <summary>
/// Owns exactly one COM interface reference. The handle is internal so raw pointer
/// ownership remains an implementation detail of the runtime interop layer.
/// </summary>
internal sealed class ComInterfacePointerHandle : SafeHandle
{
    private readonly Action<IntPtr>? _releaseOverride;

    internal ComInterfacePointerHandle(IntPtr pointer, Action<IntPtr>? releaseOverride = null)
        : base(IntPtr.Zero, ownsHandle: true)
    {
        if (pointer == IntPtr.Zero)
            throw new ArgumentException("A COM interface pointer cannot be null.", nameof(pointer));

        _releaseOverride = releaseOverride;
        SetHandle(pointer);
    }

    internal static ComInterfacePointerHandle Adopt(IntPtr ownedPointer) =>
        new ComInterfacePointerHandle(ownedPointer);

    public override bool IsInvalid => handle == IntPtr.Zero;

    protected override bool ReleaseHandle()
    {
        try
        {
            if (_releaseOverride is not null)
            {
                _releaseOverride(handle);
                return true;
            }

            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return false;

            Marshal.Release(handle);
            return true;
        }
        catch
        {
            // SafeHandle release paths must not allow exceptions to escape finalization.
            return false;
        }
    }
}
