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

    public static IntPtr GetInterfacePointer<T>(T instance) where T : class
    {
        if (instance is null) throw new ArgumentNullException(nameof(instance));
        EnsureWindows();
        return Marshal.GetComInterfaceForObject(instance, typeof(T));
    }

    public static T FromIUnknown<T>(IntPtr unknown) where T : class
    {
        if (unknown == IntPtr.Zero) throw new ArgumentException("The COM interface pointer is null.", nameof(unknown));
        EnsureWindows();
        object? instance = null;
        try
        {
            instance = Marshal.GetObjectForIUnknown(unknown);
            return instance as T ?? throw new InvalidCastException($"The COM object does not support '{typeof(T).FullName}'.");
        }
        catch
        {
            if (instance is not null && Marshal.IsComObject(instance)) Marshal.ReleaseComObject(instance);
            throw;
        }
        finally
        {
            Marshal.Release(unknown);
        }
    }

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
