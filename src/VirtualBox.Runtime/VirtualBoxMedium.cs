using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace VirtualBox.Runtime;

/// <summary>A disposable, release-neutral handle to a VirtualBox medium.</summary>
/// <remarks>Owned handles close the medium on disposal; borrowed attachment handles only release their COM reference.</remarks>
public sealed class VirtualBoxMedium : IDisposable
{
    private static long _nextLifetimeId;
    private readonly object _lifetimeSync = new object();
    private readonly long _lifetimeId = Interlocked.Increment(ref _nextLifetimeId);
    private readonly bool _closeOnDispose;
    private readonly string _interopNamespace;
    private object? _rawObject;
    private int _activeLocks;

    internal VirtualBoxMedium(object rawObject, string interopNamespace, bool closeOnDispose = true)
    {
        if (rawObject is null) throw new ArgumentNullException(nameof(rawObject));
        if (string.IsNullOrWhiteSpace(interopNamespace)) throw new ArgumentException("A VirtualBox interop namespace is required.", nameof(interopNamespace));
        var supportsReleaseInterface = interopNamespace switch
        {
            "VirtualBox.Interop.V6_1_4" => rawObject is VirtualBox.Interop.V6_1_4.IMedium,
            "VirtualBox.Interop.V7_0_6" => rawObject is VirtualBox.Interop.V7_0_6.IMedium,
            "VirtualBox.Interop.V7_1_8" => rawObject is VirtualBox.Interop.V7_1_8.IMedium,
            "VirtualBox.Interop.V7_2_24" => rawObject is VirtualBox.Interop.V7_2_24.IMedium,
            _ => throw new NotSupportedException($"No medium wrapper is registered for interop namespace '{interopNamespace}'.")
        };
        if (!supportsReleaseInterface)
            throw new ArgumentException($"The medium COM object does not implement the requested release interface '{interopNamespace}'.", nameof(rawObject));

        _rawObject = rawObject;
        _interopNamespace = interopNamespace;
        _closeOnDispose = closeOnDispose;
    }

    internal object RawObject => Volatile.Read(ref _rawObject) ??
        throw new ObjectDisposedException(nameof(VirtualBoxMedium));

    /// <summary>Gets whether this medium handle has released its underlying COM reference.</summary>
    public bool IsDisposed => Volatile.Read(ref _rawObject) is null;

    /// <summary>Gets whether the current VirtualBox release profile safely supports IMedium.MergeTo.</summary>
    /// <remarks>The 6.1 profile is disabled because the tested 6.1.50 runtime crashes VBoxSVC's createMerge worker.</remarks>
    public bool SupportsMergeTo => _interopNamespace switch
    {
        "VirtualBox.Interop.V7_0_6" => true,
        "VirtualBox.Interop.V7_1_8" => true,
        "VirtualBox.Interop.V7_2_24" => true,
        _ => false
    };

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
            if (!string.Equals(typeof(TInterface).Namespace, _interopNamespace, StringComparison.Ordinal))
                throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this medium.", nameof(TInterface));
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

    /// <summary>Acquires a shared read lock for this medium.</summary>
    /// <returns>A disposable lock handle. Dispose it to abandon the IToken and release the lock.</returns>
    public VirtualBoxMediumLock LockRead() => WithMedium(
        medium => AcquireMediumLock(
            medium,
            (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr token) => item.LockRead(out token),
            (VirtualBox.Interop.V6_1_4.IToken token) => token.Abandon(),
            VirtualBoxMediumLockMode.Read,
            "IMedium.LockRead (6.1)"),
        medium => AcquireMediumLock(
            medium,
            (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr token) => item.LockRead(out token),
            (VirtualBox.Interop.V7_0_6.IToken token) => token.Abandon(),
            VirtualBoxMediumLockMode.Read,
            "IMedium.LockRead (7.0)"),
        medium => AcquireMediumLock(
            medium,
            (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr token) => item.LockRead(out token),
            (VirtualBox.Interop.V7_1_8.IToken token) => token.Abandon(),
            VirtualBoxMediumLockMode.Read,
            "IMedium.LockRead (7.1)"),
        medium => AcquireMediumLock(
            medium,
            (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr token) => item.LockRead(out token),
            (VirtualBox.Interop.V7_2_24.IToken token) => token.Abandon(),
            VirtualBoxMediumLockMode.Read,
            "IMedium.LockRead (7.2)"));

    /// <summary>Acquires an exclusive write lock for this medium.</summary>
    /// <returns>A disposable lock handle. Dispose it to abandon the IToken and release the lock.</returns>
    public VirtualBoxMediumLock LockWrite() => WithMedium(
        medium => AcquireMediumLock(
            medium,
            (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr token) => item.LockWrite(out token),
            (VirtualBox.Interop.V6_1_4.IToken token) => token.Abandon(),
            VirtualBoxMediumLockMode.Write,
            "IMedium.LockWrite (6.1)"),
        medium => AcquireMediumLock(
            medium,
            (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr token) => item.LockWrite(out token),
            (VirtualBox.Interop.V7_0_6.IToken token) => token.Abandon(),
            VirtualBoxMediumLockMode.Write,
            "IMedium.LockWrite (7.0)"),
        medium => AcquireMediumLock(
            medium,
            (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr token) => item.LockWrite(out token),
            (VirtualBox.Interop.V7_1_8.IToken token) => token.Abandon(),
            VirtualBoxMediumLockMode.Write,
            "IMedium.LockWrite (7.1)"),
        medium => AcquireMediumLock(
            medium,
            (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr token) => item.LockWrite(out token),
            (VirtualBox.Interop.V7_2_24.IToken token) => token.Abandon(),
            VirtualBoxMediumLockMode.Write,
            "IMedium.LockWrite (7.2)"));

