using System;
using System.Runtime.InteropServices;

namespace VirtualBox.Runtime;

internal static class OleAutomation
{
    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int VariantClear(IntPtr variant);

    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern IntPtr SafeArrayCreateVector(ushort variantType, int lowerBound, uint elementCount);

    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int SafeArrayDestroy(IntPtr safeArray);

    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern uint SafeArrayGetDim(IntPtr safeArray);

    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int SafeArrayGetLBound(IntPtr safeArray, uint dimension, out int lowerBound);

    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int SafeArrayGetUBound(IntPtr safeArray, uint dimension, out int upperBound);

    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int SafeArrayGetVartype(IntPtr safeArray, out ushort variantType);

    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int SafeArrayPutElement(IntPtr safeArray, [In] int[] indices, IntPtr value);

    [DllImport("oleaut32.dll", PreserveSig = true)]
    internal static extern int SafeArrayGetElement(IntPtr safeArray, [In] int[] indices, IntPtr value);
}
