using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

public static class ComSafeArrayMarshaller
{
    public static ComSafeArrayHandle CreateBstrArray(IEnumerable<string> values)
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        EnsureWindows();
        var items = values.ToArray();
        var pointer = OleAutomation.SafeArrayCreateVector((ushort)VarEnum.VT_BSTR, 0, checked((uint)items.Length));
        if (pointer == IntPtr.Zero) throw new OutOfMemoryException("SafeArrayCreateVector(VT_BSTR) returned null.");
        var handle = ComSafeArrayHandle.FromOwned(pointer);
        try
        {
            var indexPointer = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                for (var index = 0; index < items.Length; index++)
                {
                    using var bstr = BStrHandle.Allocate(items[index] ?? string.Empty);
                    Marshal.WriteInt32(indexPointer, index);
                    HResult.ThrowIfFailed(OleAutomation.SafeArrayPutElement(pointer, indexPointer, bstr.DangerousGetHandle()), "SafeArrayPutElement(VT_BSTR)");
                }
            }
            finally { Marshal.FreeHGlobal(indexPointer); }
            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>Creates an owned SAFEARRAY(VT_I4), used for COM enum arrays.</summary>
    public static ComSafeArrayHandle CreateInt32Array(IEnumerable<int> values)
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        EnsureWindows();
        var items = values.ToArray();
        var pointer = OleAutomation.SafeArrayCreateVector((ushort)VarEnum.VT_I4, 0, checked((uint)items.Length));
        if (pointer == IntPtr.Zero) throw new OutOfMemoryException("SafeArrayCreateVector(VT_I4) returned null.");
        var handle = ComSafeArrayHandle.FromOwned(pointer);
        IntPtr indexPointer = IntPtr.Zero;
        IntPtr valuePointer = IntPtr.Zero;
        try
        {
            indexPointer = Marshal.AllocHGlobal(sizeof(int));
            valuePointer = Marshal.AllocHGlobal(sizeof(int));
            for (var index = 0; index < items.Length; index++)
            {
                Marshal.WriteInt32(indexPointer, index);
                Marshal.WriteInt32(valuePointer, items[index]);
                HResult.ThrowIfFailed(OleAutomation.SafeArrayPutElement(pointer, indexPointer, valuePointer), "SafeArrayPutElement(VT_I4)");
            }
            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
        finally
        {
            if (valuePointer != IntPtr.Zero) Marshal.FreeHGlobal(valuePointer);
            if (indexPointer != IntPtr.Zero) Marshal.FreeHGlobal(indexPointer);
        }
    }