    /// <summary>Creates the backing storage for this medium.</summary>
    /// <param name="logicalSize">The virtual capacity, in bytes.</param>
    /// <param name="variants">VirtualBox MediumVariant enum names. An empty list selects Standard.</param>
    /// <returns>The asynchronous storage-creation operation.</returns>
    public VirtualBoxProgress CreateBaseStorage(long logicalSize, string[]? variants = null)
    {
        if (logicalSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(logicalSize), logicalSize, "Logical size must be greater than zero.");
        return CreateBaseStorageWithVariants(logicalSize, ParseMediumVariantNames(variants));
    }

    /// <summary>Creates backing storage using strongly typed VirtualBox medium variants.</summary>
    public VirtualBoxProgress CreateBaseStorageWithVariants(long logicalSize, VirtualBoxMediumVariant[]? variants = null)
    {
        if (logicalSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(logicalSize), logicalSize, "Logical size must be greater than zero.");
        using var variantArray = ComSafeArrayMarshaller.CreateInt32Array(ToMediumVariantValues(variants));
        var variantPointer = variantArray.DangerousGetHandle();
        return InvokeProgress(
            (VirtualBox.Interop.V6_1_4.IMedium medium, out IntPtr progress) => medium.CreateBaseStorage(logicalSize, variantPointer, out progress),
            (VirtualBox.Interop.V7_0_6.IMedium medium, out IntPtr progress) => medium.CreateBaseStorage(logicalSize, variantPointer, out progress),
            (VirtualBox.Interop.V7_1_8.IMedium medium, out IntPtr progress) => medium.CreateBaseStorage(logicalSize, variantPointer, out progress),
            (VirtualBox.Interop.V7_2_24.IMedium medium, out IntPtr progress) => medium.CreateBaseStorage(logicalSize, variantPointer, out progress),
            "IMedium.CreateBaseStorage");
    }

    /// <summary>Creates an empty differencing storage unit based on this medium.</summary>
    /// <param name="target">A distinct, newly created medium in the NotCreated state.</param>
    /// <param name="variants">VirtualBox MediumVariant enum names. An empty list selects Standard.</param>
    /// <returns>The asynchronous differencing-storage operation.</returns>
    /// <remarks>Keep both medium handles alive until the returned progress operation completes.</remarks>
    public VirtualBoxProgress CreateDiffStorage(VirtualBoxMedium target, string[]? variants = null)
    {
        if (target is null) throw new ArgumentNullException(nameof(target));
        return CreateDiffStorageWithVariants(target, ParseMediumVariantNames(variants));
    }

