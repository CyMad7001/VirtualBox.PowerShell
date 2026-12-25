using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace VirtualBox.Runtime;

/// <summary>Holds a SafeHandle reference across an operation that uses its native pointer.</summary>
internal sealed class SafeHandleLease : IDisposable
{
    private SafeHandle? _handle;

    internal SafeHandleLease(SafeHandle handle)
    {
        if (handle is null) throw new ArgumentNullException(nameof(handle));

        var added = false;
        handle.DangerousAddRef(ref added);
        if (!added) throw new ObjectDisposedException(handle.GetType().FullName);
        _handle = handle;
    }

    internal bool IsInvalid
    {
        get
        {
            var handle = _handle ?? throw new ObjectDisposedException(nameof(SafeHandleLease));
            return handle.IsInvalid;
        }
    }

    internal IntPtr DangerousGetHandle()
    {
        var handle = _handle ?? throw new ObjectDisposedException(nameof(SafeHandleLease));
        return handle.DangerousGetHandle();
    }

    public void Dispose()
    {
        var handle = Interlocked.Exchange(ref _handle, null);
        handle?.DangerousRelease();
    }
}
