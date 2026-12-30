using System;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

public static class HResult
{
    internal const int NotImplemented = unchecked((int)0x80004001);

    public static bool Failed(int value) => value < 0;

    public static void ThrowIfFailed(int value, string operation)
    {
        if (value >= 0) return;
        var nativeException = Marshal.GetExceptionForHR(value);
        var message = nativeException?.Message ?? "The COM operation failed.";
        throw new VirtualBoxComException(operation, value, message);
    }
}

public sealed class VirtualBoxComException : COMException
{
    public VirtualBoxComException(string operation, int hresult, string message)
        : base($"{operation} failed: {message} (HRESULT 0x{hresult:X8}).", hresult)
    {
        Operation = operation;
    }

    public string Operation { get; }
}
