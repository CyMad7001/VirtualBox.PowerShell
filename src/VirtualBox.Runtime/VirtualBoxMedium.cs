using System;
using System.Threading;

namespace VirtualBox.Runtime;

/// <summary>A disposable, release-neutral handle to a VirtualBox medium.</summary>
/// <remarks>Owned handles close the medium on disposal; borrowed attachment handles only release their COM reference.</remarks>
public sealed class VirtualBoxMedium : IDisposable
{
    private readonly object _lifetimeSync = new object();
    private readonly bool _closeOnDispose;
    private object? _rawObject;

    internal VirtualBoxMedium(object rawObject, bool closeOnDispose = true)
    {
        _rawObject = rawObject ?? throw new ArgumentNullException(nameof(rawObject));
        _closeOnDispose = closeOnDispose;
        if (rawObject is not VirtualBox.Interop.V6_1_4.IMedium &&
            rawObject is not VirtualBox.Interop.V7_0_6.IMedium &&
            rawObject is not VirtualBox.Interop.V7_1_8.IMedium &&
            rawObject is not VirtualBox.Interop.V7_2_24.IMedium)
            throw new ArgumentException("The medium COM interface does not match a supported VirtualBox release family.", nameof(rawObject));
    }

    internal object RawObject => Volatile.Read(ref _rawObject) ??
        throw new ObjectDisposedException(nameof(VirtualBoxMedium));

    /// <summary>
    /// Queries this medium for a generated, release-matched COM interface and returns
    /// an independently owned interface lease.
    /// </summary>
    /// <typeparam name="TInterface">A generated COM interface with an explicit Guid attribute.</typeparam>
    /// <remarks>
    /// The returned lease must be disposed. It owns a separate COM reference, but this handle's
    /// Dispose method follows this handle's ownership mode; keep this handle open while invoking medium operations.
    /// </remarks>
    public ComObjectLease<TInterface> GetInterface<TInterface>() where TInterface : class
    {
        lock (_lifetimeSync)
        {
            var medium = _rawObject ?? throw new ObjectDisposedException(nameof(VirtualBoxMedium));
            return ComObjectLease<TInterface>.FromObject(medium);
        }
    }

    public string Id => WithMedium(
        medium => ReadBstr(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr value) => item.Id(out value), "IMedium.Id (6.1)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr value) => item.Id(out value), "IMedium.Id (7.0)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr value) => item.Id(out value), "IMedium.Id (7.1)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr value) => item.Id(out value), "IMedium.Id (7.2)"));

    public string Location => WithMedium(
        medium => ReadBstr(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr value) => item.Location(out value), "IMedium.Location (6.1)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr value) => item.Location(out value), "IMedium.Location (7.0)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr value) => item.Location(out value), "IMedium.Location (7.1)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr value) => item.Location(out value), "IMedium.Location (7.2)"));

    public string Name => WithMedium(
        medium => ReadBstr(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr value) => item.Name(out value), "IMedium.Name (6.1)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr value) => item.Name(out value), "IMedium.Name (7.0)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr value) => item.Name(out value), "IMedium.Name (7.1)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr value) => item.Name(out value), "IMedium.Name (7.2)"));

