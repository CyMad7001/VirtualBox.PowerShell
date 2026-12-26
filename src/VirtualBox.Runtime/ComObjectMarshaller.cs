using System;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

public static class ComObjectMarshaller
{
    public static IntPtr GetIUnknown(object instance)
    {
        if (instance is null) throw new ArgumentNullException(nameof(instance));
        EnsureWindows();
        return Marshal.GetIUnknownForObject(instance);
    }

    public static IntPtr GetInterfacePointer<T>(T instance) where T : class =>
        GetInterfacePointer(instance, typeof(T));

    /// <summary>Obtains an owned pointer to a specific COM interface implemented by an object.</summary>
    public static IntPtr GetInterfacePointer(object instance, Type interfaceType)
    {
        if (instance is null) throw new ArgumentNullException(nameof(instance));
        if (interfaceType is null) throw new ArgumentNullException(nameof(interfaceType));
        if (!interfaceType.IsInterface)
            throw new ArgumentException("The requested COM type must be an interface.", nameof(interfaceType));

        EnsureWindows();
        return Marshal.GetComInterfaceForObject(instance, interfaceType);
    }

    /// <summary>
    /// Converts an owned COM interface reference into a managed object and releases
    /// the supplied native reference exactly once, including when conversion fails.
    /// The caller must transfer ownership of one reference to this method.
    /// </summary>
    public static T FromOwnedIUnknown<T>(IntPtr ownedUnknown) where T : class
    {
        if (ownedUnknown == IntPtr.Zero)
            throw new ArgumentException("The COM interface pointer is null.", nameof(ownedUnknown));
        EnsureWindows();

        object? instance = null;
        using (var pointer = ComInterfacePointerHandle.Adopt(ownedUnknown))
        {
            try
            {
                instance = Marshal.GetObjectForIUnknown(pointer.DangerousGetHandle());
                return instance as T ?? throw new InvalidCastException(
                    $"The COM object does not support '{typeof(T).FullName}'.");
            }
            catch
            {
                if (instance is not null && Marshal.IsComObject(instance))
                    Marshal.ReleaseComObject(instance);
                throw;
            }
        }
    }

    /// <summary>
    /// Converts a COM interface pointer while consuming the caller's owned reference.
    /// Prefer <see cref="FromOwnedIUnknown{T}"/> when ownership transfer should be explicit.
    /// </summary>
    public static T FromIUnknown<T>(IntPtr unknown) where T : class => FromOwnedIUnknown<T>(unknown);

    public static void Release(object? instance)
    {
        if (instance is not null && Marshal.IsComObject(instance)) Marshal.ReleaseComObject(instance);
    }

    private static void EnsureWindows()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("COM object marshalling requires Windows.");
    }
}
