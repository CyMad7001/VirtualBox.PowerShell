using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace VirtualBox.Runtime;

/// <summary>
/// Owns one COM interface reference and supports typed QueryInterface operations
/// without exposing the underlying native pointer to callers.
/// </summary>
public sealed class ComInterfaceReference : IDisposable
{
    private readonly ComInterfacePointerHandle _handle;
    private int _disposed;

    private ComInterfaceReference(ComInterfacePointerHandle handle) =>
        _handle = handle ?? throw new ArgumentNullException(nameof(handle));

    /// <summary>Obtains and owns an IUnknown reference for a COM object.</summary>
    public static ComInterfaceReference FromObject(object instance)
    {
        if (instance is null) throw new ArgumentNullException(nameof(instance));
        EnsureWindows();
        return new ComInterfaceReference(
            ComInterfacePointerHandle.Adopt(Marshal.GetIUnknownForObject(instance)));
    }

    /// <summary>
    /// Queries this reference for the interface identified by T's explicit GuidAttribute.
    /// The returned reference owns the reference produced by QueryInterface.
    /// </summary>
    public ComInterfaceReference QueryInterface<T>() where T : class
    {
        ThrowIfDisposed();
        var interfaceId = GetInterfaceId<T>();
        var pointer = IntPtr.Zero;
        var addedRef = false;

        try
        {
            EnsureWindows();
            _handle.DangerousAddRef(ref addedRef);
            var result = Marshal.QueryInterface(
                _handle.DangerousGetHandle(), ref interfaceId, out pointer);
            HResult.ThrowIfFailed(result, $"QueryInterface({typeof(T).FullName})");

            if (pointer == IntPtr.Zero)
                throw new InvalidOperationException(
                    $"QueryInterface succeeded but returned a null pointer for '{typeof(T).FullName}'.");

            var owned = pointer;
            pointer = IntPtr.Zero;
            return new ComInterfaceReference(ComInterfacePointerHandle.Adopt(owned));
        }
        finally
        {
            if (pointer != IntPtr.Zero) Marshal.Release(pointer);
            if (addedRef) _handle.DangerousRelease();
        }
    }

    /// <summary>
    /// Creates or obtains a runtime callable wrapper for T. The queried native
    /// reference is consumed by the conversion and released exactly once.
    /// </summary>
    public T GetRuntimeCallableWrapper<T>() where T : class
    {
        using var queried = QueryInterface<T>();
        var ownedPointer = queried.DetachOwnedReference();
        return ComObjectMarshaller.FromOwnedIUnknown<T>(ownedPointer);
    }

    private IntPtr DetachOwnedReference()
    {
        ThrowIfDisposed();
        var addedRef = false;
        try
        {
            _handle.DangerousAddRef(ref addedRef);
            // Transfer a new reference; the SafeHandle retains and later releases its own.
            var pointer = _handle.DangerousGetHandle();
            Marshal.AddRef(pointer);
            return pointer;
        }
        finally
        {
            if (addedRef) _handle.DangerousRelease();
        }
    }

    internal static Guid GetInterfaceId<T>() where T : class
    {
        var type = typeof(T);
        if (!type.IsInterface)
            throw new ArgumentException($"'{type.FullName}' must be an interface.", nameof(T));

        var attribute = (GuidAttribute?)Attribute.GetCustomAttribute(type, typeof(GuidAttribute));
        if (attribute is null || !Guid.TryParse(attribute.Value, out var interfaceId) || interfaceId == Guid.Empty)
            throw new ArgumentException(
                $"COM interface '{type.FullName}' must declare a valid, non-empty GuidAttribute.",
                nameof(T));

        return interfaceId;
    }

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0)
            throw new ObjectDisposedException(nameof(ComInterfaceReference));
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
            _handle.Dispose();
    }

    private static void EnsureWindows()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("COM interface querying requires Windows.");
    }
}