    /// <summary>Creates an owned SAFEARRAY(VT_UI1) for byte-oriented COM APIs.</summary>
    public static ComSafeArrayHandle CreateByteArray(IEnumerable<byte> values)
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        EnsureWindows();
        var items = values.ToArray();
        var pointer = OleAutomation.SafeArrayCreateVector((ushort)VarEnum.VT_UI1, 0, checked((uint)items.Length));
        if (pointer == IntPtr.Zero) throw new OutOfMemoryException("SafeArrayCreateVector(VT_UI1) returned null.");
        var handle = ComSafeArrayHandle.FromOwned(pointer);
        IntPtr indexPointer = IntPtr.Zero;
        IntPtr valuePointer = IntPtr.Zero;
        try
        {
            indexPointer = Marshal.AllocHGlobal(sizeof(int));
            valuePointer = Marshal.AllocHGlobal(sizeof(byte));
            for (var index = 0; index < items.Length; index++)
            {
                Marshal.WriteInt32(indexPointer, index);
                Marshal.WriteByte(valuePointer, items[index]);
                HResult.ThrowIfFailed(OleAutomation.SafeArrayPutElement(pointer, indexPointer, valuePointer), "SafeArrayPutElement(VT_UI1)");
            }
            return handle;
        }
        catch { handle.Dispose(); throw; }
        finally
        {
            if (valuePointer != IntPtr.Zero) Marshal.FreeHGlobal(valuePointer);
            if (indexPointer != IntPtr.Zero) Marshal.FreeHGlobal(indexPointer);
        }
    }

    public static ComSafeArrayHandle CreateInt64Array(IEnumerable<long> values)
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        EnsureWindows();
        var items = values.ToArray();
        var pointer = OleAutomation.SafeArrayCreateVector((ushort)VarEnum.VT_I8, 0, checked((uint)items.Length));
        if (pointer == IntPtr.Zero) throw new OutOfMemoryException("SafeArrayCreateVector(VT_I8) returned null.");
        var handle = ComSafeArrayHandle.FromOwned(pointer);
        try
        {
            var indexPointer = Marshal.AllocHGlobal(sizeof(int));
            var valuePointer = Marshal.AllocHGlobal(sizeof(long));
            try
            {
                for (var index = 0; index < items.Length; index++)
                {
                    Marshal.WriteInt32(indexPointer, index);
                    Marshal.WriteInt64(valuePointer, items[index]);
                    HResult.ThrowIfFailed(OleAutomation.SafeArrayPutElement(pointer, indexPointer, valuePointer), "SafeArrayPutElement(VT_I8)");
                }
            }
            finally
            {
                Marshal.FreeHGlobal(valuePointer);
                Marshal.FreeHGlobal(indexPointer);
            }
            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Creates an owned SAFEARRAY(VT_UNKNOWN). Each element is AddRef'd by
    /// SafeArrayPutElement; the temporary IUnknown reference is released immediately.
    /// </summary>
    public static ComSafeArrayHandle CreateInterfaceArray<T>(IEnumerable<T> values) where T : class
    {
        if (values is null) throw new ArgumentNullException(nameof(values));
        EnsureWindows();
        var items = values.ToArray();
        if (items.Any(item => item is null))
            throw new ArgumentException("COM interface SAFEARRAY values cannot contain null elements.", nameof(values));

        var pointer = OleAutomation.SafeArrayCreateVector((ushort)VarEnum.VT_UNKNOWN, 0, checked((uint)items.Length));
        if (pointer == IntPtr.Zero) throw new OutOfMemoryException("SafeArrayCreateVector(VT_UNKNOWN) returned null.");
        var handle = ComSafeArrayHandle.FromOwned(pointer);
        try
        {
            var indexPointer = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                for (var index = 0; index < items.Length; index++)
                {
                    var unknown = ComObjectMarshaller.GetIUnknown(items[index]);
                    try
                    {
                        Marshal.WriteInt32(indexPointer, index);
                        // VT_UNKNOWN expects the IUnknown pointer itself, not the address of an IUnknown*.
                        HResult.ThrowIfFailed(
                            OleAutomation.SafeArrayPutElement(pointer, indexPointer, unknown),
                            "SafeArrayPutElement(VT_UNKNOWN)");
                    }
                    finally
                    {
                        Marshal.Release(unknown);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(indexPointer);
            }

            return handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    public static IReadOnlyList<string> ReadBstrArray(ComSafeArrayHandle safeArray)
    {
        if (safeArray is null) throw new ArgumentNullException(nameof(safeArray));
        EnsureWindows();
        using var lease = new SafeHandleLease(safeArray);
        if (lease.IsInvalid) return Array.Empty<string>();
        ValidateType(safeArray, VarEnum.VT_BSTR);
        var (lower, count) = GetBounds(safeArray);
        var result = new List<string>(count);
        var indexPointer = Marshal.AllocHGlobal(sizeof(int));
        try
        {
            for (var offset = 0; offset < count; offset++)
            {
                var slot = Marshal.AllocHGlobal(IntPtr.Size);
                Marshal.WriteIntPtr(slot, IntPtr.Zero);
                try
                {
                    Marshal.WriteInt32(indexPointer, lower + offset);
                    HResult.ThrowIfFailed(OleAutomation.SafeArrayGetElement(safeArray.DangerousGetHandle(), indexPointer, slot), "SafeArrayGetElement(VT_BSTR)");
                    var bstr = Marshal.ReadIntPtr(slot);
                    if (bstr == IntPtr.Zero) result.Add(string.Empty);
                    else
                    {
                        try { result.Add(Marshal.PtrToStringBSTR(bstr) ?? string.Empty); }
                        finally { Marshal.FreeBSTR(bstr); }
                    }
                }
                finally { Marshal.FreeHGlobal(slot); }
            }
        }
        finally { Marshal.FreeHGlobal(indexPointer); }
        return result;
    }

    public static IReadOnlyList<int> ReadInt32Array(ComSafeArrayHandle safeArray)
    {
        if (safeArray is null) throw new ArgumentNullException(nameof(safeArray));
        EnsureWindows();
        using var lease = new SafeHandleLease(safeArray);
        if (lease.IsInvalid) return Array.Empty<int>();
        ValidateType(safeArray, VarEnum.VT_I4);
        var (lower, count) = GetBounds(safeArray);
        var result = new List<int>(count);
        IntPtr indexPointer = IntPtr.Zero;
        IntPtr valuePointer = IntPtr.Zero;
        try
        {
            indexPointer = Marshal.AllocHGlobal(sizeof(int));
            valuePointer = Marshal.AllocHGlobal(sizeof(int));
            for (var offset = 0; offset < count; offset++)
            {
                Marshal.WriteInt32(indexPointer, lower + offset);
                Marshal.WriteInt32(valuePointer, 0);
                HResult.ThrowIfFailed(OleAutomation.SafeArrayGetElement(safeArray.DangerousGetHandle(), indexPointer, valuePointer), "SafeArrayGetElement(VT_I4)");
                result.Add(Marshal.ReadInt32(valuePointer));
            }
        }
        finally
        {
            if (valuePointer != IntPtr.Zero) Marshal.FreeHGlobal(valuePointer);
            if (indexPointer != IntPtr.Zero) Marshal.FreeHGlobal(indexPointer);
        }
        return result;
    }

    /// <summary>Copies bytes from an owned or borrowed SAFEARRAY(VT_UI1).</summary>
    public static byte[] ReadByteArray(ComSafeArrayHandle safeArray)
    {
        if (safeArray is null) throw new ArgumentNullException(nameof(safeArray));
        EnsureWindows();
        using var lease = new SafeHandleLease(safeArray);
        if (lease.IsInvalid) return Array.Empty<byte>();
        ValidateType(safeArray, VarEnum.VT_UI1);
        var (lower, count) = GetBounds(safeArray);
        var result = new byte[count];
        IntPtr indexPointer = IntPtr.Zero;
        IntPtr valuePointer = IntPtr.Zero;
        try
        {
            indexPointer = Marshal.AllocHGlobal(sizeof(int));
            valuePointer = Marshal.AllocHGlobal(sizeof(byte));
            for (var offset = 0; offset < count; offset++)
            {
                Marshal.WriteInt32(indexPointer, lower + offset);
                Marshal.WriteByte(valuePointer, 0);
                HResult.ThrowIfFailed(OleAutomation.SafeArrayGetElement(safeArray.DangerousGetHandle(), indexPointer, valuePointer), "SafeArrayGetElement(VT_UI1)");
                result[offset] = Marshal.ReadByte(valuePointer);
            }
        }
        finally
        {
            if (valuePointer != IntPtr.Zero) Marshal.FreeHGlobal(valuePointer);
            if (indexPointer != IntPtr.Zero) Marshal.FreeHGlobal(indexPointer);
        }
        return result;
    }

    public static IReadOnlyList<long> ReadInt64Array(ComSafeArrayHandle safeArray)
    {
        if (safeArray is null) throw new ArgumentNullException(nameof(safeArray));
        EnsureWindows();
        using var lease = new SafeHandleLease(safeArray);
        if (lease.IsInvalid) return Array.Empty<long>();
        ValidateType(safeArray, VarEnum.VT_I8);
        var (lower, count) = GetBounds(safeArray);
        var result = new List<long>(count);
        var indexPointer = Marshal.AllocHGlobal(sizeof(int));
        var valuePointer = Marshal.AllocHGlobal(sizeof(long));
        try
        {
            for (var offset = 0; offset < count; offset++)
            {
                Marshal.WriteInt32(indexPointer, lower + offset);
                Marshal.WriteInt64(valuePointer, 0);
                HResult.ThrowIfFailed(OleAutomation.SafeArrayGetElement(safeArray.DangerousGetHandle(), indexPointer, valuePointer), "SafeArrayGetElement(VT_I8)");
                result.Add(Marshal.ReadInt64(valuePointer));
            }
        }
        finally
        {
            Marshal.FreeHGlobal(valuePointer);
            Marshal.FreeHGlobal(indexPointer);
        }
        return result;
    }

    public static IReadOnlyList<T> ReadInterfaceArray<T>(ComSafeArrayHandle safeArray) where T : class
    {
        if (safeArray is null) throw new ArgumentNullException(nameof(safeArray));
        EnsureWindows();
        using var lease = new SafeHandleLease(safeArray);
        if (lease.IsInvalid) return Array.Empty<T>();
        var variantType = GetVariantType(safeArray);
        if (variantType != (ushort)VarEnum.VT_UNKNOWN && variantType != (ushort)VarEnum.VT_DISPATCH)
            throw new InvalidOperationException($"Expected SAFEARRAY(VT_UNKNOWN/VT_DISPATCH), found VARTYPE 0x{variantType:X4}.");
        var (lower, count) = GetBounds(safeArray);
        var result = new List<T>(count);
        var indexPointer = Marshal.AllocHGlobal(sizeof(int));
        try
        {
            for (var offset = 0; offset < count; offset++)
            {
                var slot = Marshal.AllocHGlobal(IntPtr.Size);
                Marshal.WriteIntPtr(slot, IntPtr.Zero);
                try
                {
                    Marshal.WriteInt32(indexPointer, lower + offset);
                    HResult.ThrowIfFailed(OleAutomation.SafeArrayGetElement(safeArray.DangerousGetHandle(), indexPointer, slot), "SafeArrayGetElement(VT_UNKNOWN)");
                    var pointer = Marshal.ReadIntPtr(slot);
                    if (pointer == IntPtr.Zero) throw new InvalidOperationException("The COM SAFEARRAY contains a null interface element.");
                    result.Add(ComObjectMarshaller.FromIUnknown<T>(pointer));
                }
                finally { Marshal.FreeHGlobal(slot); }
            }
            return result;
        }
        catch
        {
            foreach (var item in result) ComObjectMarshaller.Release(item);
            throw;
        }
        finally { Marshal.FreeHGlobal(indexPointer); }
    }

    private static (int Lower, int Count) GetBounds(ComSafeArrayHandle safeArray)
    {
        var pointer = safeArray.DangerousGetHandle();
        var dimensions = OleAutomation.SafeArrayGetDim(pointer);
        if (dimensions != 1) throw new NotSupportedException($"Only one-dimensional SAFEARRAY values are currently supported; received {dimensions} dimensions.");
        HResult.ThrowIfFailed(OleAutomation.SafeArrayGetLBound(pointer, 1, out var lower), "SafeArrayGetLBound");
        HResult.ThrowIfFailed(OleAutomation.SafeArrayGetUBound(pointer, 1, out var upper), "SafeArrayGetUBound");
        return upper < lower ? (lower, 0) : (lower, checked(upper - lower + 1));
    }

    private static ushort GetVariantType(ComSafeArrayHandle safeArray)
    {
        HResult.ThrowIfFailed(OleAutomation.SafeArrayGetVartype(safeArray.DangerousGetHandle(), out var value), "SafeArrayGetVartype");
        return value;
    }

    private static void ValidateType(ComSafeArrayHandle safeArray, VarEnum expected)
    {
        var actual = GetVariantType(safeArray);
        if (actual != (ushort)expected)
            throw new InvalidOperationException($"Expected SAFEARRAY({expected}), found VARTYPE 0x{actual:X4}.");
    }

    private static void EnsureWindows()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("SAFEARRAY marshalling requires Windows COM Automation.");
    }
}