    public string Format => WithMedium(
        medium => ReadBstr(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr value) => item.Format(out value), "IMedium.Format (6.1)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr value) => item.Format(out value), "IMedium.Format (7.0)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr value) => item.Format(out value), "IMedium.Format (7.1)"),
        medium => ReadBstr(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr value) => item.Format(out value), "IMedium.Format (7.2)"));

    public VirtualBoxDeviceType DeviceType => WithMedium(
        medium => (VirtualBoxDeviceType)ReadEnum(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out VirtualBox.Interop.V6_1_4.DeviceType value) => item.DeviceType(out value), "IMedium.DeviceType (6.1)"),
        medium => (VirtualBoxDeviceType)ReadEnum(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out VirtualBox.Interop.V7_0_6.DeviceType value) => item.DeviceType(out value), "IMedium.DeviceType (7.0)"),
        medium => (VirtualBoxDeviceType)ReadEnum(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out VirtualBox.Interop.V7_1_8.DeviceType value) => item.DeviceType(out value), "IMedium.DeviceType (7.1)"),
        medium => (VirtualBoxDeviceType)ReadEnum(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out VirtualBox.Interop.V7_2_24.DeviceType value) => item.DeviceType(out value), "IMedium.DeviceType (7.2)"));

    public VirtualBoxMediumType Type => WithMedium(
        medium => (VirtualBoxMediumType)ReadEnum(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out VirtualBox.Interop.V6_1_4.MediumType value) => item.Type(out value), "IMedium.Type (6.1)"),
        medium => (VirtualBoxMediumType)ReadEnum(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out VirtualBox.Interop.V7_0_6.MediumType value) => item.Type(out value), "IMedium.Type (7.0)"),
        medium => (VirtualBoxMediumType)ReadEnum(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out VirtualBox.Interop.V7_1_8.MediumType value) => item.Type(out value), "IMedium.Type (7.1)"),
        medium => (VirtualBoxMediumType)ReadEnum(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out VirtualBox.Interop.V7_2_24.MediumType value) => item.Type(out value), "IMedium.Type (7.2)"));

    public VirtualBoxMediumState State => WithMedium(
        medium => (VirtualBoxMediumState)ReadEnum(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out VirtualBox.Interop.V6_1_4.MediumState value) => item.State(out value), "IMedium.State (6.1)"),
        medium => (VirtualBoxMediumState)ReadEnum(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out VirtualBox.Interop.V7_0_6.MediumState value) => item.State(out value), "IMedium.State (7.0)"),
        medium => (VirtualBoxMediumState)ReadEnum(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out VirtualBox.Interop.V7_1_8.MediumState value) => item.State(out value), "IMedium.State (7.1)"),
        medium => (VirtualBoxMediumState)ReadEnum(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out VirtualBox.Interop.V7_2_24.MediumState value) => item.State(out value), "IMedium.State (7.2)"));

    public long Size => WithMedium(
        medium => ReadInt64(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out long value) => item.Size(out value), "IMedium.Size (6.1)"),
        medium => ReadInt64(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out long value) => item.Size(out value), "IMedium.Size (7.0)"),
        medium => ReadInt64(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out long value) => item.Size(out value), "IMedium.Size (7.1)"),
        medium => ReadInt64(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out long value) => item.Size(out value), "IMedium.Size (7.2)"));

    public long LogicalSize => WithMedium(
        medium => ReadInt64(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out long value) => item.LogicalSize(out value), "IMedium.LogicalSize (6.1)"),
        medium => ReadInt64(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out long value) => item.LogicalSize(out value), "IMedium.LogicalSize (7.0)"),
        medium => ReadInt64(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out long value) => item.LogicalSize(out value), "IMedium.LogicalSize (7.1)"),
        medium => ReadInt64(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out long value) => item.LogicalSize(out value), "IMedium.LogicalSize (7.2)"));

    public bool IsReadOnly => WithMedium(
        medium => ReadBoolean(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out int value) => item.ReadOnly(out value), "IMedium.ReadOnly (6.1)"),
        medium => ReadBoolean(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out int value) => item.ReadOnly(out value), "IMedium.ReadOnly (7.0)"),
        medium => ReadBoolean(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out int value) => item.ReadOnly(out value), "IMedium.ReadOnly (7.1)"),
        medium => ReadBoolean(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out int value) => item.ReadOnly(out value), "IMedium.ReadOnly (7.2)"));

    public VirtualBoxMediumState RefreshState() => WithMedium(
        medium => (VirtualBoxMediumState)ReadEnum(medium, (VirtualBox.Interop.V6_1_4.IMedium item, out VirtualBox.Interop.V6_1_4.MediumState value) => item.RefreshState(out value), "IMedium.RefreshState (6.1)"),
        medium => (VirtualBoxMediumState)ReadEnum(medium, (VirtualBox.Interop.V7_0_6.IMedium item, out VirtualBox.Interop.V7_0_6.MediumState value) => item.RefreshState(out value), "IMedium.RefreshState (7.0)"),
        medium => (VirtualBoxMediumState)ReadEnum(medium, (VirtualBox.Interop.V7_1_8.IMedium item, out VirtualBox.Interop.V7_1_8.MediumState value) => item.RefreshState(out value), "IMedium.RefreshState (7.1)"),
        medium => (VirtualBoxMediumState)ReadEnum(medium, (VirtualBox.Interop.V7_2_24.IMedium item, out VirtualBox.Interop.V7_2_24.MediumState value) => item.RefreshState(out value), "IMedium.RefreshState (7.2)"));

    public void Dispose()
    {
        object? medium;
        lock (_lifetimeSync)
        {
            medium = _rawObject;
            _rawObject = null;
        }

        if (medium is null)
            return;

        if (!_closeOnDispose)
        {
            ComObjectMarshaller.Release(medium);
            return;
        }

        try
        {
            switch (medium)
            {
                case VirtualBox.Interop.V6_1_4.IMedium medium61:
                    HResult.ThrowIfFailed(medium61.Close(), "IMedium.Close (6.1)");
                    break;
                case VirtualBox.Interop.V7_0_6.IMedium medium70:
                    HResult.ThrowIfFailed(medium70.Close(), "IMedium.Close (7.0)");
                    break;
                case VirtualBox.Interop.V7_1_8.IMedium medium71:
                    HResult.ThrowIfFailed(medium71.Close(), "IMedium.Close (7.1)");
                    break;
                case VirtualBox.Interop.V7_2_24.IMedium medium72:
                    HResult.ThrowIfFailed(medium72.Close(), "IMedium.Close (7.2)");
                    break;
            }
        }
        finally
        {
            ComObjectMarshaller.Release(medium);
        }
    }

    private T WithMedium<T>(
        Func<VirtualBox.Interop.V6_1_4.IMedium, T> operation61,
        Func<VirtualBox.Interop.V7_0_6.IMedium, T> operation70,
        Func<VirtualBox.Interop.V7_1_8.IMedium, T> operation71,
        Func<VirtualBox.Interop.V7_2_24.IMedium, T> operation72)
    {
        return RawObject switch
        {
            VirtualBox.Interop.V6_1_4.IMedium medium61 => operation61(medium61),
            VirtualBox.Interop.V7_0_6.IMedium medium70 => operation70(medium70),
            VirtualBox.Interop.V7_1_8.IMedium medium71 => operation71(medium71),
            VirtualBox.Interop.V7_2_24.IMedium medium72 => operation72(medium72),
            _ => throw new NotSupportedException("The medium COM interface does not match a supported VirtualBox release family.")
        };
    }

    private delegate int GetBstr<TMedium>(TMedium medium, out IntPtr value);
    private delegate int GetEnum<TMedium, TValue>(TMedium medium, out TValue value);
    private delegate int GetInt64<TMedium>(TMedium medium, out long value);
    private delegate int GetInt32<TMedium>(TMedium medium, out int value);

    private static string ReadBstr<TMedium>(TMedium medium, GetBstr<TMedium> getter, string operation)
    {
        var result = getter(medium, out var pointer);
        if (result < 0)
        {
            if (pointer != IntPtr.Zero)
            {
                using var owned = BStrHandle.FromOwned(pointer);
            }
            HResult.ThrowIfFailed(result, operation);
        }

        using var handle = BStrHandle.FromOwned(pointer);
        return handle.ToManagedString();
    }

    private static TValue ReadEnum<TMedium, TValue>(TMedium medium, GetEnum<TMedium, TValue> getter, string operation)
    {
        HResult.ThrowIfFailed(getter(medium, out var value), operation);
        return value;
    }

    private static long ReadInt64<TMedium>(TMedium medium, GetInt64<TMedium> getter, string operation)
    {
        HResult.ThrowIfFailed(getter(medium, out var value), operation);
        return value;
    }

    private static bool ReadBoolean<TMedium>(TMedium medium, GetInt32<TMedium> getter, string operation)
    {
        HResult.ThrowIfFailed(getter(medium, out var value), operation);
        return value != 0;
    }
}