    /// <summary>Creates an empty differencing storage unit using strongly typed medium variants.</summary>
    public VirtualBoxProgress CreateDiffStorageWithVariants(VirtualBoxMedium target, VirtualBoxMediumVariant[]? variants = null)
    {
        if (target is null) throw new ArgumentNullException(nameof(target));
        if (ReferenceEquals(this, target))
            throw new ArgumentException("A medium cannot be its own differencing target.", nameof(target));

        using var variantArray = ComSafeArrayMarshaller.CreateInt32Array(ToMediumVariantValues(variants));
        var variantPointer = variantArray.DangerousGetHandle();
        return WithMediumAndRelated(
            target, null,
            (source, targetMedium, _) => WrapProgress(source, (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, null, variantPointer,
                (VirtualBox.Interop.V6_1_4.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CreateDiffStorage(targetPointer, variantsPointer, out cloneProgress),
                out progress), "IMedium.CreateDiffStorage (6.1)"),
            (source, targetMedium, _) => WrapProgress(source, (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, null, variantPointer,
                (VirtualBox.Interop.V7_0_6.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CreateDiffStorage(targetPointer, variantsPointer, out cloneProgress),
                out progress), "IMedium.CreateDiffStorage (7.0)"),
            (source, targetMedium, _) => WrapProgress(source, (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, null, variantPointer,
                (VirtualBox.Interop.V7_1_8.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CreateDiffStorage(targetPointer, variantsPointer, out cloneProgress),
                out progress), "IMedium.CreateDiffStorage (7.1)"),
            (source, targetMedium, _) => WrapProgress(source, (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, null, variantPointer,
                (VirtualBox.Interop.V7_2_24.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CreateDiffStorage(targetPointer, variantsPointer, out cloneProgress),
                out progress), "IMedium.CreateDiffStorage (7.2)"));
    }

    /// <summary>Merges this differencing medium into the specified target medium.</summary>
    /// <param name="target">The distinct target medium to receive the merged contents.</param>
    /// <returns>The asynchronous merge operation.</returns>
    /// <remarks>
    /// Merge is destructive: on successful completion VirtualBox deletes this medium and any
    /// intermediate differencing media. This wrapper is invalidated only after the progress
    /// operation reports success. Disposing the returned progress handle waits for completion.
    /// Keep the target open until the operation completes, and dispose any other wrappers for
    /// media in the affected differencing chain. The operation is disabled for the 6.1 profile
    /// because VirtualBox 6.1.50 crashes VBoxSVC's createMerge worker when it is invoked.
    /// Check <see cref="SupportsMergeTo"/> before calling this method.
    /// </remarks>
    public VirtualBoxProgress MergeTo(VirtualBoxMedium target)
    {
        if (target is null) throw new ArgumentNullException(nameof(target));
        if (ReferenceEquals(this, target))
            throw new ArgumentException("The merge target must be a distinct medium.", nameof(target));
        if (!string.Equals(_interopNamespace, target._interopNamespace, StringComparison.Ordinal))
            throw new ArgumentException("Use source and target media from the same VirtualBox release profile.", nameof(target));
        _ = RawObject;
        _ = target.RawObject;
        if (!SupportsMergeTo)
            throw new NotSupportedException("IMedium.MergeTo is disabled for the VirtualBox 6.1 release profile because the tested 6.1.50 VBoxSVC createMerge worker crashes. Use VirtualBox 7.0 or later for this operation.");

        return WithMediumAndRelated(
            target, null,
            (source, targetMedium, _) => Merge(source, targetMedium, (VirtualBox.Interop.V6_1_4.IMedium item, IntPtr targetPointer, out IntPtr progress) => item.MergeTo(targetPointer, out progress), "IMedium.MergeTo (6.1)"),
            (source, targetMedium, _) => Merge(source, targetMedium, (VirtualBox.Interop.V7_0_6.IMedium item, IntPtr targetPointer, out IntPtr progress) => item.MergeTo(targetPointer, out progress), "IMedium.MergeTo (7.0)"),
            (source, targetMedium, _) => Merge(source, targetMedium, (VirtualBox.Interop.V7_1_8.IMedium item, IntPtr targetPointer, out IntPtr progress) => item.MergeTo(targetPointer, out progress), "IMedium.MergeTo (7.1)"),
            (source, targetMedium, _) => Merge(source, targetMedium, (VirtualBox.Interop.V7_2_24.IMedium item, IntPtr targetPointer, out IntPtr progress) => item.MergeTo(targetPointer, out progress), "IMedium.MergeTo (7.2)"));
    }

    /// <summary>Creates a clone of this medium, optionally using a specified parent for a differencing image.</summary>
    /// <param name="target">The distinct target medium to populate.</param>
    /// <param name="variants">VirtualBox MediumVariant enum names. An empty list selects Standard.</param>
    /// <param name="parent">Optional parent medium for the cloned differencing image.</param>
    /// <returns>The asynchronous clone operation.</returns>
    /// <remarks>Keep the source, target and optional parent medium handles open until the returned progress operation completes. Call <see cref="VirtualBoxProgress.WaitForCompletion(int)"/> before disposing the progress handle.</remarks>
    public VirtualBoxProgress CloneTo(VirtualBoxMedium target, string[]? variants = null, VirtualBoxMedium? parent = null)
    {
        if (target is null) throw new ArgumentNullException(nameof(target));
        if (ReferenceEquals(this, target))
            throw new ArgumentException("The clone target must be a distinct medium.", nameof(target));
        if (parent is not null && ReferenceEquals(target, parent))
            throw new ArgumentException("The clone target and parent must be distinct media.", nameof(parent));
        return CloneToWithVariants(target, ParseMediumVariantNames(variants), parent);
    }

    /// <summary>Creates a clone using strongly typed VirtualBox medium variants.</summary>
    public VirtualBoxProgress CloneToWithVariants(VirtualBoxMedium target, VirtualBoxMediumVariant[]? variants = null, VirtualBoxMedium? parent = null)
    {
        if (target is null) throw new ArgumentNullException(nameof(target));
        if (ReferenceEquals(this, target))
            throw new ArgumentException("The clone target must be a distinct medium.", nameof(target));
        if (parent is not null && ReferenceEquals(target, parent))
            throw new ArgumentException("The clone target and parent must be distinct media.", nameof(parent));

        using var variantArray = ComSafeArrayMarshaller.CreateInt32Array(ToMediumVariantValues(variants));
        var variantPointer = variantArray.DangerousGetHandle();
        return WithMediumAndRelated(
            target, parent,
            (source, targetMedium, parentMedium) => WrapProgress(source, (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, parentMedium, variantPointer,
                (VirtualBox.Interop.V6_1_4.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CloneTo(targetPointer, variantsPointer, parentPointer, out cloneProgress),
                out progress), "IMedium.CloneTo (6.1)"),
            (source, targetMedium, parentMedium) => WrapProgress(source, (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, parentMedium, variantPointer,
                (VirtualBox.Interop.V7_0_6.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CloneTo(targetPointer, variantsPointer, parentPointer, out cloneProgress),
                out progress), "IMedium.CloneTo (7.0)"),
            (source, targetMedium, parentMedium) => WrapProgress(source, (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, parentMedium, variantPointer,
                (VirtualBox.Interop.V7_1_8.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CloneTo(targetPointer, variantsPointer, parentPointer, out cloneProgress),
                out progress), "IMedium.CloneTo (7.1)"),
            (source, targetMedium, parentMedium) => WrapProgress(source, (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, parentMedium, variantPointer,
                (VirtualBox.Interop.V7_2_24.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CloneTo(targetPointer, variantsPointer, parentPointer, out cloneProgress),
                out progress), "IMedium.CloneTo (7.2)"));
    }

    /// <summary>Creates a full base-image clone of this medium.</summary>
    /// <param name="target">The distinct target medium to populate.</param>
    /// <param name="variants">VirtualBox MediumVariant enum names. An empty list selects Standard.</param>
    /// <returns>The asynchronous clone operation.</returns>
    /// <remarks>Keep the source and target medium handles open until the returned progress operation completes. Call <see cref="VirtualBoxProgress.WaitForCompletion(int)"/> before disposing the progress handle.</remarks>
    public VirtualBoxProgress CloneToBase(VirtualBoxMedium target, string[]? variants = null)
    {
        if (target is null) throw new ArgumentNullException(nameof(target));
        if (ReferenceEquals(this, target))
            throw new ArgumentException("The clone target must be a distinct medium.", nameof(target));
        return CloneToBaseWithVariants(target, ParseMediumVariantNames(variants));
    }

    /// <summary>Creates a full base-image clone using strongly typed VirtualBox medium variants.</summary>
    public VirtualBoxProgress CloneToBaseWithVariants(VirtualBoxMedium target, VirtualBoxMediumVariant[]? variants = null)
    {
        if (target is null) throw new ArgumentNullException(nameof(target));
        if (ReferenceEquals(this, target))
            throw new ArgumentException("The clone target must be a distinct medium.", nameof(target));

        using var variantArray = ComSafeArrayMarshaller.CreateInt32Array(ToMediumVariantValues(variants));
        var variantPointer = variantArray.DangerousGetHandle();
        return WithMediumAndRelated(
            target, null,
            (source, targetMedium, _) => WrapProgress(source, (VirtualBox.Interop.V6_1_4.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, null, variantPointer,
                (VirtualBox.Interop.V6_1_4.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CloneToBase(targetPointer, variantsPointer, out cloneProgress),
                out progress), "IMedium.CloneToBase (6.1)"),
            (source, targetMedium, _) => WrapProgress(source, (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, null, variantPointer,
                (VirtualBox.Interop.V7_0_6.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CloneToBase(targetPointer, variantsPointer, out cloneProgress),
                out progress), "IMedium.CloneToBase (7.0)"),
            (source, targetMedium, _) => WrapProgress(source, (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, null, variantPointer,
                (VirtualBox.Interop.V7_1_8.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CloneToBase(targetPointer, variantsPointer, out cloneProgress),
                out progress), "IMedium.CloneToBase (7.1)"),
            (source, targetMedium, _) => WrapProgress(source, (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, null, variantPointer,
                (VirtualBox.Interop.V7_2_24.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.CloneToBase(targetPointer, variantsPointer, out cloneProgress),
                out progress), "IMedium.CloneToBase (7.2)"));
    }

    /// <summary>Creates a clone and sets its logical capacity.</summary>
    /// <param name="target">The distinct target medium to populate.</param>
    /// <param name="logicalSize">The new logical capacity, in bytes.</param>
    /// <param name="variants">VirtualBox MediumVariant enum names. An empty list selects Standard.</param>
    /// <param name="parent">Optional parent medium for the cloned differencing image.</param>
    /// <returns>The asynchronous resize-and-clone operation.</returns>
    /// <remarks>This operation is available in VirtualBox 7.0 and later. Keep source, target and optional parent handles open until progress completes.</remarks>
    public VirtualBoxProgress ResizeAndCloneTo(VirtualBoxMedium target, long logicalSize, string[]? variants = null, VirtualBoxMedium? parent = null)
    {
        if (logicalSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(logicalSize), logicalSize, "Logical size must be greater than zero.");
        if (target is null) throw new ArgumentNullException(nameof(target));
        if (ReferenceEquals(this, target))
            throw new ArgumentException("The clone target must be a distinct medium.", nameof(target));
        if (parent is not null && ReferenceEquals(target, parent))
            throw new ArgumentException("The clone target and parent must be distinct media.", nameof(parent));
        return ResizeAndCloneToWithVariants(target, logicalSize, ParseMediumVariantNames(variants), parent);
    }

    /// <summary>Creates and resizes a clone using strongly typed VirtualBox medium variants.</summary>
    public VirtualBoxProgress ResizeAndCloneToWithVariants(VirtualBoxMedium target, long logicalSize, VirtualBoxMediumVariant[]? variants = null, VirtualBoxMedium? parent = null)
    {
        if (logicalSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(logicalSize), logicalSize, "Logical size must be greater than zero.");
        if (target is null) throw new ArgumentNullException(nameof(target));
        if (ReferenceEquals(this, target))
            throw new ArgumentException("The clone target must be a distinct medium.", nameof(target));
        if (parent is not null && ReferenceEquals(target, parent))
            throw new ArgumentException("The clone target and parent must be distinct media.", nameof(parent));

        using var variantArray = ComSafeArrayMarshaller.CreateInt32Array(ToMediumVariantValues(variants));
        var variantPointer = variantArray.DangerousGetHandle();
        return WithMediumAndRelated(
            target, parent,
            (source, targetMedium, parentMedium) => throw new NotSupportedException("IMedium.ResizeAndCloneTo is not available in VirtualBox 6.1."),
            (source, targetMedium, parentMedium) => WrapProgress(source, (VirtualBox.Interop.V7_0_6.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, parentMedium, variantPointer,
                (VirtualBox.Interop.V7_0_6.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.ResizeAndCloneTo(targetPointer, logicalSize, variantsPointer, parentPointer, out cloneProgress),
                out progress), "IMedium.ResizeAndCloneTo (7.0)"),
            (source, targetMedium, parentMedium) => WrapProgress(source, (VirtualBox.Interop.V7_1_8.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, parentMedium, variantPointer,
                (VirtualBox.Interop.V7_1_8.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.ResizeAndCloneTo(targetPointer, logicalSize, variantsPointer, parentPointer, out cloneProgress),
                out progress), "IMedium.ResizeAndCloneTo (7.1)"),
            (source, targetMedium, parentMedium) => WrapProgress(source, (VirtualBox.Interop.V7_2_24.IMedium item, out IntPtr progress) => InvokeClone(
                item, targetMedium, parentMedium, variantPointer,
                (VirtualBox.Interop.V7_2_24.IMedium medium, IntPtr targetPointer, IntPtr variantsPointer, IntPtr parentPointer, out IntPtr cloneProgress) => medium.ResizeAndCloneTo(targetPointer, logicalSize, variantsPointer, parentPointer, out cloneProgress),
                out progress), "IMedium.ResizeAndCloneTo (7.2)"));
    }

    public VirtualBoxProgress DeleteStorage() => InvokeProgress(
        (VirtualBox.Interop.V6_1_4.IMedium medium, out IntPtr progress) => medium.DeleteStorage(out progress),
        (VirtualBox.Interop.V7_0_6.IMedium medium, out IntPtr progress) => medium.DeleteStorage(out progress),
        (VirtualBox.Interop.V7_1_8.IMedium medium, out IntPtr progress) => medium.DeleteStorage(out progress),
        (VirtualBox.Interop.V7_2_24.IMedium medium, out IntPtr progress) => medium.DeleteStorage(out progress),
        "IMedium.DeleteStorage");

    /// <summary>Changes the logical capacity of this medium.</summary>
    /// <param name="logicalSize">The new virtual capacity, in bytes.</param>
    /// <returns>The asynchronous resize operation.</returns>
    public VirtualBoxProgress Resize(long logicalSize)
    {
        if (logicalSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(logicalSize), logicalSize, "Logical size must be greater than zero.");

        return InvokeProgress(
            (VirtualBox.Interop.V6_1_4.IMedium medium, out IntPtr progress) => medium.Resize(logicalSize, out progress),
            (VirtualBox.Interop.V7_0_6.IMedium medium, out IntPtr progress) => medium.Resize(logicalSize, out progress),
            (VirtualBox.Interop.V7_1_8.IMedium medium, out IntPtr progress) => medium.Resize(logicalSize, out progress),
            (VirtualBox.Interop.V7_2_24.IMedium medium, out IntPtr progress) => medium.Resize(logicalSize, out progress),
            "IMedium.Resize");
    }

    /// <summary>Compacts the medium's backing storage where the format supports compaction.</summary>
    /// <returns>The asynchronous compaction operation.</returns>
    public VirtualBoxProgress Compact() => InvokeProgress(
        (VirtualBox.Interop.V6_1_4.IMedium medium, out IntPtr progress) => medium.Compact(out progress),
        (VirtualBox.Interop.V7_0_6.IMedium medium, out IntPtr progress) => medium.Compact(out progress),
        (VirtualBox.Interop.V7_1_8.IMedium medium, out IntPtr progress) => medium.Compact(out progress),
        (VirtualBox.Interop.V7_2_24.IMedium medium, out IntPtr progress) => medium.Compact(out progress),
        "IMedium.Compact");

    /// <summary>Moves the medium backing file to a new location.</summary>
    /// <param name="location">The destination path or URI.</param>
    /// <returns>The asynchronous move operation.</returns>
    public VirtualBoxProgress MoveTo(string location)
    {
        if (string.IsNullOrWhiteSpace(location))
            throw new ArgumentException("A destination location is required.", nameof(location));

        using var locationHandle = BStrHandle.Allocate(location);
        var locationPointer = locationHandle.DangerousGetHandle();
        return InvokeProgress(
            (VirtualBox.Interop.V6_1_4.IMedium medium, out IntPtr progress) => medium.MoveTo(locationPointer, out progress),
            (VirtualBox.Interop.V7_0_6.IMedium medium, out IntPtr progress) => medium.MoveTo(locationPointer, out progress),
            (VirtualBox.Interop.V7_1_8.IMedium medium, out IntPtr progress) => medium.MoveTo(locationPointer, out progress),
            (VirtualBox.Interop.V7_2_24.IMedium medium, out IntPtr progress) => medium.MoveTo(locationPointer, out progress),
            "IMedium.MoveTo");
    }

    /// <summary>Releases this medium wrapper and closes the underlying medium when this wrapper owns it.</summary>
    /// <remarks>Throws <see cref="InvalidOperationException"/> while lock handles acquired through this wrapper remain active.</remarks>
    public void Dispose()
    {
        object? medium;
        lock (_lifetimeSync)
        {
            if (_activeLocks > 0)
                throw new InvalidOperationException($"Cannot dispose this medium while {_activeLocks} lock handle(s) remain active. Dispose the lock handles first.");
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
            switch (_interopNamespace)
            {
                case "VirtualBox.Interop.V6_1_4":
                    HResult.ThrowIfFailed(((VirtualBox.Interop.V6_1_4.IMedium)medium).Close(), "IMedium.Close (6.1)");
                    break;
                case "VirtualBox.Interop.V7_0_6":
                    HResult.ThrowIfFailed(((VirtualBox.Interop.V7_0_6.IMedium)medium).Close(), "IMedium.Close (7.0)");
                    break;
                case "VirtualBox.Interop.V7_1_8":
                    HResult.ThrowIfFailed(((VirtualBox.Interop.V7_1_8.IMedium)medium).Close(), "IMedium.Close (7.1)");
                    break;
                case "VirtualBox.Interop.V7_2_24":
                    HResult.ThrowIfFailed(((VirtualBox.Interop.V7_2_24.IMedium)medium).Close(), "IMedium.Close (7.2)");
                    break;
                default:
                    throw new NotSupportedException($"No medium-close adapter is registered for '{_interopNamespace}'.");
            }
        }
        finally
        {
            ComObjectMarshaller.Release(medium);
        }
    }

    private delegate int MediumProgressOperation<TMedium>(TMedium medium, out IntPtr progressPointer);
    private delegate int MediumLockOperation<TMedium>(TMedium medium, out IntPtr tokenPointer);
    private delegate int MediumCloneOperation<TMedium>(TMedium medium, IntPtr targetPointer, IntPtr variantPointer, IntPtr parentPointer, out IntPtr progressPointer);

    private VirtualBoxProgress InvokeProgress(
        MediumProgressOperation<VirtualBox.Interop.V6_1_4.IMedium> operation61,
        MediumProgressOperation<VirtualBox.Interop.V7_0_6.IMedium> operation70,
        MediumProgressOperation<VirtualBox.Interop.V7_1_8.IMedium> operation71,
        MediumProgressOperation<VirtualBox.Interop.V7_2_24.IMedium> operation72,
        string operation)
    {
        return WithMedium(
            medium => WrapProgress(medium, operation61, operation + " (6.1)"),
            medium => WrapProgress(medium, operation70, operation + " (7.0)"),
            medium => WrapProgress(medium, operation71, operation + " (7.1)"),
            medium => WrapProgress(medium, operation72, operation + " (7.2)"));
    }

    private static VirtualBoxProgress WrapProgress<TMedium>(
        TMedium medium,
        MediumProgressOperation<TMedium> operation,
        string operationName)
    {
        var result = operation(medium, out var progressPointer);
        if (result < 0)
        {
            if (progressPointer != IntPtr.Zero)
                Marshal.Release(progressPointer);
            HResult.ThrowIfFailed(result, operationName);
        }

        if (progressPointer == IntPtr.Zero)
            throw new InvalidOperationException(operationName + " succeeded without returning an IProgress interface.");

        var progress = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IProgress>(progressPointer);
        return new VirtualBoxProgress(progress);
    }

    private delegate int MediumMergeOperation<TMedium>(TMedium medium, IntPtr targetPointer, out IntPtr progressPointer);

    private VirtualBoxProgress Merge<TMedium>(TMedium source, TMedium target, MediumMergeOperation<TMedium> operation, string operationName)
        where TMedium : class
    {
        if (_activeLocks > 0)
            throw new InvalidOperationException("Cannot merge a medium while lock handles acquired through this wrapper remain active.");

        var targetPointer = IntPtr.Zero;
        IntPtr progressPointer = IntPtr.Zero;
        try
        {
            targetPointer = ComObjectMarshaller.GetInterfacePointer(target);
            var result = operation(source, targetPointer, out progressPointer);
            if (result < 0)
            {
                if (progressPointer != IntPtr.Zero)
                {
                    Marshal.Release(progressPointer);
                    progressPointer = IntPtr.Zero;
                }
                HResult.ThrowIfFailed(result, operationName);
            }
            if (progressPointer == IntPtr.Zero)
                throw new InvalidOperationException(operationName + " succeeded without returning an IProgress interface.");

            var progress = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IProgress>(progressPointer);
            progressPointer = IntPtr.Zero;
            return new VirtualBoxProgress(progress, completionAction: InvalidateAfterMerge, waitForCompletionOnDispose: true);
        }
        finally
        {
            if (progressPointer != IntPtr.Zero) Marshal.Release(progressPointer);
            if (targetPointer != IntPtr.Zero) Marshal.Release(targetPointer);
        }
    }

    private void InvalidateAfterMerge()
    {
        object? medium;
        lock (_lifetimeSync)
        {
            if (_activeLocks > 0)
                throw new InvalidOperationException("The medium cannot be invalidated while lock handles remain active.");
            medium = _rawObject;
            _rawObject = null;
        }

        // Merge has already deleted/uninitialized this medium. Release our COM reference
        // without calling IMedium.Close on an object whose storage no longer exists.
        ComObjectMarshaller.Release(medium);
    }

    private static int InvokeClone<TMedium>(
        TMedium source,
        TMedium target,
        TMedium? parent,
        IntPtr variantPointer,
        MediumCloneOperation<TMedium> operation,
        out IntPtr progressPointer)
        where TMedium : class
    {
        progressPointer = IntPtr.Zero;
        var targetPointer = IntPtr.Zero;
        var parentPointer = IntPtr.Zero;
        try
        {
            targetPointer = ComObjectMarshaller.GetInterfacePointer(target);
            if (parent is not null)
                parentPointer = ComObjectMarshaller.GetInterfacePointer(parent);
            try
            {
                return operation(source, targetPointer, variantPointer, parentPointer, out progressPointer);
            }
            catch
            {
                if (progressPointer != IntPtr.Zero)
                {
                    Marshal.Release(progressPointer);
                    progressPointer = IntPtr.Zero;
                }
                throw;
            }
        }
        finally
        {
            try { if (parentPointer != IntPtr.Zero) Marshal.Release(parentPointer); }
            finally { if (targetPointer != IntPtr.Zero) Marshal.Release(targetPointer); }
        }
    }

    private T WithMediumAndRelated<T>(
        VirtualBoxMedium target,
        VirtualBoxMedium? parent,
        Func<VirtualBox.Interop.V6_1_4.IMedium, VirtualBox.Interop.V6_1_4.IMedium, VirtualBox.Interop.V6_1_4.IMedium?, T> operation61,
        Func<VirtualBox.Interop.V7_0_6.IMedium, VirtualBox.Interop.V7_0_6.IMedium, VirtualBox.Interop.V7_0_6.IMedium?, T> operation70,
        Func<VirtualBox.Interop.V7_1_8.IMedium, VirtualBox.Interop.V7_1_8.IMedium, VirtualBox.Interop.V7_1_8.IMedium?, T> operation71,
        Func<VirtualBox.Interop.V7_2_24.IMedium, VirtualBox.Interop.V7_2_24.IMedium, VirtualBox.Interop.V7_2_24.IMedium?, T> operation72)
    {
        var wrappers = parent is null ? new[] { this, target } : new[] { this, target, parent };
        var orderedWrappers = wrappers.Distinct().OrderBy(wrapper => wrapper._lifetimeId).ToArray();
        var acquiredLocks = 0;
        try
        {
            for (; acquiredLocks < orderedWrappers.Length; acquiredLocks++)
                Monitor.Enter(orderedWrappers[acquiredLocks]._lifetimeSync);

            var sourceObject = _rawObject ?? throw new ObjectDisposedException(nameof(VirtualBoxMedium));
            var targetObject = target._rawObject ?? throw new ObjectDisposedException(nameof(target));
            var parentObject = parent is null ? null : (parent._rawObject ?? throw new ObjectDisposedException(nameof(parent)));
            if (_activeLocks > 0 || target._activeLocks > 0 || (parent is not null && parent._activeLocks > 0))
                throw new InvalidOperationException("Medium operations cannot run while source, target or parent lock handles remain active.");
            if (!string.Equals(target._interopNamespace, _interopNamespace, StringComparison.Ordinal) ||
                (parent is not null && !string.Equals(parent._interopNamespace, _interopNamespace, StringComparison.Ordinal)))
                throw new NotSupportedException("Source, target and parent media must use the same VirtualBox release profile.");

            return _interopNamespace switch
            {
                "VirtualBox.Interop.V6_1_4" => operation61((VirtualBox.Interop.V6_1_4.IMedium)sourceObject, RequireMediumInterface<VirtualBox.Interop.V6_1_4.IMedium>(targetObject, "target"), parentObject is null ? null : RequireMediumInterface<VirtualBox.Interop.V6_1_4.IMedium>(parentObject, "parent")),
                "VirtualBox.Interop.V7_0_6" => operation70((VirtualBox.Interop.V7_0_6.IMedium)sourceObject, RequireMediumInterface<VirtualBox.Interop.V7_0_6.IMedium>(targetObject, "target"), parentObject is null ? null : RequireMediumInterface<VirtualBox.Interop.V7_0_6.IMedium>(parentObject, "parent")),
                "VirtualBox.Interop.V7_1_8" => operation71((VirtualBox.Interop.V7_1_8.IMedium)sourceObject, RequireMediumInterface<VirtualBox.Interop.V7_1_8.IMedium>(targetObject, "target"), parentObject is null ? null : RequireMediumInterface<VirtualBox.Interop.V7_1_8.IMedium>(parentObject, "parent")),
                "VirtualBox.Interop.V7_2_24" => operation72((VirtualBox.Interop.V7_2_24.IMedium)sourceObject, RequireMediumInterface<VirtualBox.Interop.V7_2_24.IMedium>(targetObject, "target"), parentObject is null ? null : RequireMediumInterface<VirtualBox.Interop.V7_2_24.IMedium>(parentObject, "parent")),
                _ => throw new NotSupportedException($"No related-medium operation is registered for interop namespace '{_interopNamespace}'.")
            };
        }
        finally
        {
            for (var index = acquiredLocks - 1; index >= 0; index--)
                Monitor.Exit(orderedWrappers[index]._lifetimeSync);
        }
    }

    private static TInterface RequireMediumInterface<TInterface>(object instance, string role)
        where TInterface : class
    {
        if (instance is TInterface medium) return medium;
        throw new NotSupportedException($"The {role} medium belongs to a different VirtualBox release family.");
    }

    // Serialize every wrapper operation with Dispose so Close cannot race an in-flight COM call.
    private T WithMedium<T>(
        Func<VirtualBox.Interop.V6_1_4.IMedium, T> operation61,
        Func<VirtualBox.Interop.V7_0_6.IMedium, T> operation70,
        Func<VirtualBox.Interop.V7_1_8.IMedium, T> operation71,
        Func<VirtualBox.Interop.V7_2_24.IMedium, T> operation72)
    {
        lock (_lifetimeSync)
        {
            var medium = _rawObject ?? throw new ObjectDisposedException(nameof(VirtualBoxMedium));
            return _interopNamespace switch
            {
                "VirtualBox.Interop.V6_1_4" => operation61((VirtualBox.Interop.V6_1_4.IMedium)medium),
                "VirtualBox.Interop.V7_0_6" => operation70((VirtualBox.Interop.V7_0_6.IMedium)medium),
                "VirtualBox.Interop.V7_1_8" => operation71((VirtualBox.Interop.V7_1_8.IMedium)medium),
                "VirtualBox.Interop.V7_2_24" => operation72((VirtualBox.Interop.V7_2_24.IMedium)medium),
                _ => throw new NotSupportedException($"No medium operation is registered for interop namespace '{_interopNamespace}'.")
            };
        }
    }

    private VirtualBoxMediumLock AcquireMediumLock<TMedium, TToken>(
        TMedium medium,
        MediumLockOperation<TMedium> operation,
        Func<TToken, int> abandon,
        VirtualBoxMediumLockMode mode,
        string operationName)
        where TMedium : class
        where TToken : class
    {
        var result = operation(medium, out var tokenPointer);
        if (result < 0)
        {
            if (tokenPointer != IntPtr.Zero) Marshal.Release(tokenPointer);
            HResult.ThrowIfFailed(result, operationName);
        }

        if (tokenPointer == IntPtr.Zero)
            throw new InvalidOperationException(operationName + " succeeded without returning an IToken interface.");

        var tokenLease = ComObjectLease<TToken>.FromOwnedIUnknown(tokenPointer);
        try
        {
            var mediumLock = new VirtualBoxMediumLock(
                tokenLease,
                () => HResult.ThrowIfFailed(abandon(tokenLease.Value), "IToken.Abandon"),
                ReleaseActiveLock,
                mode);
            _activeLocks++;
            return mediumLock;
        }
        catch
        {
            tokenLease.Dispose();
            throw;
        }
    }

    private void ReleaseActiveLock()
    {
        lock (_lifetimeSync)
        {
            if (_activeLocks <= 0)
                throw new InvalidOperationException("The medium lock count is already zero.");
            _activeLocks--;
        }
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
    private static VirtualBoxMediumVariant[] ParseMediumVariantNames(string[]? variants)
    {
        if (variants is null || variants.Length == 0)
            return new[] { VirtualBoxMediumVariant.Standard };
        var parsed = new VirtualBoxMediumVariant[variants.Length];
        for (var index = 0; index < variants.Length; index++)
        {
            var name = variants[index];
            if (string.IsNullOrWhiteSpace(name) ||
                !Enum.TryParse(name.Trim(), true, out VirtualBoxMediumVariant value) ||
                !Enum.IsDefined(typeof(VirtualBoxMediumVariant), value))
            {
                throw new ArgumentException(
                    $"Unsupported VirtualBox medium variant '{name}'. Supported values: {string.Join(", ", Enum.GetNames(typeof(VirtualBoxMediumVariant)))}.",
                    nameof(variants));
            }
            parsed[index] = value;
        }
        return parsed;
    }

    private static int[] ToMediumVariantValues(VirtualBoxMediumVariant[]? variants)
    {
        if (variants is null || variants.Length == 0)
            return new[] { (int)VirtualBoxMediumVariant.Standard };
        var values = new int[variants.Length];
        for (var index = 0; index < variants.Length; index++)
        {
            if (!Enum.IsDefined(typeof(VirtualBoxMediumVariant), variants[index]))
                throw new ArgumentOutOfRangeException(nameof(variants), variants[index], "The medium variant is not defined by the VirtualBox Main API.");
            values[index] = (int)variants[index];
        }
        return values;
    }

}
