using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using VirtualBox.Interop.V7_2_24;

namespace VirtualBox.Runtime;

public sealed class VirtualBoxConnection : IDisposable
{
    private readonly object _lifetimeSync = new object();
    private readonly VirtualBoxReleaseProfile _profile;
    private IVirtualBoxRuntimeAdapter? _adapter;

    private VirtualBoxConnection(IVirtualBoxRuntimeAdapter adapter, string version, VirtualBoxReleaseProfile profile)
    {
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
        _profile = profile ?? throw new ArgumentNullException(nameof(profile));
        Version = version;
    }

    public string Version { get; }

    /// <summary>
    /// Gets the raw VirtualBox 7.2 COM interface. For other release families use
    /// <see cref="RawObject"/> and cast only to the generated interface matching
    /// the selected release profile.
    /// </summary>
    public IVirtualBox Raw
    {
        get
        {
            var adapter = Adapter;
            if (!string.Equals(_profile.InteropNamespace, "VirtualBox.Interop.V7_2_24", StringComparison.Ordinal))
                throw new NotSupportedException("The Raw property exposes only the VirtualBox 7.2 interface. Use RawObject for other release families.");
            return adapter.RawObject as IVirtualBox
                ?? throw new NotSupportedException("The connected root object does not expose the VirtualBox 7.2 interface.");
        }
    }

    /// <summary>Gets the release-specific raw VirtualBox COM interface.</summary>
    public object RawObject => Adapter.RawObject;

    /// <summary>
    /// Queries the connected VirtualBox root object for a generated, release-matched
    /// COM interface and returns an independently owned runtime-callable wrapper.
    /// The caller must dispose the returned lease. The interface must be implemented
    /// by the root object; use <see cref="ComInterfaceReference"/> to query interfaces
    /// on other COM objects returned by the Main API.
    /// </summary>
    /// <typeparam name="TInterface">A generated COM interface with an explicit Guid attribute.</typeparam>
    public ComObjectLease<TInterface> GetRootInterface<TInterface>() where TInterface : class
    {
        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxConnection));
            if (!string.Equals(typeof(TInterface).Namespace, _profile.InteropNamespace, StringComparison.Ordinal))
                throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this connection.", nameof(TInterface));
            using var rootReference = ComInterfaceReference.FromObject(adapter.RawObject);
            using var interfaceReference = rootReference.QueryInterface<TInterface>();
            var wrapper = interfaceReference.GetRuntimeCallableWrapper<TInterface>();
            return new ComObjectLease<TInterface>(wrapper);
        }
    }

    public static VirtualBoxConnection Connect() => Connect("7.2.24");

    /// <summary>
    /// Connects using the generated COM contract selected by the requested API version.
    /// Supported release families are 6.1, 7.0, 7.1 and 7.2.
    /// </summary>
    public static VirtualBoxConnection Connect(string interopVersion)
    {
        var profile = VirtualBoxReleaseProfile.Resolve(interopVersion);
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            throw new PlatformNotSupportedException("VirtualBox COM automation is supported only on Windows.");

        var session = VirtualBoxComActivation.CreateVirtualBox(profile.Version);
        IVirtualBoxRuntimeAdapter? adapter = null;
        try
        {
            adapter = VirtualBoxRuntimeAdapterFactory.Create(profile, session);
            var version = adapter.Version;
            return new VirtualBoxConnection(adapter, version, profile);
        }
        catch
        {
            if (adapter is not null)
                adapter.Dispose();
            else
                session.Dispose();
            throw;
        }
    }

    public IReadOnlyList<VirtualBoxMachine> GetMachines()
    {
        var machines = Adapter.GetMachines();
        foreach (var machine in machines)
            machine.MarkRegistered();
        return machines;
    }

    public VirtualBoxMachine FindMachine(string nameOrId)
    {
        var machine = Adapter.FindMachine(nameOrId);
        machine.MarkRegistered();
        return machine;
    }

    /// <summary>Creates a machine definition. The returned machine is not registered until RegisterMachine is called.</summary>
    public VirtualBoxMachine CreateMachine(VirtualBoxMachineCreateOptions options) => Adapter.CreateMachine(options);

    /// <summary>Opens an existing machine settings file. The returned machine remains unregistered until RegisterMachine is called.</summary>
    /// <param name="settingsFile">Path to the existing VirtualBox machine settings file.</param>
    /// <param name="password">Optional SecureString password for an encrypted machine. Supported by VirtualBox 7.0 and later.</param>
    public VirtualBoxMachine OpenMachine(string settingsFile, SecureString? password = null) =>
        Adapter.OpenMachine(settingsFile, password);


    /// <summary>Opens a disk, DVD or floppy medium through the connected VirtualBox release.</summary>
    /// <param name="location">Path or URI identifying the medium.</param>
    /// <param name="deviceType">The medium device type.</param>
    /// <param name="accessMode">Whether VirtualBox should open the medium read-only or read-write.</param>
    /// <param name="forceNewUuid">Whether VirtualBox should assign a new UUID when opening the medium.</param>
    public VirtualBoxMedium OpenMedium(
        string location,
        VirtualBoxDeviceType deviceType = VirtualBoxDeviceType.HardDisk,
        VirtualBoxAccessMode accessMode = VirtualBoxAccessMode.ReadWrite,
        bool forceNewUuid = false)
    {
        if (string.IsNullOrWhiteSpace(location))
            throw new ArgumentException("A medium location is required.", nameof(location));
        if (deviceType is not VirtualBoxDeviceType.HardDisk and not VirtualBoxDeviceType.DVD and not VirtualBoxDeviceType.Floppy)
            throw new ArgumentOutOfRangeException(nameof(deviceType), deviceType, "OpenMedium supports HardDisk, DVD and Floppy media.");
        if (!Enum.IsDefined(typeof(VirtualBoxAccessMode), accessMode))
            throw new ArgumentOutOfRangeException(nameof(accessMode), accessMode, "Unknown VirtualBox medium access mode.");

        var adapter = Adapter;
        return _profile.InteropNamespace switch
        {
            "VirtualBox.Interop.V6_1_4" => OpenMediumV61((VirtualBox.Interop.V6_1_4.IVirtualBox)adapter.RawObject, location, deviceType, accessMode, forceNewUuid),
            "VirtualBox.Interop.V7_0_6" => OpenMediumV70((VirtualBox.Interop.V7_0_6.IVirtualBox)adapter.RawObject, location, deviceType, accessMode, forceNewUuid),
            "VirtualBox.Interop.V7_1_8" => OpenMediumV71((VirtualBox.Interop.V7_1_8.IVirtualBox)adapter.RawObject, location, deviceType, accessMode, forceNewUuid),
            "VirtualBox.Interop.V7_2_24" => OpenMediumV72((VirtualBox.Interop.V7_2_24.IVirtualBox)adapter.RawObject, location, deviceType, accessMode, forceNewUuid),
            _ => throw new NotSupportedException($"No medium-open adapter is registered for '{_profile.InteropNamespace}'.")
        };
    }

    private static VirtualBoxMedium OpenMediumV61(
        VirtualBox.Interop.V6_1_4.IVirtualBox virtualBox, string location,
        VirtualBoxDeviceType deviceType, VirtualBoxAccessMode accessMode, bool forceNewUuid)
    {
        using var locationHandle = BStrHandle.Allocate(location);
        var result = virtualBox.OpenMedium(locationHandle.DangerousGetHandle(),
            (VirtualBox.Interop.V6_1_4.DeviceType)(int)deviceType,
            (VirtualBox.Interop.V6_1_4.AccessMode)(int)accessMode,
            forceNewUuid ? 1 : 0, out var pointer);
        return CreateMedium<VirtualBox.Interop.V6_1_4.IMedium>(result, pointer, "IVirtualBox.OpenMedium (6.1)");
    }

    private static VirtualBoxMedium OpenMediumV70(
        VirtualBox.Interop.V7_0_6.IVirtualBox virtualBox, string location,
        VirtualBoxDeviceType deviceType, VirtualBoxAccessMode accessMode, bool forceNewUuid)
    {
        using var locationHandle = BStrHandle.Allocate(location);
        var result = virtualBox.OpenMedium(locationHandle.DangerousGetHandle(),
            (VirtualBox.Interop.V7_0_6.DeviceType)(int)deviceType,
            (VirtualBox.Interop.V7_0_6.AccessMode)(int)accessMode,
            forceNewUuid ? 1 : 0, out var pointer);
        return CreateMedium<VirtualBox.Interop.V7_0_6.IMedium>(result, pointer, "IVirtualBox.OpenMedium (7.0)");
    }

    private static VirtualBoxMedium OpenMediumV71(
        VirtualBox.Interop.V7_1_8.IVirtualBox virtualBox, string location,
        VirtualBoxDeviceType deviceType, VirtualBoxAccessMode accessMode, bool forceNewUuid)
    {
        using var locationHandle = BStrHandle.Allocate(location);
        var result = virtualBox.OpenMedium(locationHandle.DangerousGetHandle(),
            (VirtualBox.Interop.V7_1_8.DeviceType)(int)deviceType,
            (VirtualBox.Interop.V7_1_8.AccessMode)(int)accessMode,
            forceNewUuid ? 1 : 0, out var pointer);
        return CreateMedium<VirtualBox.Interop.V7_1_8.IMedium>(result, pointer, "IVirtualBox.OpenMedium (7.1)");
    }

    private static VirtualBoxMedium OpenMediumV72(
        VirtualBox.Interop.V7_2_24.IVirtualBox virtualBox, string location,
        VirtualBoxDeviceType deviceType, VirtualBoxAccessMode accessMode, bool forceNewUuid)
    {
        using var locationHandle = BStrHandle.Allocate(location);
        var result = virtualBox.OpenMedium(locationHandle.DangerousGetHandle(),
            (VirtualBox.Interop.V7_2_24.DeviceType)(int)deviceType,
            (VirtualBox.Interop.V7_2_24.AccessMode)(int)accessMode,
            forceNewUuid ? 1 : 0, out var pointer);
        return CreateMedium<VirtualBox.Interop.V7_2_24.IMedium>(result, pointer, "IVirtualBox.OpenMedium (7.2)");
    }

    private delegate int MediumCollectionGetter<TVirtualBox>(TVirtualBox virtualBox, out IntPtr safeArrayPointer);

    private static IReadOnlyList<VirtualBoxMedium> GetMediaForRelease<TVirtualBox, TMedium>(
        TVirtualBox virtualBox,
        VirtualBoxDeviceType? deviceType,
        MediumCollectionGetter<TVirtualBox> hardDisks,
        MediumCollectionGetter<TVirtualBox> dvdImages,
        MediumCollectionGetter<TVirtualBox> floppyImages)
        where TMedium : class
    {
        var result = new List<VirtualBoxMedium>();
        try
        {
            if (!deviceType.HasValue || deviceType.Value == VirtualBoxDeviceType.HardDisk)
                result.AddRange(ReadMediumCollection<TVirtualBox, TMedium>(virtualBox, hardDisks, "IVirtualBox.HardDisks"));
            if (!deviceType.HasValue || deviceType.Value == VirtualBoxDeviceType.DVD)
                result.AddRange(ReadMediumCollection<TVirtualBox, TMedium>(virtualBox, dvdImages, "IVirtualBox.DVDImages"));
            if (!deviceType.HasValue || deviceType.Value == VirtualBoxDeviceType.Floppy)
                result.AddRange(ReadMediumCollection<TVirtualBox, TMedium>(virtualBox, floppyImages, "IVirtualBox.FloppyImages"));
            return result;
        }
        catch
        {
            foreach (var medium in result)
                medium.Dispose();
            throw;
        }
    }

    private static IReadOnlyList<VirtualBoxMedium> ReadMediumCollection<TVirtualBox, TMedium>(
        TVirtualBox virtualBox,
        MediumCollectionGetter<TVirtualBox> getter,
        string operation)
        where TMedium : class
    {
        var result = getter(virtualBox, out var safeArrayPointer);
        if (result < 0)
        {
            if (safeArrayPointer != IntPtr.Zero)
                ComSafeArrayHandle.FromOwned(safeArrayPointer).Dispose();
            HResult.ThrowIfFailed(result, operation);
        }
        if (safeArrayPointer == IntPtr.Zero)
            return Array.Empty<VirtualBoxMedium>();

        using var safeArray = ComSafeArrayHandle.FromOwned(safeArrayPointer);
        var interfaces = ComSafeArrayMarshaller.ReadInterfaceArray<TMedium>(safeArray);
        var media = new List<VirtualBoxMedium>(interfaces.Count);
        var index = 0;
        try
        {
            for (; index < interfaces.Count; index++)
                media.Add(new VirtualBoxMedium(interfaces[index], typeof(TMedium).Namespace ?? throw new InvalidOperationException("The medium interface has no release namespace."), closeOnDispose: false));
            return media;
        }
        catch
        {
            foreach (var medium in media)
                medium.Dispose();
            for (; index < interfaces.Count; index++)
                ComObjectMarshaller.Release(interfaces[index]);
            throw;
        }
    }

    private static VirtualBoxMedium CreateMedium<TMedium>(int result, IntPtr pointer, string operation)
        where TMedium : class
    {
        if (result < 0)
        {
            if (pointer != IntPtr.Zero)
                Marshal.Release(pointer);
            HResult.ThrowIfFailed(result, operation);
        }
        if (pointer == IntPtr.Zero)
            throw new InvalidOperationException(operation + " succeeded without returning an IMedium interface.");

        var medium = ComObjectMarshaller.FromIUnknown<TMedium>(pointer);
        try
        {
            return new VirtualBoxMedium(medium, typeof(TMedium).Namespace ?? throw new InvalidOperationException("The medium interface has no release namespace."));
        }
        catch
        {
            ComObjectMarshaller.Release(medium);
            throw;
        }
    }

    /// <summary>Creates a new medium definition using a format supported by the connected VirtualBox installation.</summary>
    /// <param name="format">VirtualBox medium format identifier, such as VDI or VMDK.</param>
    /// <param name="location">Destination path or URI for the medium.</param>
    /// <param name="accessMode">Requested read-only or read-write access mode.</param>
    /// <param name="deviceType">The medium device type.</param>
    /// <returns>An owned medium handle. Dispose it after creating storage or completing other medium operations.</returns>
    public VirtualBoxMedium CreateMedium(
        string format,
        string location,
        VirtualBoxAccessMode accessMode = VirtualBoxAccessMode.ReadWrite,
        VirtualBoxDeviceType deviceType = VirtualBoxDeviceType.HardDisk)
    {
        if (string.IsNullOrWhiteSpace(format))
            throw new ArgumentException("A medium format identifier is required.", nameof(format));
        if (string.IsNullOrWhiteSpace(location))
            throw new ArgumentException("A medium location is required.", nameof(location));
        if (!Enum.IsDefined(typeof(VirtualBoxAccessMode), accessMode))
            throw new ArgumentOutOfRangeException(nameof(accessMode), accessMode, "Unknown VirtualBox medium access mode.");
        if (deviceType is not VirtualBoxDeviceType.HardDisk and not VirtualBoxDeviceType.DVD and not VirtualBoxDeviceType.Floppy)
            throw new ArgumentOutOfRangeException(nameof(deviceType), deviceType, "CreateMedium supports HardDisk, DVD and Floppy media.");

        var adapter = Adapter;
        return _profile.InteropNamespace switch
        {
            "VirtualBox.Interop.V6_1_4" => CreateMediumV61((VirtualBox.Interop.V6_1_4.IVirtualBox)adapter.RawObject, format, location, accessMode, deviceType),
            "VirtualBox.Interop.V7_0_6" => CreateMediumV70((VirtualBox.Interop.V7_0_6.IVirtualBox)adapter.RawObject, format, location, accessMode, deviceType),
            "VirtualBox.Interop.V7_1_8" => CreateMediumV71((VirtualBox.Interop.V7_1_8.IVirtualBox)adapter.RawObject, format, location, accessMode, deviceType),
            "VirtualBox.Interop.V7_2_24" => CreateMediumV72((VirtualBox.Interop.V7_2_24.IVirtualBox)adapter.RawObject, format, location, accessMode, deviceType),
            _ => throw new NotSupportedException($"No medium-create adapter is registered for '{_profile.InteropNamespace}'.")
        };
    }

    private static VirtualBoxMedium CreateMediumV61(
        VirtualBox.Interop.V6_1_4.IVirtualBox virtualBox, string format, string location,
        VirtualBoxAccessMode accessMode, VirtualBoxDeviceType deviceType)
    {
        using var formatHandle = BStrHandle.Allocate(format);
        using var locationHandle = BStrHandle.Allocate(location);
        var result = virtualBox.CreateMedium(formatHandle.DangerousGetHandle(), locationHandle.DangerousGetHandle(),
            (VirtualBox.Interop.V6_1_4.AccessMode)(int)accessMode,
            (VirtualBox.Interop.V6_1_4.DeviceType)(int)deviceType, out var pointer);
        return CreateMedium<VirtualBox.Interop.V6_1_4.IMedium>(result, pointer, "IVirtualBox.CreateMedium (6.1)");
    }

    private static VirtualBoxMedium CreateMediumV70(
        VirtualBox.Interop.V7_0_6.IVirtualBox virtualBox, string format, string location,
        VirtualBoxAccessMode accessMode, VirtualBoxDeviceType deviceType)
    {
        using var formatHandle = BStrHandle.Allocate(format);
        using var locationHandle = BStrHandle.Allocate(location);
        var result = virtualBox.CreateMedium(formatHandle.DangerousGetHandle(), locationHandle.DangerousGetHandle(),
            (VirtualBox.Interop.V7_0_6.AccessMode)(int)accessMode,
            (VirtualBox.Interop.V7_0_6.DeviceType)(int)deviceType, out var pointer);
        return CreateMedium<VirtualBox.Interop.V7_0_6.IMedium>(result, pointer, "IVirtualBox.CreateMedium (7.0)");
    }

    private static VirtualBoxMedium CreateMediumV71(
        VirtualBox.Interop.V7_1_8.IVirtualBox virtualBox, string format, string location,
        VirtualBoxAccessMode accessMode, VirtualBoxDeviceType deviceType)
    {
        using var formatHandle = BStrHandle.Allocate(format);
        using var locationHandle = BStrHandle.Allocate(location);
        var result = virtualBox.CreateMedium(formatHandle.DangerousGetHandle(), locationHandle.DangerousGetHandle(),
            (VirtualBox.Interop.V7_1_8.AccessMode)(int)accessMode,
            (VirtualBox.Interop.V7_1_8.DeviceType)(int)deviceType, out var pointer);
        return CreateMedium<VirtualBox.Interop.V7_1_8.IMedium>(result, pointer, "IVirtualBox.CreateMedium (7.1)");
    }

    private static VirtualBoxMedium CreateMediumV72(
        VirtualBox.Interop.V7_2_24.IVirtualBox virtualBox, string format, string location,
        VirtualBoxAccessMode accessMode, VirtualBoxDeviceType deviceType)
    {
        using var formatHandle = BStrHandle.Allocate(format);
        using var locationHandle = BStrHandle.Allocate(location);
        var result = virtualBox.CreateMedium(formatHandle.DangerousGetHandle(), locationHandle.DangerousGetHandle(),
            (VirtualBox.Interop.V7_2_24.AccessMode)(int)accessMode,
            (VirtualBox.Interop.V7_2_24.DeviceType)(int)deviceType, out var pointer);
        return CreateMedium<VirtualBox.Interop.V7_2_24.IMedium>(result, pointer, "IVirtualBox.CreateMedium (7.2)");
    }

    /// <summary>Enumerates registered hard disks, DVD images and floppy images.</summary>
    /// <param name="deviceType">Optional device type filter. When omitted, all three registered collections are returned.</param>
    /// <returns>Borrowed medium handles. Disposing a returned handle releases its COM reference but does not close or unregister the medium.</returns>
    public IReadOnlyList<VirtualBoxMedium> GetMedia(VirtualBoxDeviceType? deviceType = null)
    {
        if (deviceType.HasValue && !Enum.IsDefined(typeof(VirtualBoxDeviceType), deviceType.Value))
            throw new ArgumentOutOfRangeException(nameof(deviceType), deviceType, "Unknown VirtualBox medium device type.");

        var adapter = Adapter;
        return _profile.InteropNamespace switch
        {
            "VirtualBox.Interop.V6_1_4" => GetMediaForRelease<VirtualBox.Interop.V6_1_4.IVirtualBox, VirtualBox.Interop.V6_1_4.IMedium>(
                (VirtualBox.Interop.V6_1_4.IVirtualBox)adapter.RawObject, deviceType,
                (VirtualBox.Interop.V6_1_4.IVirtualBox value, out IntPtr pointer) => value.HardDisks(out pointer),
                (VirtualBox.Interop.V6_1_4.IVirtualBox value, out IntPtr pointer) => value.DVDImages(out pointer),
                (VirtualBox.Interop.V6_1_4.IVirtualBox value, out IntPtr pointer) => value.FloppyImages(out pointer)),
            "VirtualBox.Interop.V7_0_6" => GetMediaForRelease<VirtualBox.Interop.V7_0_6.IVirtualBox, VirtualBox.Interop.V7_0_6.IMedium>(
                (VirtualBox.Interop.V7_0_6.IVirtualBox)adapter.RawObject, deviceType,
                (VirtualBox.Interop.V7_0_6.IVirtualBox value, out IntPtr pointer) => value.HardDisks(out pointer),
                (VirtualBox.Interop.V7_0_6.IVirtualBox value, out IntPtr pointer) => value.DVDImages(out pointer),
                (VirtualBox.Interop.V7_0_6.IVirtualBox value, out IntPtr pointer) => value.FloppyImages(out pointer)),
            "VirtualBox.Interop.V7_1_8" => GetMediaForRelease<VirtualBox.Interop.V7_1_8.IVirtualBox, VirtualBox.Interop.V7_1_8.IMedium>(
                (VirtualBox.Interop.V7_1_8.IVirtualBox)adapter.RawObject, deviceType,
                (VirtualBox.Interop.V7_1_8.IVirtualBox value, out IntPtr pointer) => value.HardDisks(out pointer),
                (VirtualBox.Interop.V7_1_8.IVirtualBox value, out IntPtr pointer) => value.DVDImages(out pointer),
                (VirtualBox.Interop.V7_1_8.IVirtualBox value, out IntPtr pointer) => value.FloppyImages(out pointer)),
            "VirtualBox.Interop.V7_2_24" => GetMediaForRelease<VirtualBox.Interop.V7_2_24.IVirtualBox, VirtualBox.Interop.V7_2_24.IMedium>(
                (VirtualBox.Interop.V7_2_24.IVirtualBox)adapter.RawObject, deviceType,
                (VirtualBox.Interop.V7_2_24.IVirtualBox value, out IntPtr pointer) => value.HardDisks(out pointer),
                (VirtualBox.Interop.V7_2_24.IVirtualBox value, out IntPtr pointer) => value.DVDImages(out pointer),
                (VirtualBox.Interop.V7_2_24.IVirtualBox value, out IntPtr pointer) => value.FloppyImages(out pointer)),
            _ => throw new NotSupportedException($"No medium enumeration adapter is registered for '{_profile.InteropNamespace}'.")
        };
    }

    /// <summary>Finds a registered medium by its VirtualBox UUID.</summary>
    /// <param name="id">The medium UUID.</param>
    /// <returns>A borrowed medium handle, or null when no registered medium has that UUID.</returns>
    public VirtualBoxMedium? FindMedium(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("A medium UUID is required.", nameof(id));

        var media = GetMedia();
        VirtualBoxMedium? match = null;
        try
        {
            foreach (var medium in media)
            {
                if (string.Equals(medium.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    match = medium;
                    break;
                }
            }
            return match;
        }
        finally
        {
            foreach (var medium in media)
            {
                if (!ReferenceEquals(medium, match))
                    medium.Dispose();
            }
        }
    }

    /// <summary>Registers a machine previously created or opened by this release-matched connection.</summary>
    public void RegisterMachine(VirtualBoxMachine machine)
    {
        Adapter.RegisterMachine(machine);
        machine.MarkRegistered();
    }

    public string HomeFolder => Adapter.HomeFolder;

    /// <summary>Gets the host as the 7.2 interface. Use GetHostObject for other releases.</summary>
    public ComObjectLease<IHost> GetHost()
    {
        var adapter = Adapter;
        if (!string.Equals(_profile.InteropNamespace, "VirtualBox.Interop.V7_2_24", StringComparison.Ordinal))
            throw new NotSupportedException("GetHost exposes only the VirtualBox 7.2 interface. Use GetHostInterface<TInterface> for other release families.");
        var value = adapter.GetHostObject();
        if (value is IHost host)
            return new ComObjectLease<IHost>(host);

        ComObjectMarshaller.Release(value);
        throw new NotSupportedException("The typed GetHost method exposes only the VirtualBox 7.2 interface. Use GetHostObject for other release families.");
    }

    public ComObjectLease<object> GetHostObject() => new ComObjectLease<object>(Adapter.GetHostObject());

    /// <summary>Queries the host COM object for a generated interface from the selected VirtualBox release.</summary>
    /// <typeparam name="TInterface">A generated COM interface with an explicit Guid attribute.</typeparam>
    /// <remarks>The returned interface lease owns an independent COM reference and must be disposed.</remarks>
    public ComObjectLease<TInterface> GetHostInterface<TInterface>() where TInterface : class
    {
        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxConnection));
            if (!string.Equals(typeof(TInterface).Namespace, _profile.InteropNamespace, StringComparison.Ordinal))
                throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this connection.", nameof(TInterface));
            using var host = new ComObjectLease<object>(adapter.GetHostObject());
            return host.QueryInterface<TInterface>();
        }
    }

    private delegate int AddUSBDeviceSourceCall(IntPtr backend, IntPtr id, IntPtr address,
        IntPtr propertyNames, IntPtr propertyValues);
    private delegate int RemoveUSBDeviceSourceCall(IntPtr id);

    /// <summary>Adds a USB device source to the host.</summary>
    /// <param name="backend">Backend identifier used to connect to the source.</param>
    /// <param name="id">Unique identifier used to remove the source later.</param>
    /// <param name="address">Backend-specific source address.</param>
    /// <param name="propertyNames">Optional property names. VirtualBox currently documents these as unused.</param>
    /// <param name="propertyValues">Optional property values corresponding one-to-one with property names.</param>
    public void AddHostUSBDeviceSource(string backend, string id, string address,
        IReadOnlyList<string>? propertyNames = null, IReadOnlyList<string>? propertyValues = null)
    {
        if (string.IsNullOrWhiteSpace(backend)) throw new ArgumentException("A USB source backend is required.", nameof(backend));
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A unique USB source identifier is required.", nameof(id));
        if (address is null) throw new ArgumentNullException(nameof(address));

        var names = propertyNames ?? Array.Empty<string>();
        var values = propertyValues ?? Array.Empty<string>();
        if (names.Count != values.Count)
            throw new ArgumentException("USB source property names and values must contain the same number of entries.", nameof(propertyValues));
        if (names.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("USB source property names cannot be null, empty or whitespace.", nameof(propertyNames));
        if (values.Any(value => value is null))
            throw new ArgumentException("USB source property values cannot contain null entries.", nameof(propertyValues));

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    AddHostUSBDeviceSourceCore((b, i, a, n, v) => host.Value.AddUSBDeviceSource(b, i, a, n, v), backend, id, address, names, values);
                return;
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    AddHostUSBDeviceSourceCore((b, i, a, n, v) => host.Value.AddUSBDeviceSource(b, i, a, n, v), backend, id, address, names, values);
                return;
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    AddHostUSBDeviceSourceCore((b, i, a, n, v) => host.Value.AddUSBDeviceSource(b, i, a, n, v), backend, id, address, names, values);
                return;
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    AddHostUSBDeviceSourceCore((b, i, a, n, v) => host.Value.AddUSBDeviceSource(b, i, a, n, v), backend, id, address, names, values);
                return;
            default:
                throw new NotSupportedException($"USB device sources are not supported by '{_profile.InteropNamespace}'.");
        }
    }

    private static void AddHostUSBDeviceSourceCore(AddUSBDeviceSourceCall add, string backend, string id,
        string address, IReadOnlyList<string> propertyNames, IReadOnlyList<string> propertyValues)
    {
        using var backendBstr = BStrHandle.Allocate(backend);
        using var idBstr = BStrHandle.Allocate(id);
        using var addressBstr = BStrHandle.Allocate(address);
        using var namesArray = ComSafeArrayMarshaller.CreateBstrArray(propertyNames);
        using var valuesArray = ComSafeArrayMarshaller.CreateBstrArray(propertyValues);
        HResult.ThrowIfFailed(add(backendBstr.DangerousGetHandle(), idBstr.DangerousGetHandle(),
            addressBstr.DangerousGetHandle(), namesArray.DangerousGetHandle(), valuesArray.DangerousGetHandle()),
            "IHost.AddUSBDeviceSource");
    }

    /// <summary>Removes a USB device source previously added to the host.</summary>
    /// <param name="id">Identifier supplied to AddHostUSBDeviceSource.</param>
    public void RemoveHostUSBDeviceSource(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A USB source identifier is required.", nameof(id));

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    RemoveHostUSBDeviceSourceCore(value => host.Value.RemoveUSBDeviceSource(value), id);
                return;
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    RemoveHostUSBDeviceSourceCore(value => host.Value.RemoveUSBDeviceSource(value), id);
                return;
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    RemoveHostUSBDeviceSourceCore(value => host.Value.RemoveUSBDeviceSource(value), id);
                return;
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    RemoveHostUSBDeviceSourceCore(value => host.Value.RemoveUSBDeviceSource(value), id);
                return;
            default:
                throw new NotSupportedException($"USB device sources are not supported by '{_profile.InteropNamespace}'.");
        }
    }

    private static void RemoveHostUSBDeviceSourceCore(RemoveUSBDeviceSourceCall remove, string id)
    {
        using var idBstr = BStrHandle.Allocate(id);
        HResult.ThrowIfFailed(remove(idBstr.DangerousGetHandle()), "IHost.RemoveUSBDeviceSource");
    }

    /// <summary>Finds a host DVD drive by its VirtualBox-reported name.</summary>
    /// <param name="name">The host DVD drive name, as returned by the host drive snapshot.</param>
    /// <returns>A release-matched medium handle that releases its COM reference on disposal without closing the host drive.</returns>
    public VirtualBoxMedium FindHostDVDDrive(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A host DVD drive name is required.", nameof(name));
        return _profile.InteropNamespace switch
        {
            "VirtualBox.Interop.V6_1_4" => FindHostDrive<VirtualBox.Interop.V6_1_4.IHost, VirtualBox.Interop.V6_1_4.IMedium>(name,
                (VirtualBox.Interop.V6_1_4.IHost host, IntPtr value, out IntPtr result) => host.FindHostDVDDrive(value, out result), "IHost.FindHostDVDDrive (6.1)"),
            "VirtualBox.Interop.V7_0_6" => FindHostDrive<VirtualBox.Interop.V7_0_6.IHost, VirtualBox.Interop.V7_0_6.IMedium>(name,
                (VirtualBox.Interop.V7_0_6.IHost host, IntPtr value, out IntPtr result) => host.FindHostDVDDrive(value, out result), "IHost.FindHostDVDDrive (7.0)"),
            "VirtualBox.Interop.V7_1_8" => FindHostDrive<VirtualBox.Interop.V7_1_8.IHost, VirtualBox.Interop.V7_1_8.IMedium>(name,
                (VirtualBox.Interop.V7_1_8.IHost host, IntPtr value, out IntPtr result) => host.FindHostDVDDrive(value, out result), "IHost.FindHostDVDDrive (7.1)"),
            "VirtualBox.Interop.V7_2_24" => FindHostDrive<VirtualBox.Interop.V7_2_24.IHost, VirtualBox.Interop.V7_2_24.IMedium>(name,
                (VirtualBox.Interop.V7_2_24.IHost host, IntPtr value, out IntPtr result) => host.FindHostDVDDrive(value, out result), "IHost.FindHostDVDDrive (7.2)"),
            _ => throw new NotSupportedException($"No host DVD finder is registered for '{_profile.InteropNamespace}'.")
        };
    }

    /// <summary>Finds a host floppy drive by its VirtualBox-reported name.</summary>
    /// <param name="name">The host floppy drive name, as returned by the host drive snapshot.</param>
    /// <returns>A release-matched medium handle that releases its COM reference on disposal without closing the host drive.</returns>
    public VirtualBoxMedium FindHostFloppyDrive(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A host floppy drive name is required.", nameof(name));
        return _profile.InteropNamespace switch
        {
            "VirtualBox.Interop.V6_1_4" => FindHostDrive<VirtualBox.Interop.V6_1_4.IHost, VirtualBox.Interop.V6_1_4.IMedium>(name,
                (VirtualBox.Interop.V6_1_4.IHost host, IntPtr value, out IntPtr result) => host.FindHostFloppyDrive(value, out result), "IHost.FindHostFloppyDrive (6.1)"),
            "VirtualBox.Interop.V7_0_6" => FindHostDrive<VirtualBox.Interop.V7_0_6.IHost, VirtualBox.Interop.V7_0_6.IMedium>(name,
                (VirtualBox.Interop.V7_0_6.IHost host, IntPtr value, out IntPtr result) => host.FindHostFloppyDrive(value, out result), "IHost.FindHostFloppyDrive (7.0)"),
            "VirtualBox.Interop.V7_1_8" => FindHostDrive<VirtualBox.Interop.V7_1_8.IHost, VirtualBox.Interop.V7_1_8.IMedium>(name,
                (VirtualBox.Interop.V7_1_8.IHost host, IntPtr value, out IntPtr result) => host.FindHostFloppyDrive(value, out result), "IHost.FindHostFloppyDrive (7.1)"),
            "VirtualBox.Interop.V7_2_24" => FindHostDrive<VirtualBox.Interop.V7_2_24.IHost, VirtualBox.Interop.V7_2_24.IMedium>(name,
                (VirtualBox.Interop.V7_2_24.IHost host, IntPtr value, out IntPtr result) => host.FindHostFloppyDrive(value, out result), "IHost.FindHostFloppyDrive (7.2)"),
            _ => throw new NotSupportedException($"No host floppy finder is registered for '{_profile.InteropNamespace}'.")
        };
    }

    private delegate int HostMediumFinder<THost>(THost host, IntPtr name, out IntPtr result);

    private VirtualBoxMedium FindHostDrive<THost, TMedium>(string name, HostMediumFinder<THost> finder, string operation)
        where THost : class
        where TMedium : class
    {
        using var host = GetHostInterface<THost>();
        using var nameHandle = BStrHandle.Allocate(name);
        var result = finder(host.Value, nameHandle.DangerousGetHandle(), out var pointer);
        return CreateHostDriveMedium<TMedium>(result, pointer, operation);
    }

    private static VirtualBoxMedium CreateHostDriveMedium<TMedium>(int result, IntPtr pointer, string operation)
        where TMedium : class
    {
        if (result < 0)
        {
            if (pointer != IntPtr.Zero)
                Marshal.Release(pointer);
            HResult.ThrowIfFailed(result, operation);
        }
        if (pointer == IntPtr.Zero)
            throw new InvalidOperationException(operation + " succeeded without returning an IMedium interface.");

        var medium = ComObjectMarshaller.FromIUnknown<TMedium>(pointer);
        try
        {
            return new VirtualBoxMedium(medium, typeof(TMedium).Namespace ?? throw new InvalidOperationException("The medium interface has no release namespace."), closeOnDispose: false);
        }
        catch
        {
            ComObjectMarshaller.Release(medium);
            throw;
        }
    }

    /// <summary>Gets a backend-specific property value for a host audio device.</summary>
    /// <param name="deviceId">The UUID of the host audio device.</param>
    /// <param name="key">The backend-specific property key.</param>
    /// <returns>The property value returned by the host audio backend.</returns>
    /// <exception cref="NotSupportedException">The connected VirtualBox release does not expose host audio devices.</exception>
    /// <exception cref="KeyNotFoundException">No host audio device with the supplied ID exists.</exception>
    public string GetHostAudioDeviceProperty(string deviceId, string key)
    {
        if (string.IsNullOrWhiteSpace(deviceId)) throw new ArgumentException("A host audio device ID is required.", nameof(deviceId));
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("A host audio device property key is required.", nameof(key));

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return ReadHostAudioDeviceProperty(host.Value,
                        (VirtualBox.Interop.V7_0_6.IHost value, out IntPtr result) => value.AudioDevices(out result),
                        (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, out IntPtr result) => value.Id(out result),
                        (VirtualBox.Interop.V7_0_6.IHostAudioDevice value, IntPtr propertyKey, out IntPtr result) => value.GetProperty(propertyKey, out result),
                        deviceId, key);
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return ReadHostAudioDeviceProperty(host.Value,
                        (VirtualBox.Interop.V7_1_8.IHost value, out IntPtr result) => value.AudioDevices(out result),
                        (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, out IntPtr result) => value.Id(out result),
                        (VirtualBox.Interop.V7_1_8.IHostAudioDevice value, IntPtr propertyKey, out IntPtr result) => value.GetProperty(propertyKey, out result),
                        deviceId, key);
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return ReadHostAudioDeviceProperty(host.Value,
                        (VirtualBox.Interop.V7_2_24.IHost value, out IntPtr result) => value.AudioDevices(out result),
                        (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, out IntPtr result) => value.Id(out result),
                        (VirtualBox.Interop.V7_2_24.IHostAudioDevice value, IntPtr propertyKey, out IntPtr result) => value.GetProperty(propertyKey, out result),
                        deviceId, key);
            default:
                throw new NotSupportedException("Host audio device properties are not supported by VirtualBox 6.1; IHost.AudioDevices and IHostAudioDevice.GetProperty were introduced in 7.0.");
        }
    }

    private delegate int HostAudioDeviceArrayGetter<THost>(THost host, out IntPtr result);
    private delegate int HostAudioDeviceIdGetter<TDevice>(TDevice device, out IntPtr result);
    private delegate int HostAudioDevicePropertyGetter<TDevice>(TDevice device, IntPtr key, out IntPtr result);

    private static string ReadHostAudioDeviceProperty<THost, TDevice>(THost host,
        HostAudioDeviceArrayGetter<THost> getDevices, HostAudioDeviceIdGetter<TDevice> getId,
        HostAudioDevicePropertyGetter<TDevice> getProperty, string deviceId, string key)
        where TDevice : class
    {
        var arrayResult = getDevices(host, out var arrayPointer);
        using var array = ComSafeArrayHandle.FromOwned(arrayPointer);
        HResult.ThrowIfFailed(arrayResult, "IHost.AudioDevices");
        using var propertyKey = BStrHandle.Allocate(key);
        var devices = ComSafeArrayMarshaller.ReadInterfaceArray<TDevice>(array);
        try
        {
            foreach (var device in devices)
            {
                var idResult = getId(device, out var idPointer);
                var id = ReadOwnedHostBstr(idResult, idPointer, "IHostAudioDevice.Id");
                if (!string.Equals(id, deviceId, StringComparison.Ordinal)) continue;

                var propertyResult = getProperty(device, propertyKey.DangerousGetHandle(), out var valuePointer);
                return ReadOwnedHostBstr(propertyResult, valuePointer, "IHostAudioDevice.GetProperty");
            }

            throw new KeyNotFoundException($"Host audio device '{deviceId}' was not found.");
        }
        finally
        {
            foreach (var device in devices)
                ComObjectMarshaller.Release(device);
        }
    }

    /// <summary>Gets a release-neutral snapshot of host hardware and operating-system information.</summary>
    public VirtualBoxHost GetHostInfo() => Adapter.GetHost();

    /// <summary>Gets the speed in MHz of the specified host processor.</summary>
    public uint GetHostProcessorSpeed(uint cpuId)
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.GetProcessorSpeed(cpuId, out var speed), "IHost.GetProcessorSpeed");
                    return speed;
                }
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.GetProcessorSpeed(cpuId, out var speed), "IHost.GetProcessorSpeed");
                    return speed;
                }
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.GetProcessorSpeed(cpuId, out var speed), "IHost.GetProcessorSpeed");
                    return speed;
                }
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.GetProcessorSpeed(cpuId, out var speed), "IHost.GetProcessorSpeed");
                    return speed;
                }
            default:
                throw new NotSupportedException($"Host processor queries are not supported by '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Determines whether the host supports a processor feature.</summary>
    public bool IsHostProcessorFeatureSupported(VirtualBoxProcessorFeature feature)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxProcessorFeature), feature))
            throw new ArgumentOutOfRangeException(nameof(feature));
        if (_profile.InteropNamespace == "VirtualBox.Interop.V6_1_4" && feature == VirtualBoxProcessorFeature.VirtVmsaveVmload)
            throw new NotSupportedException("VirtVmsaveVmload is not defined by the VirtualBox 6.1.4 API.");

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.GetProcessorFeature((VirtualBox.Interop.V6_1_4.ProcessorFeature)(int)feature, out var supported), "IHost.GetProcessorFeature");
                    return supported != 0;
                }
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.GetProcessorFeature((VirtualBox.Interop.V7_0_6.ProcessorFeature)(int)feature, out var supported), "IHost.GetProcessorFeature");
                    return supported != 0;
                }
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.GetProcessorFeature((VirtualBox.Interop.V7_1_8.ProcessorFeature)(int)feature, out var supported), "IHost.GetProcessorFeature");
                    return supported != 0;
                }
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.GetProcessorFeature((VirtualBox.Interop.V7_2_24.ProcessorFeature)(int)feature, out var supported), "IHost.GetProcessorFeature");
                    return supported != 0;
                }
            default:
                throw new NotSupportedException($"Host processor queries are not supported by '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Gets the host processor description for the specified CPU identifier.</summary>
    public string GetHostProcessorDescription(uint cpuId)
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                {
                    var result = host.Value.GetProcessorDescription(cpuId, out var pointer);
                    return ReadOwnedHostBstr(result, pointer, "IHost.GetProcessorDescription");
                }
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                {
                    var result = host.Value.GetProcessorDescription(cpuId, out var pointer);
                    return ReadOwnedHostBstr(result, pointer, "IHost.GetProcessorDescription");
                }
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                {
                    var result = host.Value.GetProcessorDescription(cpuId, out var pointer);
                    return ReadOwnedHostBstr(result, pointer, "IHost.GetProcessorDescription");
                }
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                {
                    var result = host.Value.GetProcessorDescription(cpuId, out var pointer);
                    return ReadOwnedHostBstr(result, pointer, "IHost.GetProcessorDescription");
                }
            default:
                throw new NotSupportedException($"Host processor queries are not supported by '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Generates a VirtualBox-formatted MAC address without changing host configuration.</summary>
    public string GenerateHostMacAddress()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                {
                    var result = host.Value.GenerateMACAddress(out var pointer);
                    return ReadOwnedHostBstr(result, pointer, "IHost.GenerateMACAddress");
                }
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                {
                    var result = host.Value.GenerateMACAddress(out var pointer);
                    return ReadOwnedHostBstr(result, pointer, "IHost.GenerateMACAddress");
                }
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                {
                    var result = host.Value.GenerateMACAddress(out var pointer);
                    return ReadOwnedHostBstr(result, pointer, "IHost.GenerateMACAddress");
                }
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                {
                    var result = host.Value.GenerateMACAddress(out var pointer);
                    return ReadOwnedHostBstr(result, pointer, "IHost.GenerateMACAddress");
                }
            default:
                throw new NotSupportedException($"Host MAC generation is not supported by '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Gets the host UTC time as a DateTimeOffset.</summary>
    public DateTimeOffset GetHostUtcTime()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.UTCTime(out var value), "IHost.UTCTime");
                    return DateTimeOffset.FromUnixTimeMilliseconds(value);
                }
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.UTCTime(out var value), "IHost.UTCTime");
                    return DateTimeOffset.FromUnixTimeMilliseconds(value);
                }
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.UTCTime(out var value), "IHost.UTCTime");
                    return DateTimeOffset.FromUnixTimeMilliseconds(value);
                }
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.UTCTime(out var value), "IHost.UTCTime");
                    return DateTimeOffset.FromUnixTimeMilliseconds(value);
                }
            default:
                throw new NotSupportedException($"Host UTC time is not supported by '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Gets the host platform architecture. Available from VirtualBox 7.1.8.</summary>
    public VirtualBoxHostPlatformArchitecture GetHostArchitecture()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.Architecture(out var value), "IHost.Architecture");
                    return (VirtualBoxHostPlatformArchitecture)(int)value;
                }
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.Architecture(out var value), "IHost.Architecture");
                    return (VirtualBoxHostPlatformArchitecture)(int)value;
                }
            default:
                throw new NotSupportedException("IHost.Architecture is available from VirtualBox 7.1.8.");
        }
    }

    /// <summary>Queries a host CPU CPUID leaf. Available on X86 platform hosts from VirtualBox 7.1.8.</summary>
    public VirtualBoxHostCpuIdLeaf GetHostProcessorCpuidLeaf(uint cpuId, uint leaf, uint subLeaf)
    {
        if (_profile.InteropNamespace != "VirtualBox.Interop.V7_1_8" && _profile.InteropNamespace != "VirtualBox.Interop.V7_2_24")
            throw new NotSupportedException("Host CPUID queries are available from VirtualBox 7.1.8.");
        var architecture = GetHostArchitecture();
        if (architecture != VirtualBoxHostPlatformArchitecture.X86)
            throw new NotSupportedException($"Host CPUID queries are not available for platform architecture '{architecture}'.");

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V7_1_8":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>();
                var result = host.Value.X86(out var pointer);
                if (pointer == IntPtr.Zero)
                {
                    HResult.ThrowIfFailed(result, "IHost.X86");
                    throw new InvalidOperationException("IHost.X86 returned a null interface pointer.");
                }
                using var x86 = ComObjectLease<VirtualBox.Interop.V7_1_8.IHostX86>.FromOwnedIUnknown(pointer);
                HResult.ThrowIfFailed(result, "IHost.X86");
                HResult.ThrowIfFailed(x86.Value.GetProcessorCPUIDLeaf(cpuId, leaf, subLeaf, out var eax, out var ebx, out var ecx, out var edx), "IHostX86.GetProcessorCPUIDLeaf");
                return new VirtualBoxHostCpuIdLeaf(cpuId, leaf, subLeaf, eax, ebx, ecx, edx);
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>();
                var result = host.Value.X86(out var pointer);
                if (pointer == IntPtr.Zero)
                {
                    HResult.ThrowIfFailed(result, "IHost.X86");
                    throw new InvalidOperationException("IHost.X86 returned a null interface pointer.");
                }
                using var x86 = ComObjectLease<VirtualBox.Interop.V7_2_24.IHostX86>.FromOwnedIUnknown(pointer);
                HResult.ThrowIfFailed(result, "IHost.X86");
                HResult.ThrowIfFailed(x86.Value.GetProcessorCPUIDLeaf(cpuId, leaf, subLeaf, out var eax, out var ebx, out var ecx, out var edx), "IHostX86.GetProcessorCPUIDLeaf");
                return new VirtualBoxHostCpuIdLeaf(cpuId, leaf, subLeaf, eax, ebx, ecx, edx);
            }
            default:
                throw new NotSupportedException("Host CPUID queries are available from VirtualBox 7.1.8 on x86/AMD64 hosts.");
        }
    }

    /// <summary>Checks whether a VirtualBox execution engine is supported by a CPU architecture.</summary>
    public bool IsHostExecutionEngineSupported(VirtualBoxCpuArchitecture architecture, VirtualBoxVmExecutionEngine engine)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxCpuArchitecture), architecture))
            throw new ArgumentOutOfRangeException(nameof(architecture));
        if (!Enum.IsDefined(typeof(VirtualBoxVmExecutionEngine), engine))
            throw new ArgumentOutOfRangeException(nameof(engine));

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.IsExecutionEngineSupported(
                        (VirtualBox.Interop.V7_1_8.CPUArchitecture)(int)architecture,
                        (VirtualBox.Interop.V7_1_8.VMExecutionEngine)(int)engine,
                        out var supported), "IHost.IsExecutionEngineSupported");
                    return supported != 0;
                }
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                {
                    HResult.ThrowIfFailed(host.Value.IsExecutionEngineSupported(
                        (VirtualBox.Interop.V7_2_24.CPUArchitecture)(int)architecture,
                        (VirtualBox.Interop.V7_2_24.VMExecutionEngine)(int)engine,
                        out var supported), "IHost.IsExecutionEngineSupported");
                    return supported != 0;
                }
            default:
                throw new NotSupportedException("Execution-engine support queries are available from VirtualBox 7.1.8.");
        }
    }

    private static string ReadOwnedHostBstr(int result, IntPtr pointer, string operation)
    {
        using var value = BStrHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(result, operation);
        return value.ToManagedString();
    }

    /// <summary>Finds a host network interface by its reported name.</summary>
    /// <returns>The immutable interface snapshot, or null if it disappeared before the snapshot was read.</returns>
    public VirtualBoxHostNetworkInterface? FindHostNetworkInterfaceByName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A host network interface name is required.", nameof(name));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    return FindHostNetworkInterfaceCore(host.Value, name,
                        (VirtualBox.Interop.V6_1_4.IHost value, IntPtr key, out IntPtr result) => value.FindHostNetworkInterfaceByName(key, out result),
                        (VirtualBox.Interop.V6_1_4.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfaceByName");
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return FindHostNetworkInterfaceCore(host.Value, name,
                        (VirtualBox.Interop.V7_0_6.IHost value, IntPtr key, out IntPtr result) => value.FindHostNetworkInterfaceByName(key, out result),
                        (VirtualBox.Interop.V7_0_6.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfaceByName");
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return FindHostNetworkInterfaceCore(host.Value, name,
                        (VirtualBox.Interop.V7_1_8.IHost value, IntPtr key, out IntPtr result) => value.FindHostNetworkInterfaceByName(key, out result),
                        (VirtualBox.Interop.V7_1_8.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfaceByName");
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return FindHostNetworkInterfaceCore(host.Value, name,
                        (VirtualBox.Interop.V7_2_24.IHost value, IntPtr key, out IntPtr result) => value.FindHostNetworkInterfaceByName(key, out result),
                        (VirtualBox.Interop.V7_2_24.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfaceByName");
            default:
                throw new NotSupportedException($"No host network interface finder is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Finds a host network interface by its stable VirtualBox identifier.</summary>
    /// <returns>The immutable interface snapshot, or null if it disappeared before the snapshot was read.</returns>
    public VirtualBoxHostNetworkInterface? FindHostNetworkInterfaceById(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A host network interface ID is required.", nameof(id));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    return FindHostNetworkInterfaceCore(host.Value, id,
                        (VirtualBox.Interop.V6_1_4.IHost value, IntPtr key, out IntPtr result) => value.FindHostNetworkInterfaceById(key, out result),
                        (VirtualBox.Interop.V6_1_4.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfaceById");
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return FindHostNetworkInterfaceCore(host.Value, id,
                        (VirtualBox.Interop.V7_0_6.IHost value, IntPtr key, out IntPtr result) => value.FindHostNetworkInterfaceById(key, out result),
                        (VirtualBox.Interop.V7_0_6.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfaceById");
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return FindHostNetworkInterfaceCore(host.Value, id,
                        (VirtualBox.Interop.V7_1_8.IHost value, IntPtr key, out IntPtr result) => value.FindHostNetworkInterfaceById(key, out result),
                        (VirtualBox.Interop.V7_1_8.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfaceById");
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return FindHostNetworkInterfaceCore(host.Value, id,
                        (VirtualBox.Interop.V7_2_24.IHost value, IntPtr key, out IntPtr result) => value.FindHostNetworkInterfaceById(key, out result),
                        (VirtualBox.Interop.V7_2_24.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfaceById");
            default:
                throw new NotSupportedException($"No host network interface finder is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Finds all host network interfaces of the specified medium type.</summary>
    public IReadOnlyList<VirtualBoxHostNetworkInterface> FindHostNetworkInterfacesOfType(VirtualBoxHostNetworkInterfaceType interfaceType)
    {
        if (interfaceType != VirtualBoxHostNetworkInterfaceType.Bridged && interfaceType != VirtualBoxHostNetworkInterfaceType.HostOnly)
            throw new ArgumentOutOfRangeException(nameof(interfaceType), interfaceType, "Only the cross-release Bridged and HostOnly interface types are supported.");
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    return FindHostNetworkInterfacesOfTypeCore(host.Value, (VirtualBox.Interop.V6_1_4.HostNetworkInterfaceType)(int)interfaceType,
                        (VirtualBox.Interop.V6_1_4.IHost value, VirtualBox.Interop.V6_1_4.HostNetworkInterfaceType type, out IntPtr result) => value.FindHostNetworkInterfacesOfType(type, out result),
                        (VirtualBox.Interop.V6_1_4.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfacesOfType");
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return FindHostNetworkInterfacesOfTypeCore(host.Value, (VirtualBox.Interop.V7_0_6.HostNetworkInterfaceType)(int)interfaceType,
                        (VirtualBox.Interop.V7_0_6.IHost value, VirtualBox.Interop.V7_0_6.HostNetworkInterfaceType type, out IntPtr result) => value.FindHostNetworkInterfacesOfType(type, out result),
                        (VirtualBox.Interop.V7_0_6.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfacesOfType");
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return FindHostNetworkInterfacesOfTypeCore(host.Value, (VirtualBox.Interop.V7_1_8.HostNetworkInterfaceType)(int)interfaceType,
                        (VirtualBox.Interop.V7_1_8.IHost value, VirtualBox.Interop.V7_1_8.HostNetworkInterfaceType type, out IntPtr result) => value.FindHostNetworkInterfacesOfType(type, out result),
                        (VirtualBox.Interop.V7_1_8.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfacesOfType");
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return FindHostNetworkInterfacesOfTypeCore(host.Value, (VirtualBox.Interop.V7_2_24.HostNetworkInterfaceType)(int)interfaceType,
                        (VirtualBox.Interop.V7_2_24.IHost value, VirtualBox.Interop.V7_2_24.HostNetworkInterfaceType type, out IntPtr result) => value.FindHostNetworkInterfacesOfType(type, out result),
                        (VirtualBox.Interop.V7_2_24.IHostNetworkInterface value, out IntPtr result) => value.Id(out result), "IHost.FindHostNetworkInterfacesOfType");
            default:
                throw new NotSupportedException($"No host network interface finder is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private delegate int HostNetworkInterfaceFinder<THost>(THost host, IntPtr key, out IntPtr result);
    private delegate int HostNetworkInterfaceIdGetter<TInterface>(TInterface value, out IntPtr result);
    private delegate int HostNetworkInterfaceTypeFinder<THost, TType>(THost host, TType type, out IntPtr result);

    private VirtualBoxHostNetworkInterface? FindHostNetworkInterfaceCore<THost, TInterface>(THost host, string key,
        HostNetworkInterfaceFinder<THost> finder, HostNetworkInterfaceIdGetter<TInterface> getId, string operation)
        where THost : class
        where TInterface : class
    {
        using var keyHandle = BStrHandle.Allocate(key);
        var result = finder(host, keyHandle.DangerousGetHandle(), out var pointer);
        var networkInterface = CreateReturnedHostInterface<TInterface>(result, pointer, operation);
        try
        {
            var idResult = getId(networkInterface, out var idPointer);
            var id = ReadOwnedHostBstr(idResult, idPointer, operation + ".Id");
            foreach (var snapshot in GetHostNetworkInterfaces())
                if (string.Equals(snapshot.Id, id, StringComparison.Ordinal)) return snapshot;
            return null;
        }
        finally { ComObjectMarshaller.Release(networkInterface); }
    }

    private IReadOnlyList<VirtualBoxHostNetworkInterface> FindHostNetworkInterfacesOfTypeCore<THost, TInterface, TType>(
        THost host, TType type, HostNetworkInterfaceTypeFinder<THost, TType> finder,
        HostNetworkInterfaceIdGetter<TInterface> getId, string operation)
        where THost : class
        where TInterface : class
        where TType : struct
    {
        var result = finder(host, type, out var arrayPointer);
        using var array = ComSafeArrayHandle.FromOwned(arrayPointer);
        HResult.ThrowIfFailed(result, operation);
        IReadOnlyList<TInterface> interfaces = arrayPointer == IntPtr.Zero
            ? Array.Empty<TInterface>()
            : ComSafeArrayMarshaller.ReadInterfaceArray<TInterface>(array);
        try
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var networkInterface in interfaces)
            {
                var idResult = getId(networkInterface, out var idPointer);
                ids.Add(ReadOwnedHostBstr(idResult, idPointer, operation + ".Id"));
            }

            var snapshots = GetHostNetworkInterfaces();
            var matches = new List<VirtualBoxHostNetworkInterface>(ids.Count);
            foreach (var snapshot in snapshots)
                if (ids.Contains(snapshot.Id)) matches.Add(snapshot);
            return matches.AsReadOnly();
        }
        finally
        {
            foreach (var networkInterface in interfaces)
                ComObjectMarshaller.Release(networkInterface);
        }
    }

    private static TInterface CreateReturnedHostInterface<TInterface>(int result, IntPtr pointer, string operation)
        where TInterface : class
    {
        if (result < 0)
        {
            if (pointer != IntPtr.Zero) Marshal.Release(pointer);
            HResult.ThrowIfFailed(result, operation);
        }
        if (pointer == IntPtr.Zero)
            throw new InvalidOperationException(operation + " succeeded without returning an interface.");
        return ComObjectMarshaller.FromIUnknown<TInterface>(pointer);
    }

    /// <summary>Finds a host USB device by its stable VirtualBox identifier.</summary>
    /// <returns>The immutable host USB snapshot, or null if the device disappeared before the snapshot was read.</returns>
    public VirtualBoxHostUsbDevice? FindHostUsbDeviceById(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A host USB device ID is required.", nameof(id));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    return FindHostUsbDeviceCore(host.Value, id,
                        (VirtualBox.Interop.V6_1_4.IHost value, IntPtr key, out IntPtr result) => value.FindUSBDeviceById(key, out result),
                        (VirtualBox.Interop.V6_1_4.IUSBDevice value, out IntPtr result) => value.Id(out result), false, "IHost.FindUSBDeviceById");
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return FindHostUsbDeviceCore(host.Value, id,
                        (VirtualBox.Interop.V7_0_6.IHost value, IntPtr key, out IntPtr result) => value.FindUSBDeviceById(key, out result),
                        (VirtualBox.Interop.V7_0_6.IUSBDevice value, out IntPtr result) => value.Id(out result), false, "IHost.FindUSBDeviceById");
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return FindHostUsbDeviceCore(host.Value, id,
                        (VirtualBox.Interop.V7_1_8.IHost value, IntPtr key, out IntPtr result) => value.FindUSBDeviceById(key, out result),
                        (VirtualBox.Interop.V7_1_8.IUSBDevice value, out IntPtr result) => value.Id(out result), false, "IHost.FindUSBDeviceById");
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return FindHostUsbDeviceCore(host.Value, id,
                        (VirtualBox.Interop.V7_2_24.IHost value, IntPtr key, out IntPtr result) => value.FindUSBDeviceById(key, out result),
                        (VirtualBox.Interop.V7_2_24.IUSBDevice value, out IntPtr result) => value.Id(out result), false, "IHost.FindUSBDeviceById");
            default:
                throw new NotSupportedException($"No host USB device finder is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Finds a host USB device by its current address.</summary>
    /// <returns>The immutable host USB snapshot, or null if the device disappeared before the snapshot was read.</returns>
    public VirtualBoxHostUsbDevice? FindHostUsbDeviceByAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address)) throw new ArgumentException("A host USB device address is required.", nameof(address));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    return FindHostUsbDeviceCore(host.Value, address,
                        (VirtualBox.Interop.V6_1_4.IHost value, IntPtr key, out IntPtr result) => value.FindUSBDeviceByAddress(key, out result),
                        (VirtualBox.Interop.V6_1_4.IUSBDevice value, out IntPtr result) => value.Address(out result), true, "IHost.FindUSBDeviceByAddress");
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return FindHostUsbDeviceCore(host.Value, address,
                        (VirtualBox.Interop.V7_0_6.IHost value, IntPtr key, out IntPtr result) => value.FindUSBDeviceByAddress(key, out result),
                        (VirtualBox.Interop.V7_0_6.IUSBDevice value, out IntPtr result) => value.Address(out result), true, "IHost.FindUSBDeviceByAddress");
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return FindHostUsbDeviceCore(host.Value, address,
                        (VirtualBox.Interop.V7_1_8.IHost value, IntPtr key, out IntPtr result) => value.FindUSBDeviceByAddress(key, out result),
                        (VirtualBox.Interop.V7_1_8.IUSBDevice value, out IntPtr result) => value.Address(out result), true, "IHost.FindUSBDeviceByAddress");
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return FindHostUsbDeviceCore(host.Value, address,
                        (VirtualBox.Interop.V7_2_24.IHost value, IntPtr key, out IntPtr result) => value.FindUSBDeviceByAddress(key, out result),
                        (VirtualBox.Interop.V7_2_24.IUSBDevice value, out IntPtr result) => value.Address(out result), true, "IHost.FindUSBDeviceByAddress");
            default:
                throw new NotSupportedException($"No host USB device finder is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private delegate int HostUsbDeviceFinder<THost>(THost host, IntPtr key, out IntPtr result);
    private delegate int HostUsbDevicePropertyGetter<TDevice>(TDevice value, out IntPtr result);

    private VirtualBoxHostUsbDevice? FindHostUsbDeviceCore<THost, TDevice>(THost host, string key,
        HostUsbDeviceFinder<THost> finder, HostUsbDevicePropertyGetter<TDevice> getProperty, bool matchAddress, string operation)
        where THost : class
        where TDevice : class
    {
        using var keyHandle = BStrHandle.Allocate(key);
        var result = finder(host, keyHandle.DangerousGetHandle(), out var pointer);
        var device = CreateReturnedHostInterface<TDevice>(result, pointer, operation);
        try
        {
            var propertyResult = getProperty(device, out var propertyPointer);
            var value = ReadOwnedHostBstr(propertyResult, propertyPointer, operation + ".Identity");
            foreach (var snapshot in GetHostUsbDevices())
            {
                var candidate = matchAddress ? snapshot.Address : snapshot.Id;
                if (string.Equals(candidate, value, StringComparison.Ordinal)) return snapshot;
            }
            return null;
        }
        finally { ComObjectMarshaller.Release(device); }
    }

    /// <summary>Gets immutable, release-neutral metadata for the host network interfaces.</summary>
    public IReadOnlyList<VirtualBoxHostNetworkInterface> GetHostNetworkInterfaces() => Adapter.GetHostNetworkInterfaces();

    /// <summary>Gets all IPv4 and IPv6 port-forwarding rules configured on a NAT network.</summary>
    public IReadOnlyList<VirtualBoxNatPortForwardRule> GetNatPortForwardRules(string networkName)
    {
        ValidateNatNetworkName(networkName);
        var rules = new List<VirtualBoxNatPortForwardRule>();
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>())
                    ExecuteNatNetwork(networkName,
                        name => { var hr = root.Value.FindNATNetworkByName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATNetwork>(pointer),
                        item => ReadNatPortForwardRules(item,
                            network => { var hr = network.PortForwardRules4(out var value); return (hr, value); },
                            network => { var hr = network.PortForwardRules6(out var value); return (hr, value); }, rules));
                break;
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                    ExecuteNatNetwork(networkName,
                        name => { var hr = root.Value.FindNATNetworkByName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATNetwork>(pointer),
                        item => ReadNatPortForwardRules(item,
                            network => { var hr = network.PortForwardRules4(out var value); return (hr, value); },
                            network => { var hr = network.PortForwardRules6(out var value); return (hr, value); }, rules));
                break;
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                    ExecuteNatNetwork(networkName,
                        name => { var hr = root.Value.FindNATNetworkByName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATNetwork>(pointer),
                        item => ReadNatPortForwardRules(item,
                            network => { var hr = network.PortForwardRules4(out var value); return (hr, value); },
                            network => { var hr = network.PortForwardRules6(out var value); return (hr, value); }, rules));
                break;
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                    ExecuteNatNetwork(networkName,
                        name => { var hr = root.Value.FindNATNetworkByName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATNetwork>(pointer),
                        item => ReadNatPortForwardRules(item,
                            network => { var hr = network.PortForwardRules4(out var value); return (hr, value); },
                            network => { var hr = network.PortForwardRules6(out var value); return (hr, value); }, rules));
                break;            default: throw new NotSupportedException($"No NAT-network adapter is registered for '{_profile.InteropNamespace}'.");
        }
        return rules.AsReadOnly();
    }

    private static void ReadNatPortForwardRules<TNetwork>(TNetwork network,
        Func<TNetwork, (int Result, IntPtr Value)> getIpv4,
        Func<TNetwork, (int Result, IntPtr Value)> getIpv6,
        List<VirtualBoxNatPortForwardRule> destination) where TNetwork : class
    {
        Read(false, getIpv4);
        Read(true, getIpv6);

        void Read(bool ipv6, Func<TNetwork, (int Result, IntPtr Value)> getter)
        {
            var (result, pointer) = getter(network);
            HResult.ThrowIfFailed(result, ipv6 ? "INATNetwork.PortForwardRules6" : "INATNetwork.PortForwardRules4");
            using var array = ComSafeArrayHandle.FromOwned(pointer);
            foreach (var rule in ComSafeArrayMarshaller.ReadBstrArray(array))
                destination.Add(VirtualBoxNatPortForwardRule.Parse(rule, ipv6));
        }
    }

    /// <summary>Adds an IPv4 or IPv6 NAT port-forwarding rule.</summary>
    public void AddNatPortForwardRule(string networkName, string ruleName, VirtualBoxNatProtocol protocol,
        bool ipv6, string hostIP, ushort hostPort, string guestIP, ushort guestPort)
    {
        ValidateNatNetworkName(networkName);
        if (string.IsNullOrWhiteSpace(ruleName)) throw new ArgumentException("A NAT port-forward rule name is required.", nameof(ruleName));
        if (hostIP is null) throw new ArgumentNullException(nameof(hostIP));
        if (guestIP is null) throw new ArgumentNullException(nameof(guestIP));
        if (!Enum.IsDefined(typeof(VirtualBoxNatProtocol), protocol)) throw new ArgumentOutOfRangeException(nameof(protocol), protocol, "Unknown NAT protocol.");
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATNetwork>(p), s => { using var rule = BStrHandle.Allocate(ruleName); using var host = BStrHandle.Allocate(hostIP); using var guest = BStrHandle.Allocate(guestIP); HResult.ThrowIfFailed(s.AddPortForwardRule(ipv6 ? 1 : 0, rule.DangerousGetHandle(), (VirtualBox.Interop.V6_1_4.NATProtocol)(int)protocol, host.DangerousGetHandle(), hostPort, guest.DangerousGetHandle(), guestPort), "INATNetwork.AddPortForwardRule"); }); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATNetwork>(p), s => { using var rule = BStrHandle.Allocate(ruleName); using var host = BStrHandle.Allocate(hostIP); using var guest = BStrHandle.Allocate(guestIP); HResult.ThrowIfFailed(s.AddPortForwardRule(ipv6 ? 1 : 0, rule.DangerousGetHandle(), (VirtualBox.Interop.V7_0_6.NATProtocol)(int)protocol, host.DangerousGetHandle(), hostPort, guest.DangerousGetHandle(), guestPort), "INATNetwork.AddPortForwardRule"); }); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATNetwork>(p), s => { using var rule = BStrHandle.Allocate(ruleName); using var host = BStrHandle.Allocate(hostIP); using var guest = BStrHandle.Allocate(guestIP); HResult.ThrowIfFailed(s.AddPortForwardRule(ipv6 ? 1 : 0, rule.DangerousGetHandle(), (VirtualBox.Interop.V7_1_8.NATProtocol)(int)protocol, host.DangerousGetHandle(), hostPort, guest.DangerousGetHandle(), guestPort), "INATNetwork.AddPortForwardRule"); }); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATNetwork>(p), s => { using var rule = BStrHandle.Allocate(ruleName); using var host = BStrHandle.Allocate(hostIP); using var guest = BStrHandle.Allocate(guestIP); HResult.ThrowIfFailed(s.AddPortForwardRule(ipv6 ? 1 : 0, rule.DangerousGetHandle(), (VirtualBox.Interop.V7_2_24.NATProtocol)(int)protocol, host.DangerousGetHandle(), hostPort, guest.DangerousGetHandle(), guestPort), "INATNetwork.AddPortForwardRule"); }); break;
            default: throw new NotSupportedException($"No NAT-network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Removes a NAT port-forwarding rule by name.</summary>
    public void RemoveNatPortForwardRule(string networkName, string ruleName, bool ipv6)
    {
        ValidateNatNetworkName(networkName);
        if (string.IsNullOrWhiteSpace(ruleName)) throw new ArgumentException("A NAT port-forward rule name is required.", nameof(ruleName));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATNetwork>(p), s => { using var rule = BStrHandle.Allocate(ruleName); HResult.ThrowIfFailed(s.RemovePortForwardRule(ipv6 ? 1 : 0, rule.DangerousGetHandle()), "INATNetwork.RemovePortForwardRule"); }); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATNetwork>(p), s => { using var rule = BStrHandle.Allocate(ruleName); HResult.ThrowIfFailed(s.RemovePortForwardRule(ipv6 ? 1 : 0, rule.DangerousGetHandle()), "INATNetwork.RemovePortForwardRule"); }); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATNetwork>(p), s => { using var rule = BStrHandle.Allocate(ruleName); HResult.ThrowIfFailed(s.RemovePortForwardRule(ipv6 ? 1 : 0, rule.DangerousGetHandle()), "INATNetwork.RemovePortForwardRule"); }); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATNetwork>(p), s => { using var rule = BStrHandle.Allocate(ruleName); HResult.ThrowIfFailed(s.RemovePortForwardRule(ipv6 ? 1 : 0, rule.DangerousGetHandle()), "INATNetwork.RemovePortForwardRule"); }); break;
            default: throw new NotSupportedException($"No NAT-network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Creates a NAT network with the specified name.</summary>
    public void CreateNatNetwork(string networkName)
    {
        ValidateNatNetworkName(networkName);
        using var name = BStrHandle.Allocate(networkName);
        IntPtr network = IntPtr.Zero;
        try
        {
            switch (_profile.InteropNamespace)
            {
                case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateNATNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateNATNetwork"); break;
                case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateNATNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateNATNetwork"); break;
                case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateNATNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateNATNetwork"); break;
                case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateNATNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateNATNetwork"); break;
                default: throw new NotSupportedException($"No NAT-network adapter is registered for '{_profile.InteropNamespace}'.");
            }
            if (network == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no NAT network after creating '{networkName}'.");
        }
        finally { if (network != IntPtr.Zero) Marshal.Release(network); }
    }

    /// <summary>Removes a NAT network by name.</summary>
    public void RemoveNatNetwork(string networkName)
    {
        ValidateNatNetworkName(networkName);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteNatNetworkPointer(networkName, name => { var hr = root.Value.FindNATNetworkByName(name, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveNATNetwork(p), "IVirtualBox.RemoveNATNetwork")); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteNatNetworkPointer(networkName, name => { var hr = root.Value.FindNATNetworkByName(name, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveNATNetwork(p), "IVirtualBox.RemoveNATNetwork")); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteNatNetworkPointer(networkName, name => { var hr = root.Value.FindNATNetworkByName(name, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveNATNetwork(p), "IVirtualBox.RemoveNATNetwork")); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteNatNetworkPointer(networkName, name => { var hr = root.Value.FindNATNetworkByName(name, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveNATNetwork(p), "IVirtualBox.RemoveNATNetwork")); break;
            default: throw new NotSupportedException($"No NAT-network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Updates selected NAT network properties; null values leave existing settings unchanged.</summary>
    public void SetNatNetworkConfiguration(string networkName, bool? enabled = null, string? network = null,
        bool? ipv6Enabled = null, string? ipv6Prefix = null, bool? advertiseDefaultIPv6RouteEnabled = null,
        bool? needDhcpServer = null)
    {
        ValidateNatNetworkName(networkName);
        if (!enabled.HasValue && network is null && !ipv6Enabled.HasValue && ipv6Prefix is null &&
            !advertiseDefaultIPv6RouteEnabled.HasValue && !needDhcpServer.HasValue)
            throw new ArgumentException("Specify at least one NAT network setting to update.");

        void Configure<T>(T item, Func<T, int, int> setEnabled, Func<T, IntPtr, int> setNetwork,
            Func<T, int, int> setIpv6Enabled, Func<T, IntPtr, int> setIpv6Prefix,
            Func<T, int, int> setAdvertiseRoute, Func<T, int, int> setNeedDhcp)
        {
            if (enabled.HasValue) HResult.ThrowIfFailed(setEnabled(item, enabled.Value ? 1 : 0), "INATNetwork.Enabled");
            if (network is not null) { using var value = BStrHandle.Allocate(network); HResult.ThrowIfFailed(setNetwork(item, value.DangerousGetHandle()), "INATNetwork.Network"); }
            if (ipv6Enabled.HasValue) HResult.ThrowIfFailed(setIpv6Enabled(item, ipv6Enabled.Value ? 1 : 0), "INATNetwork.IPv6Enabled");
            if (ipv6Prefix is not null) { using var value = BStrHandle.Allocate(ipv6Prefix); HResult.ThrowIfFailed(setIpv6Prefix(item, value.DangerousGetHandle()), "INATNetwork.IPv6Prefix"); }
            if (advertiseDefaultIPv6RouteEnabled.HasValue) HResult.ThrowIfFailed(setAdvertiseRoute(item, advertiseDefaultIPv6RouteEnabled.Value ? 1 : 0), "INATNetwork.AdvertiseDefaultIPv6RouteEnabled");
            if (needDhcpServer.HasValue) HResult.ThrowIfFailed(setNeedDhcp(item, needDhcpServer.Value ? 1 : 0), "INATNetwork.NeedDhcpServer");
        }

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.Network(v), (x,v)=>x.IPv6Enabled(v), (x,v)=>x.IPv6Prefix(v), (x,v)=>x.AdvertiseDefaultIPv6RouteEnabled(v), (x,v)=>x.NeedDhcpServer(v))); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.Network(v), (x,v)=>x.IPv6Enabled(v), (x,v)=>x.IPv6Prefix(v), (x,v)=>x.AdvertiseDefaultIPv6RouteEnabled(v), (x,v)=>x.NeedDhcpServer(v))); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.Network(v), (x,v)=>x.IPv6Enabled(v), (x,v)=>x.IPv6Prefix(v), (x,v)=>x.AdvertiseDefaultIPv6RouteEnabled(v), (x,v)=>x.NeedDhcpServer(v))); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.Network(v), (x,v)=>x.IPv6Enabled(v), (x,v)=>x.IPv6Prefix(v), (x,v)=>x.AdvertiseDefaultIPv6RouteEnabled(v), (x,v)=>x.NeedDhcpServer(v))); break;
            default: throw new NotSupportedException($"No NAT-network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Starts a configured NAT network.</summary>
    public void StartNatNetwork(string networkName) => ExecuteNatNetworkOperation(networkName, "Start");

    /// <summary>Stops a running NAT network.</summary>
    public void StopNatNetwork(string networkName) => ExecuteNatNetworkOperation(networkName, "Stop");

    private void ExecuteNatNetworkOperation(string networkName, string operation)
    {
        ValidateNatNetworkName(networkName);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATNetwork>(p), s => HResult.ThrowIfFailed(operation == "Start" ? s.Start() : s.Stop(), "INATNetwork." + operation)); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATNetwork>(p), s => HResult.ThrowIfFailed(operation == "Start" ? s.Start() : s.Stop(), "INATNetwork." + operation)); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATNetwork>(p), s => HResult.ThrowIfFailed(operation == "Start" ? s.Start() : s.Stop(), "INATNetwork." + operation)); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteNatNetwork(networkName, n => { var hr = root.Value.FindNATNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATNetwork>(p), s => HResult.ThrowIfFailed(operation == "Start" ? s.Start() : s.Stop(), "INATNetwork." + operation)); break;
            default: throw new NotSupportedException($"No NAT-network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static void ValidateNatNetworkName(string networkName)
    {
        if (string.IsNullOrWhiteSpace(networkName)) throw new ArgumentException("A NAT network name is required.", nameof(networkName));
    }

    private static void ExecuteNatNetwork<TNetwork>(string networkName, Func<IntPtr, (int Result, IntPtr Pointer)> find,
        Func<IntPtr, TNetwork> marshal, Action<TNetwork> action) where TNetwork : class
    {
        using var name = BStrHandle.Allocate(networkName);
        var (result, pointer) = find(name.DangerousGetHandle());
        HResult.ThrowIfFailed(result, "IVirtualBox.FindNATNetworkByName");
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no NAT network named '{networkName}'.");
        var instance = marshal(pointer);
        try { action(instance); }
        finally { ComObjectMarshaller.Release(instance); }
    }

    private static void ExecuteNatNetworkPointer(string networkName, Func<IntPtr, (int Result, IntPtr Pointer)> find, Action<IntPtr> action)
    {
        using var name = BStrHandle.Allocate(networkName);
        var (result, pointer) = find(name.DangerousGetHandle());
        HResult.ThrowIfFailed(result, "IVirtualBox.FindNATNetworkByName");
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no NAT network named '{networkName}'.");
        try { action(pointer); }
        finally { Marshal.Release(pointer); }
    }

    /// <summary>Installs an extension pack from a local archive and returns its asynchronous progress operation.</summary>
    public VirtualBoxProgress InstallExtensionPack(string filePath, bool replace = false, string displayInfo = "")
    {
        if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("An extension-pack archive path is required.", nameof(filePath));
        if (displayInfo is null) throw new ArgumentNullException(nameof(displayInfo));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) return InstallExtensionPackCore(root.Value, v => { var hr = v.ExtensionPackManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IExtPackManager>(p), (VirtualBox.Interop.V6_1_4.IExtPackManager m, IntPtr path, out IntPtr f) => m.OpenExtPackFile(path, out f), p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IExtPackFile>(p), (VirtualBox.Interop.V6_1_4.IExtPackFile f, int r, IntPtr d, out IntPtr progress) => f.Install(r, d, out progress), filePath, replace, displayInfo);
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) return InstallExtensionPackCore(root.Value, v => { var hr = v.ExtensionPackManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IExtPackManager>(p), (VirtualBox.Interop.V7_0_6.IExtPackManager m, IntPtr path, out IntPtr f) => m.OpenExtPackFile(path, out f), p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IExtPackFile>(p), (VirtualBox.Interop.V7_0_6.IExtPackFile f, int r, IntPtr d, out IntPtr progress) => f.Install(r, d, out progress), filePath, replace, displayInfo);
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) return InstallExtensionPackCore(root.Value, v => { var hr = v.ExtensionPackManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IExtPackManager>(p), (VirtualBox.Interop.V7_1_8.IExtPackManager m, IntPtr path, out IntPtr f) => m.OpenExtPackFile(path, out f), p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IExtPackFile>(p), (VirtualBox.Interop.V7_1_8.IExtPackFile f, int r, IntPtr d, out IntPtr progress) => f.Install(r, d, out progress), filePath, replace, displayInfo);
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) return InstallExtensionPackCore(root.Value, v => { var hr = v.ExtensionPackManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IExtPackManager>(p), (VirtualBox.Interop.V7_2_24.IExtPackManager m, IntPtr path, out IntPtr f) => m.OpenExtPackFile(path, out f), p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IExtPackFile>(p), (VirtualBox.Interop.V7_2_24.IExtPackFile f, int r, IntPtr d, out IntPtr progress) => f.Install(r, d, out progress), filePath, replace, displayInfo);
            default: throw new NotSupportedException($"No extension-pack adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Uninstalls an extension pack by name and returns its asynchronous progress operation.</summary>
    public VirtualBoxProgress UninstallExtensionPack(string name, bool forcedRemoval = false, string displayInfo = "")
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An extension-pack name is required.", nameof(name));
        if (displayInfo is null) throw new ArgumentNullException(nameof(displayInfo));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) return UninstallExtensionPackCore(root.Value, v => { var hr = v.ExtensionPackManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IExtPackManager>(p), (VirtualBox.Interop.V6_1_4.IExtPackManager m, IntPtr n, int force, IntPtr d, out IntPtr progress) => m.Uninstall(n, force, d, out progress), name, forcedRemoval, displayInfo);
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) return UninstallExtensionPackCore(root.Value, v => { var hr = v.ExtensionPackManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IExtPackManager>(p), (VirtualBox.Interop.V7_0_6.IExtPackManager m, IntPtr n, int force, IntPtr d, out IntPtr progress) => m.Uninstall(n, force, d, out progress), name, forcedRemoval, displayInfo);
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) return UninstallExtensionPackCore(root.Value, v => { var hr = v.ExtensionPackManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IExtPackManager>(p), (VirtualBox.Interop.V7_1_8.IExtPackManager m, IntPtr n, int force, IntPtr d, out IntPtr progress) => m.Uninstall(n, force, d, out progress), name, forcedRemoval, displayInfo);
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) return UninstallExtensionPackCore(root.Value, v => { var hr = v.ExtensionPackManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IExtPackManager>(p), (VirtualBox.Interop.V7_2_24.IExtPackManager m, IntPtr n, int force, IntPtr d, out IntPtr progress) => m.Uninstall(n, force, d, out progress), name, forcedRemoval, displayInfo);
            default: throw new NotSupportedException($"No extension-pack adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private delegate int OpenExtensionPackFile<TManager>(TManager manager, IntPtr path, out IntPtr file) where TManager : class;
    private delegate int InstallExtensionPackFile<TFile>(TFile file, int replace, IntPtr displayInfo, out IntPtr progress) where TFile : class;
    private delegate int UninstallExtensionPackFile<TManager>(TManager manager, IntPtr name, int forcedRemoval, IntPtr displayInfo, out IntPtr progress) where TManager : class;

    private static VirtualBoxProgress InstallExtensionPackCore<TVirtualBox, TManager, TFile>(
        TVirtualBox virtualBox, Func<TVirtualBox, (int Result, IntPtr Pointer)> getManager,
        Func<IntPtr, TManager> createManager, OpenExtensionPackFile<TManager> openFile,
        Func<IntPtr, TFile> createFile, InstallExtensionPackFile<TFile> install,
        string filePath, bool replace, string displayInfo)
        where TManager : class where TFile : class
    {
        var managerResult = getManager(virtualBox);
        if (managerResult.Result < 0)
        {
            if (managerResult.Pointer != IntPtr.Zero) Marshal.Release(managerResult.Pointer);
            HResult.ThrowIfFailed(managerResult.Result, "IVirtualBox.ExtensionPackManager");
        }
        if (managerResult.Pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no extension pack manager.");
        var manager = createManager(managerResult.Pointer);
        TFile? file = null;
        try
        {
            using var path = BStrHandle.Allocate(filePath);
            var openResult = openFile(manager, path.DangerousGetHandle(), out var filePointer);
            if (openResult < 0)
            {
                if (filePointer != IntPtr.Zero) Marshal.Release(filePointer);
                HResult.ThrowIfFailed(openResult, "IExtPackManager.OpenExtPackFile");
            }
            if (filePointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no extension pack file object.");
            file = createFile(filePointer);
            using var display = BStrHandle.Allocate(displayInfo);
            var result = install(file, replace ? 1 : 0, display.DangerousGetHandle(), out var progressPointer);
            if (result < 0)
            {
                if (progressPointer != IntPtr.Zero) Marshal.Release(progressPointer);
                HResult.ThrowIfFailed(result, "IExtPackFile.Install");
            }
            if (progressPointer == IntPtr.Zero) throw new InvalidOperationException("IExtPackFile.Install succeeded without returning IProgress.");
            var ownedManager = manager;
            var ownedFile = file;
            var progress = CreateExtensionPackProgress(progressPointer, () =>
            {
                ComObjectMarshaller.Release(ownedFile);
                ComObjectMarshaller.Release(ownedManager);
            });
            manager = null!;
            file = null;
            return progress;
        }
        finally
        {
            ComObjectMarshaller.Release(file);
            ComObjectMarshaller.Release(manager);
        }
    }

    private static VirtualBoxProgress UninstallExtensionPackCore<TVirtualBox, TManager>(
        TVirtualBox virtualBox, Func<TVirtualBox, (int Result, IntPtr Pointer)> getManager,
        Func<IntPtr, TManager> createManager, UninstallExtensionPackFile<TManager> uninstall,
        string name, bool forcedRemoval, string displayInfo) where TManager : class
    {
        var managerResult = getManager(virtualBox);
        if (managerResult.Result < 0)
        {
            if (managerResult.Pointer != IntPtr.Zero) Marshal.Release(managerResult.Pointer);
            HResult.ThrowIfFailed(managerResult.Result, "IVirtualBox.ExtensionPackManager");
        }
        if (managerResult.Pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no extension pack manager.");
        var manager = createManager(managerResult.Pointer);
        try
        {
            using var packName = BStrHandle.Allocate(name);
            using var display = BStrHandle.Allocate(displayInfo);
            var result = uninstall(manager, packName.DangerousGetHandle(), forcedRemoval ? 1 : 0, display.DangerousGetHandle(), out var progressPointer);
            if (result < 0)
            {
                if (progressPointer != IntPtr.Zero) Marshal.Release(progressPointer);
                HResult.ThrowIfFailed(result, "IExtPackManager.Uninstall");
            }
            if (progressPointer == IntPtr.Zero) throw new InvalidOperationException("IExtPackManager.Uninstall succeeded without returning IProgress.");
            var ownedManager = manager;
            var progress = CreateExtensionPackProgress(progressPointer, () => ComObjectMarshaller.Release(ownedManager));
            manager = null!;
            return progress;
        }
        finally { ComObjectMarshaller.Release(manager); }
    }

    private static VirtualBoxProgress CreateExtensionPackProgress(IntPtr progressPointer, Action completionAction)
    {
        VirtualBox.Interop.V7_2_24.IProgress? progress = null;
        try
        {
            progress = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IProgress>(progressPointer);
            return new VirtualBoxProgress(progress, completionAction: completionAction, waitForCompletionOnDispose: true);
        }
        catch
        {
            ComObjectMarshaller.Release(progress);
            throw;
        }
    }

    /// <summary>Starts creation of a host-only network interface.</summary>
    /// <remarks>The returned operation owns its progress object. Dispose it to wait for completion and release COM resources.</remarks>
    public VirtualBoxHostOnlyNetworkInterfaceCreation CreateHostOnlyNetworkInterface()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    return CreateHostOnlyNetworkInterfaceCore(
                        (out IntPtr item, out IntPtr progress) => host.Value.CreateHostOnlyNetworkInterface(out item, out progress),
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHostNetworkInterface>(pointer),
                        item => { var hr = item.Id(out var value); return (hr, value); });
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return CreateHostOnlyNetworkInterfaceCore(
                        (out IntPtr item, out IntPtr progress) => host.Value.CreateHostOnlyNetworkInterface(out item, out progress),
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHostNetworkInterface>(pointer),
                        item => { var hr = item.Id(out var value); return (hr, value); });
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return CreateHostOnlyNetworkInterfaceCore(
                        (out IntPtr item, out IntPtr progress) => host.Value.CreateHostOnlyNetworkInterface(out item, out progress),
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHostNetworkInterface>(pointer),
                        item => { var hr = item.Id(out var value); return (hr, value); });
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return CreateHostOnlyNetworkInterfaceCore(
                        (out IntPtr item, out IntPtr progress) => host.Value.CreateHostOnlyNetworkInterface(out item, out progress),
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHostNetworkInterface>(pointer),
                        item => { var hr = item.Id(out var value); return (hr, value); });
            default:
                throw new NotSupportedException($"Host-only interface creation is not supported by {_profile.InteropNamespace}.");
        }
    }

    private delegate int CreateHostOnlyInterfaceCall(out IntPtr interfacePointer, out IntPtr progressPointer);
    private delegate int RemoveHostOnlyInterfaceCall(IntPtr interfaceId, out IntPtr progressPointer);

    private static VirtualBoxHostOnlyNetworkInterfaceCreation CreateHostOnlyNetworkInterfaceCore<TInterface>(
        CreateHostOnlyInterfaceCall create,
        Func<IntPtr, TInterface> createInterface,
        Func<TInterface, (int Result, IntPtr Pointer)> getId) where TInterface : class
    {
        var result = create(out var interfacePointer, out var progressPointer);
        if (result < 0)
        {
            if (interfacePointer != IntPtr.Zero) Marshal.Release(interfacePointer);
            if (progressPointer != IntPtr.Zero) Marshal.Release(progressPointer);
            HResult.ThrowIfFailed(result, "IHost.CreateHostOnlyNetworkInterface");
        }
        if (interfacePointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox created no host network interface object.");
        if (progressPointer == IntPtr.Zero)
        {
            Marshal.Release(interfacePointer);
            throw new InvalidOperationException("VirtualBox returned no creation progress object.");
        }
        TInterface? item = null;
        VirtualBoxProgress? progress = null;
        var progressPointerTransferred = false;
        try
        {
            item = createInterface(interfacePointer);
            var idResult = getId(item);
            var id = ReadOwnedHostBstr(idResult.Result, idResult.Pointer, "IHostNetworkInterface.Id");
            ComObjectMarshaller.Release(item);
            item = null;
            progressPointerTransferred = true;
            progress = CreateExtensionPackProgress(progressPointer, static () => { });
            var creation = new VirtualBoxHostOnlyNetworkInterfaceCreation(id, progress);
            progress = null;
            return creation;
        }
        catch
        {
            ComObjectMarshaller.Release(item);
            progress?.Dispose();
            if (!progressPointerTransferred) Marshal.Release(progressPointer);
            throw;
        }
    }

    /// <summary>Starts removal of the specified host-only network interface.</summary>
    /// <param name="interfaceId">Stable interface identifier returned by GetHostNetworkInterfaces or CreateHostOnlyNetworkInterface.</param>
    public VirtualBoxProgress RemoveHostOnlyNetworkInterface(string interfaceId)
    {
        if (string.IsNullOrWhiteSpace(interfaceId)) throw new ArgumentException("An interface identifier is required.", nameof(interfaceId));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    return RemoveHostOnlyNetworkInterfaceCore((IntPtr id, out IntPtr progress) => host.Value.RemoveHostOnlyNetworkInterface(id, out progress), interfaceId);
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    return RemoveHostOnlyNetworkInterfaceCore((IntPtr id, out IntPtr progress) => host.Value.RemoveHostOnlyNetworkInterface(id, out progress), interfaceId);
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    return RemoveHostOnlyNetworkInterfaceCore((IntPtr id, out IntPtr progress) => host.Value.RemoveHostOnlyNetworkInterface(id, out progress), interfaceId);
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    return RemoveHostOnlyNetworkInterfaceCore((IntPtr id, out IntPtr progress) => host.Value.RemoveHostOnlyNetworkInterface(id, out progress), interfaceId);
            default:
                throw new NotSupportedException($"Host-only interface removal is not supported by {_profile.InteropNamespace}.");
        }
    }

    private static VirtualBoxProgress RemoveHostOnlyNetworkInterfaceCore(
        RemoveHostOnlyInterfaceCall remove, string interfaceId)
    {
        var id = BStrHandle.Allocate(interfaceId);
        try
        {
            var result = remove(id.DangerousGetHandle(), out var progressPointer);
            if (result < 0)
            {
                if (progressPointer != IntPtr.Zero) Marshal.Release(progressPointer);
                HResult.ThrowIfFailed(result, "IHost.RemoveHostOnlyNetworkInterface");
            }
            if (progressPointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no removal progress object.");
            return CreateExtensionPackProgress(progressPointer, static () => { });
        }
        finally { id.Dispose(); }
    }

    /// <summary>Configures a host-only interface with a static IPv4 address and network mask.</summary>
    /// <param name="interfaceId">Stable VirtualBox interface identifier.</param>
    /// <param name="ipAddress">IPv4 address to assign.</param>
    /// <param name="networkMask">IPv4 network mask to assign.</param>
    public void SetHostOnlyNetworkInterfaceIPv4(string interfaceId, string ipAddress, string networkMask)
    {
        if (string.IsNullOrWhiteSpace(interfaceId)) throw new ArgumentException("An interface identifier is required.", nameof(interfaceId));
        if (string.IsNullOrWhiteSpace(ipAddress)) throw new ArgumentException("An IPv4 address is required.", nameof(ipAddress));
        if (string.IsNullOrWhiteSpace(networkMask)) throw new ArgumentException("An IPv4 network mask is required.", nameof(networkMask));
        using var address = BStrHandle.Allocate(ipAddress);
        using var mask = BStrHandle.Allocate(networkMask);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr = h.NetworkInterfaces(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHostNetworkInterface>(p), i => { var hr = i.Id(out var p); return (hr, p); }, i => { var hr = i.InterfaceType(out var t); return (hr, (int)t); }, i => HResult.ThrowIfFailed(i.EnableStaticIPConfig(address.DangerousGetHandle(), mask.DangerousGetHandle()), "IHostNetworkInterface.EnableStaticIPConfig"));
                break;
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr = h.NetworkInterfaces(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHostNetworkInterface>(p), i => { var hr = i.Id(out var p); return (hr, p); }, i => { var hr = i.InterfaceType(out var t); return (hr, (int)t); }, i => HResult.ThrowIfFailed(i.EnableStaticIPConfig(address.DangerousGetHandle(), mask.DangerousGetHandle()), "IHostNetworkInterface.EnableStaticIPConfig"));
                break;
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr = h.NetworkInterfaces(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHostNetworkInterface>(p), i => { var hr = i.Id(out var p); return (hr, p); }, i => { var hr = i.InterfaceType(out var t); return (hr, (int)t); }, i => HResult.ThrowIfFailed(i.EnableStaticIPConfig(address.DangerousGetHandle(), mask.DangerousGetHandle()), "IHostNetworkInterface.EnableStaticIPConfig"));
                break;
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr = h.NetworkInterfaces(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHostNetworkInterface>(p), i => { var hr = i.Id(out var p); return (hr, p); }, i => { var hr = i.InterfaceType(out var t); return (hr, (int)t); }, i => HResult.ThrowIfFailed(i.EnableStaticIPConfig(address.DangerousGetHandle(), mask.DangerousGetHandle()), "IHostNetworkInterface.EnableStaticIPConfig"));
                break;
            default: throw new NotSupportedException($"Host-only interface configuration is not supported by {_profile.InteropNamespace}.");
        }
    }

    private static void ConfigureHostNetworkInterface<THost, TInterface>(THost host, string interfaceId,
        Func<THost, (int Result, IntPtr Pointer)> getInterfaces, Func<IntPtr, TInterface> createInterface,
        Func<TInterface, (int Result, IntPtr Pointer)> getId, Func<TInterface, (int Result, int Value)> getType,
        Action<TInterface> configure) where TInterface : class
    {
        var result = getInterfaces(host);
        using var array = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, "IHost.NetworkInterfaces");
        var interfaces = ComSafeArrayMarshaller.ReadInterfaceArray<TInterface>(array);
        try
        {
            foreach (var item in interfaces)
            {
                var idResult = getId(item);
                var id = ReadOwnedHostBstr(idResult.Result, idResult.Pointer, "IHostNetworkInterface.Id");
                if (!string.Equals(id, interfaceId, StringComparison.OrdinalIgnoreCase)) continue;
                var type = getType(item);
                HResult.ThrowIfFailed(type.Result, "IHostNetworkInterface.InterfaceType");
                if (type.Value != 2) throw new ArgumentException("The specified interface is not a host-only network interface.", nameof(interfaceId));
                configure(item);
                return;
            }
            throw new ArgumentException($"No host network interface with ID '{interfaceId}' was found.", nameof(interfaceId));
        }
        finally { foreach (var item in interfaces) ComObjectMarshaller.Release(item); }
    }

    /// <summary>Configures a host-only interface with a static IPv6 address and prefix length.</summary>
    public void SetHostOnlyNetworkInterfaceIPv6(string interfaceId, string ipAddress, uint networkPrefixLength)
    {
        if (string.IsNullOrWhiteSpace(interfaceId)) throw new ArgumentException("An interface identifier is required.", nameof(interfaceId));
        if (string.IsNullOrWhiteSpace(ipAddress)) throw new ArgumentException("An IPv6 address is required.", nameof(ipAddress));
        if (networkPrefixLength > 128) throw new ArgumentOutOfRangeException(nameof(networkPrefixLength), networkPrefixLength, "An IPv6 prefix length must be between 0 and 128.");
        using var address = BStrHandle.Allocate(ipAddress);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.EnableStaticIPConfigV6(address.DangerousGetHandle(), networkPrefixLength), "IHostNetworkInterface.EnableStaticIPConfigV6")); break;
            case "VirtualBox.Interop.V7_0_6": using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.EnableStaticIPConfigV6(address.DangerousGetHandle(), networkPrefixLength), "IHostNetworkInterface.EnableStaticIPConfigV6")); break;
            case "VirtualBox.Interop.V7_1_8": using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.EnableStaticIPConfigV6(address.DangerousGetHandle(), networkPrefixLength), "IHostNetworkInterface.EnableStaticIPConfigV6")); break;
            case "VirtualBox.Interop.V7_2_24": using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.EnableStaticIPConfigV6(address.DangerousGetHandle(), networkPrefixLength), "IHostNetworkInterface.EnableStaticIPConfigV6")); break;
            default: throw new NotSupportedException($"Host-only interface configuration is not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Enables dynamic IPv4 configuration (DHCP) on a host-only interface.</summary>
    public void EnableHostOnlyNetworkInterfaceDHCP(string interfaceId)
    {
        if (string.IsNullOrWhiteSpace(interfaceId)) throw new ArgumentException("An interface identifier is required.", nameof(interfaceId));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.EnableDynamicIPConfig(), "IHostNetworkInterface.EnableDynamicIPConfig")); break;
            case "VirtualBox.Interop.V7_0_6": using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.EnableDynamicIPConfig(), "IHostNetworkInterface.EnableDynamicIPConfig")); break;
            case "VirtualBox.Interop.V7_1_8": using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.EnableDynamicIPConfig(), "IHostNetworkInterface.EnableDynamicIPConfig")); break;
            case "VirtualBox.Interop.V7_2_24": using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.EnableDynamicIPConfig(), "IHostNetworkInterface.EnableDynamicIPConfig")); break;
            default: throw new NotSupportedException($"Host-only interface configuration is not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Requests DHCP rediscovery on a host-only interface.</summary>
    public void RediscoverHostOnlyNetworkInterfaceDHCP(string interfaceId)
    {
        if (string.IsNullOrWhiteSpace(interfaceId)) throw new ArgumentException("An interface identifier is required.", nameof(interfaceId));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.DHCPRediscover(), "IHostNetworkInterface.DHCPRediscover")); break;
            case "VirtualBox.Interop.V7_0_6": using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.DHCPRediscover(), "IHostNetworkInterface.DHCPRediscover")); break;
            case "VirtualBox.Interop.V7_1_8": using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.DHCPRediscover(), "IHostNetworkInterface.DHCPRediscover")); break;
            case "VirtualBox.Interop.V7_2_24": using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>()) ConfigureHostNetworkInterface(host.Value, interfaceId, h => { var hr=h.NetworkInterfaces(out var p); return (hr,p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHostNetworkInterface>(p), i => { var hr=i.Id(out var p); return (hr,p); }, i => { var hr=i.InterfaceType(out var t); return (hr,(int)t); }, i => HResult.ThrowIfFailed(i.DHCPRediscover(), "IHostNetworkInterface.DHCPRediscover")); break;
            default: throw new NotSupportedException($"Host-only interface configuration is not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets immutable snapshots of host-only networks (VirtualBox 7.0 and later).</summary>
    public IReadOnlyList<VirtualBoxHostOnlyNetwork> GetHostOnlyNetworks()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                throw new NotSupportedException("The IVirtualBox.HostOnlyNetworks API is not available in VirtualBox 6.1. Use GetHostNetworkInterfaces() to enumerate host-only adapters.");
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                    return ReadHostOnlyNetworks(root.Value, v => { var hr = v.HostOnlyNetworks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHostOnlyNetwork>(p), n => { var hr = n.NetworkName(out var v); return (hr, v); }, n => { var hr = n.Enabled(out var v); return (hr, v); }, n => { var hr = n.NetworkMask(out var v); return (hr, v); });
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                    return ReadHostOnlyNetworks(root.Value, v => { var hr = v.HostOnlyNetworks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHostOnlyNetwork>(p), n => { var hr = n.NetworkName(out var v); return (hr, v); }, n => { var hr = n.Enabled(out var v); return (hr, v); }, n => { var hr = n.NetworkMask(out var v); return (hr, v); });
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                    return ReadHostOnlyNetworks(root.Value, v => { var hr = v.HostOnlyNetworks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHostOnlyNetwork>(p), n => { var hr = n.NetworkName(out var v); return (hr, v); }, n => { var hr = n.Enabled(out var v); return (hr, v); }, n => { var hr = n.NetworkMask(out var v); return (hr, v); });
            default: throw new NotSupportedException($"No host-only network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static IReadOnlyList<VirtualBoxHostOnlyNetwork> ReadHostOnlyNetworks<THost, TNetwork>(
        THost host, Func<THost, (int Result, IntPtr Pointer)> getNetworks, Func<IntPtr, TNetwork> createNetwork,
        Func<TNetwork, (int Result, IntPtr Value)> getName, Func<TNetwork, (int Result, int Value)> getEnabled,
        Func<TNetwork, (int Result, IntPtr Value)> getMask) where TNetwork : class
    {
        var result = getNetworks(host);
        using var array = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, "IVirtualBox.HostOnlyNetworks");
        var networks = ComSafeArrayMarshaller.ReadInterfaceArray<TNetwork>(array);
        try
        {
            var snapshots = new List<VirtualBoxHostOnlyNetwork>(networks.Count);
            foreach (var network in networks)
                snapshots.Add(new VirtualBoxHostOnlyNetwork(ReadNatBstr(network, getName, "IHostOnlyNetwork.NetworkName"),
                    ReadNatBoolean(network, getEnabled, "IHostOnlyNetwork.Enabled"),
                    ReadNatBstr(network, getMask, "IHostOnlyNetwork.NetworkMask")));
            return snapshots.AsReadOnly();
        }
        finally { foreach (var network in networks) ComObjectMarshaller.Release(network); }
    }

    /// <summary>Creates a named host-only network (VirtualBox 7.0 and later).</summary>
    public void CreateHostOnlyNetwork(string networkName)
    {
        ValidateHostOnlyNetworkName(networkName);
        using var name = BStrHandle.Allocate(networkName);
        IntPtr network = IntPtr.Zero;
        try
        {
            switch (_profile.InteropNamespace)
            {
                case "VirtualBox.Interop.V6_1_4": throw new NotSupportedException("CreateHostOnlyNetwork is not available in VirtualBox 6.1.");
                case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateHostOnlyNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateHostOnlyNetwork"); break;
                case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateHostOnlyNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateHostOnlyNetwork"); break;
                case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateHostOnlyNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateHostOnlyNetwork"); break;
                default: throw new NotSupportedException($"No host-only network adapter is registered for '{_profile.InteropNamespace}'.");
            }
            if (network == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no host-only network after creating '{networkName}'.");
        }
        finally { if (network != IntPtr.Zero) Marshal.Release(network); }
    }

    /// <summary>Removes a host-only network by name (VirtualBox 7.0 and later).</summary>
    public void RemoveHostOnlyNetwork(string networkName)
    {
        ValidateHostOnlyNetworkName(networkName);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": throw new NotSupportedException("RemoveHostOnlyNetwork is not available in VirtualBox 6.1.");
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteHostOnlyNetworkPointer(networkName, n => { var hr = root.Value.FindHostOnlyNetworkByName(n, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveHostOnlyNetwork(p), "IVirtualBox.RemoveHostOnlyNetwork")); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteHostOnlyNetworkPointer(networkName, n => { var hr = root.Value.FindHostOnlyNetworkByName(n, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveHostOnlyNetwork(p), "IVirtualBox.RemoveHostOnlyNetwork")); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteHostOnlyNetworkPointer(networkName, n => { var hr = root.Value.FindHostOnlyNetworkByName(n, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveHostOnlyNetwork(p), "IVirtualBox.RemoveHostOnlyNetwork")); break;
            default: throw new NotSupportedException($"No host-only network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Updates selected host-only network settings (VirtualBox 7.0 and later).</summary>
    public void SetHostOnlyNetworkConfiguration(string networkName, bool? enabled = null, string? networkMask = null)
    {
        ValidateHostOnlyNetworkName(networkName);
        if (!enabled.HasValue && networkMask is null) throw new ArgumentException("Specify at least one host-only network setting to update.");
        void Configure<T>(T network, Func<T, int, int> setEnabled, Func<T, IntPtr, int> setMask)
        {
            if (enabled.HasValue) HResult.ThrowIfFailed(setEnabled(network, enabled.Value ? 1 : 0), "IHostOnlyNetwork.Enabled");
            if (networkMask is not null) { using var mask = BStrHandle.Allocate(networkMask); HResult.ThrowIfFailed(setMask(network, mask.DangerousGetHandle()), "IHostOnlyNetwork.NetworkMask"); }
        }
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": throw new NotSupportedException("Host-only network configuration is not available through IVirtualBox in VirtualBox 6.1.");
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteHostOnlyNetwork(networkName, n => { var hr = root.Value.FindHostOnlyNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHostOnlyNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.NetworkMask(v))); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteHostOnlyNetwork(networkName, n => { var hr = root.Value.FindHostOnlyNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHostOnlyNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.NetworkMask(v))); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteHostOnlyNetwork(networkName, n => { var hr = root.Value.FindHostOnlyNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHostOnlyNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.NetworkMask(v))); break;
            default: throw new NotSupportedException($"No host-only network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static void ValidateHostOnlyNetworkName(string networkName)
    {
        if (string.IsNullOrWhiteSpace(networkName)) throw new ArgumentException("A host-only network name is required.", nameof(networkName));
    }

    private static void ExecuteHostOnlyNetwork<TNetwork>(string networkName, Func<IntPtr, (int Result, IntPtr Pointer)> find, Func<IntPtr, TNetwork> marshal, Action<TNetwork> action) where TNetwork : class
    {
        using var name = BStrHandle.Allocate(networkName);
        var (result, pointer) = find(name.DangerousGetHandle());
        HResult.ThrowIfFailed(result, "IVirtualBox.FindHostOnlyNetworkByName");
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no host-only network named '{networkName}'.");
        var instance = marshal(pointer);
        try { action(instance); }
        finally { ComObjectMarshaller.Release(instance); }
    }

    private static void ExecuteHostOnlyNetworkPointer(string networkName, Func<IntPtr, (int Result, IntPtr Pointer)> find, Action<IntPtr> action)
    {
        using var name = BStrHandle.Allocate(networkName);
        var (result, pointer) = find(name.DangerousGetHandle());
        HResult.ThrowIfFailed(result, "IVirtualBox.FindHostOnlyNetworkByName");
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no host-only network named '{networkName}'.");
        try { action(pointer); }
        finally { Marshal.Release(pointer); }
    }

    /// <summary>Gets installed cloud providers and their profile/property capabilities (VirtualBox 7.0 and later).</summary>
    public IReadOnlyList<VirtualBoxCloudProvider> GetCloudProviders()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>())
                {
                    HResult.ThrowIfFailed(root.Value.CloudProviderManager(out var pointer), "IVirtualBox.CloudProviderManager");
                    if (pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no cloud provider manager.");
                    var manager = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProviderManager>(pointer);
                    try { return ReadCloudProviders(manager, m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProvider>(p), x => { var hr = x.Name(out var v); return (hr, v); }, x => { var hr = x.ShortName(out var v); return (hr, v); }, x => { var hr = x.Id(out var v); return (hr, v); }, x => { var hr = x.ProfileNames(out var v); return (hr, v); }, x => { var hr = x.SupportedPropertyNames(out var v); return (hr, v); }); }
                    finally { ComObjectMarshaller.Release(manager); }
                }
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                {
                    HResult.ThrowIfFailed(root.Value.CloudProviderManager(out var pointer), "IVirtualBox.CloudProviderManager");
                    if (pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no cloud provider manager.");
                    var manager = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProviderManager>(pointer);
                    try { return ReadCloudProviders(manager, m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProvider>(p), x => { var hr = x.Name(out var v); return (hr, v); }, x => { var hr = x.ShortName(out var v); return (hr, v); }, x => { var hr = x.Id(out var v); return (hr, v); }, x => { var hr = x.ProfileNames(out var v); return (hr, v); }, x => { var hr = x.SupportedPropertyNames(out var v); return (hr, v); }); }
                    finally { ComObjectMarshaller.Release(manager); }
                }
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                {
                    HResult.ThrowIfFailed(root.Value.CloudProviderManager(out var pointer), "IVirtualBox.CloudProviderManager");
                    if (pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no cloud provider manager.");
                    var manager = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProviderManager>(pointer);
                    try { return ReadCloudProviders(manager, m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProvider>(p), x => { var hr = x.Name(out var v); return (hr, v); }, x => { var hr = x.ShortName(out var v); return (hr, v); }, x => { var hr = x.Id(out var v); return (hr, v); }, x => { var hr = x.ProfileNames(out var v); return (hr, v); }, x => { var hr = x.SupportedPropertyNames(out var v); return (hr, v); }); }
                    finally { ComObjectMarshaller.Release(manager); }
                }
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                {
                    HResult.ThrowIfFailed(root.Value.CloudProviderManager(out var pointer), "IVirtualBox.CloudProviderManager");
                    if (pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no cloud provider manager.");
                    var manager = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProviderManager>(pointer);
                    try { return ReadCloudProviders(manager, m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProvider>(p), x => { var hr = x.Name(out var v); return (hr, v); }, x => { var hr = x.ShortName(out var v); return (hr, v); }, x => { var hr = x.Id(out var v); return (hr, v); }, x => { var hr = x.ProfileNames(out var v); return (hr, v); }, x => { var hr = x.SupportedPropertyNames(out var v); return (hr, v); }); }
                    finally { ComObjectMarshaller.Release(manager); }
                }
            default: throw new NotSupportedException($"No cloud provider adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static IReadOnlyList<VirtualBoxCloudProvider> ReadCloudProviders<TManager, TProvider>(
        TManager manager, Func<TManager, (int Result, IntPtr Pointer)> getProviders, Func<IntPtr, TProvider> createProvider,
        Func<TProvider, (int Result, IntPtr Value)> getName, Func<TProvider, (int Result, IntPtr Value)> getShortName,
        Func<TProvider, (int Result, IntPtr Value)> getId, Func<TProvider, (int Result, IntPtr Pointer)> getProfileNames,
        Func<TProvider, (int Result, IntPtr Pointer)> getSupportedProperties) where TProvider : class
    {
        var result = getProviders(manager);
        using var array = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, "ICloudProviderManager.Providers");
        var providers = ComSafeArrayMarshaller.ReadInterfaceArray<TProvider>(array);
        try
        {
            var snapshots = new List<VirtualBoxCloudProvider>(providers.Count);
            foreach (var provider in providers)
                snapshots.Add(new VirtualBoxCloudProvider(ReadNatBstr(provider, getId, "ICloudProvider.Id"),
                    ReadNatBstr(provider, getName, "ICloudProvider.Name"),
                    ReadNatBstr(provider, getShortName, "ICloudProvider.ShortName"),
                    ReadCloudBstrArray(provider, getProfileNames, "ICloudProvider.ProfileNames"),
                    ReadCloudBstrArray(provider, getSupportedProperties, "ICloudProvider.SupportedPropertyNames")));
            return snapshots.AsReadOnly();
        }
        finally { foreach (var provider in providers) ComObjectMarshaller.Release(provider); }
    }

    private static IReadOnlyList<string> ReadCloudBstrArray<T>(T instance, Func<T, (int Result, IntPtr Pointer)> getter, string operation)
    {
        var result = getter(instance);
        using var array = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, operation);
        return ComSafeArrayMarshaller.ReadBstrArray(array);
    }

    /// <summary>Reads the configured property values for a named cloud profile.</summary>
    public IReadOnlyDictionary<string, string> GetCloudProfileProperties(string providerId, string profileName)
    {
        if (string.IsNullOrWhiteSpace(providerId)) throw new ArgumentException("A cloud provider ID is required.", nameof(providerId));
        if (string.IsNullOrWhiteSpace(profileName)) throw new ArgumentException("A cloud profile name is required.", nameof(profileName));
        IReadOnlyDictionary<string, string>? result = null;
        void Read<TProvider, TProfile>(TProvider provider, Func<TProvider, IntPtr, (int Result, IntPtr Pointer)> getProfile,
            Func<IntPtr, TProfile> createProfile, Func<TProvider, (int Result, IntPtr Pointer)> getSupportedNames,
            CloudProfileGetProperties<TProfile> getProperties) where TProfile : class
        {
            using var name = BStrHandle.Allocate(profileName);
            var profileResult = getProfile(provider, name.DangerousGetHandle());
            HResult.ThrowIfFailed(profileResult.Result, "ICloudProvider.GetProfileByName");
            if (profileResult.Pointer == IntPtr.Zero) throw new InvalidOperationException($"Cloud profile '{profileName}' was not found for provider '{providerId}'.");
            var profile = createProfile(profileResult.Pointer);
            try
            {
                var supportedNames = ReadCloudBstrArray(provider, getSupportedNames, "ICloudProvider.SupportedPropertyNames");
                using var requestedNames = ComSafeArrayMarshaller.CreateBstrArray(supportedNames);
                var hr = getProperties(profile, requestedNames.DangerousGetHandle(), out var returnedNamesPointer, out var returnedValuesPointer);
                using var returnedNames = ComSafeArrayHandle.FromOwned(returnedNamesPointer);
                using var returnedValues = ComSafeArrayHandle.FromOwned(returnedValuesPointer);
                HResult.ThrowIfFailed(hr, "ICloudProfile.GetProperties");
                var keys = ComSafeArrayMarshaller.ReadBstrArray(returnedNames);
                var values = ComSafeArrayMarshaller.ReadBstrArray(returnedValues);
                if (keys.Count != values.Count) throw new InvalidOperationException("VirtualBox returned mismatched cloud profile property-name and value arrays.");
                var dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
                for (var index = 0; index < keys.Count; index++) dictionary[keys[index]] = values[index];
                result = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(dictionary);
            }
            finally { ComObjectMarshaller.Release(profile); }
        }
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Read(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProfile>(p), p => { var hr = p.SupportedPropertyNames(out var v); return (hr, v); }, (VirtualBox.Interop.V6_1_4.ICloudProfile p, IntPtr n, out IntPtr names, out IntPtr values) => p.GetProperties(n,out names,out values)), providerId); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Read(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProfile>(p), p => { var hr = p.SupportedPropertyNames(out var v); return (hr, v); }, (VirtualBox.Interop.V7_0_6.ICloudProfile p, IntPtr n, out IntPtr names, out IntPtr values) => p.GetProperties(n,out names,out values)), providerId); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Read(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProfile>(p), p => { var hr = p.SupportedPropertyNames(out var v); return (hr, v); }, (VirtualBox.Interop.V7_1_8.ICloudProfile p, IntPtr n, out IntPtr names, out IntPtr values) => p.GetProperties(n,out names,out values)), providerId); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Read(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProfile>(p), p => { var hr = p.SupportedPropertyNames(out var v); return (hr, v); }, (VirtualBox.Interop.V7_2_24.ICloudProfile p, IntPtr n, out IntPtr names, out IntPtr values) => p.GetProperties(n,out names,out values)), providerId); break;
            default: throw new NotSupportedException($"No cloud profile adapter is registered for '{_profile.InteropNamespace}'.");
        }
        return result ?? new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(new Dictionary<string, string>());
    }

    private delegate int CloudProfileGetProperties<TProfile>(TProfile profile, IntPtr names, out IntPtr returnedNames, out IntPtr returnedValues) where TProfile : class;

    /// <summary>Creates a cloud profile and persists it with the selected provider.</summary>
    public void CreateCloudProfile(string providerId, string profileName, IReadOnlyList<string> propertyNames, IReadOnlyList<string> propertyValues)
    {
        ValidateCloudProfileInputs(providerId, profileName, propertyNames, propertyValues);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => { using var name = BStrHandle.Allocate(profileName); using var names = ComSafeArrayMarshaller.CreateBstrArray(propertyNames); using var values = ComSafeArrayMarshaller.CreateBstrArray(propertyValues); HResult.ThrowIfFailed(provider.CreateProfile(name.DangerousGetHandle(), names.DangerousGetHandle(), values.DangerousGetHandle()), "ICloudProvider.CreateProfile"); HResult.ThrowIfFailed(provider.SaveProfiles(), "ICloudProvider.SaveProfiles"); }, providerId); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => { using var name = BStrHandle.Allocate(profileName); using var names = ComSafeArrayMarshaller.CreateBstrArray(propertyNames); using var values = ComSafeArrayMarshaller.CreateBstrArray(propertyValues); HResult.ThrowIfFailed(provider.CreateProfile(name.DangerousGetHandle(), names.DangerousGetHandle(), values.DangerousGetHandle()), "ICloudProvider.CreateProfile"); HResult.ThrowIfFailed(provider.SaveProfiles(), "ICloudProvider.SaveProfiles"); }, providerId); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => { using var name = BStrHandle.Allocate(profileName); using var names = ComSafeArrayMarshaller.CreateBstrArray(propertyNames); using var values = ComSafeArrayMarshaller.CreateBstrArray(propertyValues); HResult.ThrowIfFailed(provider.CreateProfile(name.DangerousGetHandle(), names.DangerousGetHandle(), values.DangerousGetHandle()), "ICloudProvider.CreateProfile"); HResult.ThrowIfFailed(provider.SaveProfiles(), "ICloudProvider.SaveProfiles"); }, providerId); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => { using var name = BStrHandle.Allocate(profileName); using var names = ComSafeArrayMarshaller.CreateBstrArray(propertyNames); using var values = ComSafeArrayMarshaller.CreateBstrArray(propertyValues); HResult.ThrowIfFailed(provider.CreateProfile(name.DangerousGetHandle(), names.DangerousGetHandle(), values.DangerousGetHandle()), "ICloudProvider.CreateProfile"); HResult.ThrowIfFailed(provider.SaveProfiles(), "ICloudProvider.SaveProfiles"); }, providerId); break;
            default: throw new NotSupportedException($"No cloud profile adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Updates cloud profile properties and persists them with the selected provider.</summary>
    public void SetCloudProfileProperties(string providerId, string profileName, IReadOnlyList<string> propertyNames, IReadOnlyList<string> propertyValues)
    {
        ValidateCloudProfileInputs(providerId, profileName, propertyNames, propertyValues);
        if (propertyNames.Count == 0) throw new ArgumentException("At least one cloud profile property is required.", nameof(propertyNames));
        void Update<TProvider, TProfile>(TProvider provider, Func<TProvider, IntPtr, (int Result, IntPtr Pointer)> getProfile, Func<IntPtr, TProfile> createProfile, Func<TProfile, IntPtr, IntPtr, int> setProperties, Func<TProvider, int> save)
        {
            using var name = BStrHandle.Allocate(profileName);
            var result = getProfile(provider, name.DangerousGetHandle());
            HResult.ThrowIfFailed(result.Result, "ICloudProvider.GetProfileByName");
            if (result.Pointer == IntPtr.Zero) throw new InvalidOperationException($"Cloud profile '{profileName}' was not found for provider '{providerId}'.");
            var profile = createProfile(result.Pointer);
            try
            {
                using var names = ComSafeArrayMarshaller.CreateBstrArray(propertyNames);
                using var values = ComSafeArrayMarshaller.CreateBstrArray(propertyValues);
                HResult.ThrowIfFailed(setProperties(profile, names.DangerousGetHandle(), values.DangerousGetHandle()), "ICloudProfile.SetProperties");
                HResult.ThrowIfFailed(save(provider), "ICloudProvider.SaveProfiles");
            }
            finally { ComObjectMarshaller.Release(profile); }
        }
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Update(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProfile>(p), (p,n,v) => p.SetProperties(n,v), p => p.SaveProfiles()), providerId); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Update(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProfile>(p), (p,n,v) => p.SetProperties(n,v), p => p.SaveProfiles()), providerId); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Update(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProfile>(p), (p,n,v) => p.SetProperties(n,v), p => p.SaveProfiles()), providerId); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Update(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProfile>(p), (p,n,v) => p.SetProperties(n,v), p => p.SaveProfiles()), providerId); break;
            default: throw new NotSupportedException($"No cloud profile adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Removes a cloud profile and persists the provider's profile collection.</summary>
    public void RemoveCloudProfile(string providerId, string profileName)
    {
        if (string.IsNullOrWhiteSpace(providerId)) throw new ArgumentException("A cloud provider ID is required.", nameof(providerId));
        if (string.IsNullOrWhiteSpace(profileName)) throw new ArgumentException("A cloud profile name is required.", nameof(profileName));
        void Remove<TProvider, TProfile>(TProvider provider, Func<TProvider, IntPtr, (int Result, IntPtr Pointer)> getProfile, Func<IntPtr, TProfile> createProfile, Func<TProfile, int> remove, Func<TProvider, int> save)
        {
            using var name = BStrHandle.Allocate(profileName);
            var result = getProfile(provider, name.DangerousGetHandle());
            HResult.ThrowIfFailed(result.Result, "ICloudProvider.GetProfileByName");
            if (result.Pointer == IntPtr.Zero) throw new InvalidOperationException($"Cloud profile '{profileName}' was not found for provider '{providerId}'.");
            var profile = createProfile(result.Pointer);
            try { HResult.ThrowIfFailed(remove(profile), "ICloudProfile.Remove"); HResult.ThrowIfFailed(save(provider), "ICloudProvider.SaveProfiles"); }
            finally { ComObjectMarshaller.Release(profile); }
        }
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Remove(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProfile>(p), p => p.Remove(), p => p.SaveProfiles()), providerId); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Remove(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProfile>(p), p => p.Remove(), p => p.SaveProfiles()), providerId); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Remove(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProfile>(p), p => p.Remove(), p => p.SaveProfiles()), providerId); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteCloudProviderOperation(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, provider => Remove(provider, (p,n) => { var hr = p.GetProfileByName(n, out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProfile>(p), p => p.Remove(), p => p.SaveProfiles()), providerId); break;
            default: throw new NotSupportedException($"No cloud profile adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static void ValidateCloudProfileInputs(string providerId, string profileName, IReadOnlyList<string> propertyNames, IReadOnlyList<string> propertyValues)
    {
        if (string.IsNullOrWhiteSpace(providerId)) throw new ArgumentException("A cloud provider ID is required.", nameof(providerId));
        if (string.IsNullOrWhiteSpace(profileName)) throw new ArgumentException("A cloud profile name is required.", nameof(profileName));
        if (propertyNames is null) throw new ArgumentNullException(nameof(propertyNames));
        if (propertyValues is null) throw new ArgumentNullException(nameof(propertyValues));
        if (propertyNames.Count != propertyValues.Count) throw new ArgumentException("Cloud profile property names and values must have the same number of entries.");
        if (propertyNames.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Cloud profile property names cannot be blank.", nameof(propertyNames));
        if (propertyNames.Distinct(StringComparer.Ordinal).Count() != propertyNames.Count) throw new ArgumentException("Cloud profile property names must be unique.", nameof(propertyNames));
    }

    private static void ExecuteCloudProviderOperation<TVirtualBox, TManager, TProvider>(
        TVirtualBox virtualBox, Func<TVirtualBox, (int Result, IntPtr Pointer)> getManager, Func<IntPtr, TManager> createManager,
        Func<TManager, (int Result, IntPtr Pointer)> getProviders, Func<IntPtr, TProvider> createProvider,
        Func<TProvider, (int Result, IntPtr Value)> getProviderId, Action<TProvider> action, string providerId)
        where TManager : class where TProvider : class
    {
        var managerResult = getManager(virtualBox);
        if (managerResult.Result < 0) { if (managerResult.Pointer != IntPtr.Zero) Marshal.Release(managerResult.Pointer); HResult.ThrowIfFailed(managerResult.Result, "IVirtualBox.CloudProviderManager"); }
        if (managerResult.Pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no cloud provider manager.");
        var manager = createManager(managerResult.Pointer);
        try
        {
            var providerResult = getProviders(manager);
            using var array = ComSafeArrayHandle.FromOwned(providerResult.Pointer);
            HResult.ThrowIfFailed(providerResult.Result, "ICloudProviderManager.Providers");
            var providers = ComSafeArrayMarshaller.ReadInterfaceArray<TProvider>(array);
            TProvider? selected = null;
            try
            {
                foreach (var provider in providers)
                {
                    if (string.Equals(ReadNatBstr(provider, getProviderId, "ICloudProvider.Id"), providerId, StringComparison.OrdinalIgnoreCase)) { selected = provider; break; }
                }
            }
            finally { foreach (var provider in providers) if (!ReferenceEquals(provider, selected)) ComObjectMarshaller.Release(provider); }
            if (selected is null) throw new KeyNotFoundException($"Cloud provider '{providerId}' was not found.");
            try { action(selected); }
            finally { ComObjectMarshaller.Release(selected); }
        }
        finally { ComObjectMarshaller.Release(manager); }
    }

    /// <summary>Gets profiles belonging to a cloud provider identified by its provider ID.</summary>
    public IReadOnlyList<VirtualBoxCloudProfile> GetCloudProfiles(string providerId)
    {
        if (string.IsNullOrWhiteSpace(providerId)) throw new ArgumentException("A cloud provider ID is required.", nameof(providerId));
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) return GetCloudProfilesCore(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, p => { var hr = p.Profiles(out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudProfile>(p), p => { var hr = p.Name(out var v); return (hr, v); }, p => { var hr = p.ProviderId(out var v); return (hr, v); }, providerId);
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) return GetCloudProfilesCore(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, p => { var hr = p.Profiles(out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudProfile>(p), p => { var hr = p.Name(out var v); return (hr, v); }, p => { var hr = p.ProviderId(out var v); return (hr, v); }, providerId);
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) return GetCloudProfilesCore(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, p => { var hr = p.Profiles(out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudProfile>(p), p => { var hr = p.Name(out var v); return (hr, v); }, p => { var hr = p.ProviderId(out var v); return (hr, v); }, providerId);
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) return GetCloudProfilesCore(root.Value, v => { var hr = v.CloudProviderManager(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProviderManager>(p), m => { var hr = m.Providers(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProvider>(p), p => { var hr = p.Id(out var v); return (hr, v); }, p => { var hr = p.Profiles(out var v); return (hr, v); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudProfile>(p), p => { var hr = p.Name(out var v); return (hr, v); }, p => { var hr = p.ProviderId(out var v); return (hr, v); }, providerId);
            default: throw new NotSupportedException($"No cloud profile adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static IReadOnlyList<VirtualBoxCloudProfile> GetCloudProfilesCore<TVirtualBox, TManager, TProvider, TProfile>(
        TVirtualBox virtualBox, Func<TVirtualBox, (int Result, IntPtr Pointer)> getManager, Func<IntPtr, TManager> createManager,
        Func<TManager, (int Result, IntPtr Pointer)> getProviders, Func<IntPtr, TProvider> createProvider,
        Func<TProvider, (int Result, IntPtr Value)> getProviderId, Func<TProvider, (int Result, IntPtr Pointer)> getProfiles,
        Func<IntPtr, TProfile> createProfile, Func<TProfile, (int Result, IntPtr Value)> getName,
        Func<TProfile, (int Result, IntPtr Value)> getProfileProviderId, string providerId)
        where TManager : class where TProvider : class where TProfile : class
    {
        var managerResult = getManager(virtualBox);
        if (managerResult.Result < 0) { if (managerResult.Pointer != IntPtr.Zero) Marshal.Release(managerResult.Pointer); HResult.ThrowIfFailed(managerResult.Result, "IVirtualBox.CloudProviderManager"); }
        if (managerResult.Pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no cloud provider manager.");
        var manager = createManager(managerResult.Pointer);
        try
        {
            var providerResult = getProviders(manager);
            using var providerArray = ComSafeArrayHandle.FromOwned(providerResult.Pointer);
            HResult.ThrowIfFailed(providerResult.Result, "ICloudProviderManager.Providers");
            var providers = ComSafeArrayMarshaller.ReadInterfaceArray<TProvider>(providerArray);
            try
            {
                foreach (var provider in providers)
                {
                    var id = ReadNatBstr(provider, getProviderId, "ICloudProvider.Id");
                    if (string.Equals(id, providerId, StringComparison.OrdinalIgnoreCase))
                        return ReadCloudProfiles(provider, getProfiles, createProfile, getName, getProfileProviderId);
                }
                throw new KeyNotFoundException($"Cloud provider '{providerId}' was not found.");
            }
            finally { foreach (var provider in providers) ComObjectMarshaller.Release(provider); }
        }
        finally { ComObjectMarshaller.Release(manager); }
    }

    private static IReadOnlyList<VirtualBoxCloudProfile> ReadCloudProfiles<TProvider, TProfile>(TProvider provider,
        Func<TProvider, (int Result, IntPtr Pointer)> getProfiles, Func<IntPtr, TProfile> createProfile,
        Func<TProfile, (int Result, IntPtr Value)> getName, Func<TProfile, (int Result, IntPtr Value)> getProviderId)
        where TProfile : class
    {
        var result = getProfiles(provider);
        using var array = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, "ICloudProvider.Profiles");
        var profiles = ComSafeArrayMarshaller.ReadInterfaceArray<TProfile>(array);
        try
        {
            var snapshots = new List<VirtualBoxCloudProfile>(profiles.Count);
            foreach (var profile in profiles)
                snapshots.Add(new VirtualBoxCloudProfile(ReadNatBstr(profile, getName, "ICloudProfile.Name"),
                    ReadNatBstr(profile, getProviderId, "ICloudProfile.ProviderId")));
            return snapshots.AsReadOnly();
        }
        finally { foreach (var profile in profiles) ComObjectMarshaller.Release(profile); }
    }

    /// <summary>Gets all global VirtualBox extra-data key/value pairs.</summary>
    public IReadOnlyDictionary<string, string> GetGlobalExtraData()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) return ReadExtraData(root.Value, v => { var hr = v.GetExtraDataKeys(out var p); return (hr, p); }, (v,k) => { var hr = v.GetExtraData(k, out var p); return (hr, p); }, "IVirtualBox");
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) return ReadExtraData(root.Value, v => { var hr = v.GetExtraDataKeys(out var p); return (hr, p); }, (v,k) => { var hr = v.GetExtraData(k, out var p); return (hr, p); }, "IVirtualBox");
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) return ReadExtraData(root.Value, v => { var hr = v.GetExtraDataKeys(out var p); return (hr, p); }, (v,k) => { var hr = v.GetExtraData(k, out var p); return (hr, p); }, "IVirtualBox");
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) return ReadExtraData(root.Value, v => { var hr = v.GetExtraDataKeys(out var p); return (hr, p); }, (v,k) => { var hr = v.GetExtraData(k, out var p); return (hr, p); }, "IVirtualBox");
            default: throw new NotSupportedException($"No extra-data adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Sets a global extra-data value. An empty value removes the key.</summary>
    public void SetGlobalExtraData(string key, string value)
    {
        ValidateExtraData(key, value);
        using var keyHandle = BStrHandle.Allocate(key);
        using var valueHandle = BStrHandle.Allocate(value);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.SetExtraData(keyHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle()), "IVirtualBox.SetExtraData"); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.SetExtraData(keyHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle()), "IVirtualBox.SetExtraData"); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.SetExtraData(keyHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle()), "IVirtualBox.SetExtraData"); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.SetExtraData(keyHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle()), "IVirtualBox.SetExtraData"); break;
            default: throw new NotSupportedException($"No extra-data adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Gets all extra-data key/value pairs for a machine identified by name or UUID.</summary>
    public IReadOnlyDictionary<string, string> GetMachineExtraData(string machineNameOrId)
    {
        ValidateMachineNameOrId(machineNameOrId);
        IReadOnlyDictionary<string, string>? result = null;
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteMachine(root.Value, n => { var hr = root.Value.FindMachine(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(p), machine => result = ReadExtraData(machine, m => { var hr = m.GetExtraDataKeys(out var p); return (hr, p); }, (m,k) => { var hr = m.GetExtraData(k, out var p); return (hr, p); }, "IMachine"), machineNameOrId); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteMachine(root.Value, n => { var hr = root.Value.FindMachine(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(p), machine => result = ReadExtraData(machine, m => { var hr = m.GetExtraDataKeys(out var p); return (hr, p); }, (m,k) => { var hr = m.GetExtraData(k, out var p); return (hr, p); }, "IMachine"), machineNameOrId); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteMachine(root.Value, n => { var hr = root.Value.FindMachine(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(p), machine => result = ReadExtraData(machine, m => { var hr = m.GetExtraDataKeys(out var p); return (hr, p); }, (m,k) => { var hr = m.GetExtraData(k, out var p); return (hr, p); }, "IMachine"), machineNameOrId); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteMachine(root.Value, n => { var hr = root.Value.FindMachine(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(p), machine => result = ReadExtraData(machine, m => { var hr = m.GetExtraDataKeys(out var p); return (hr, p); }, (m,k) => { var hr = m.GetExtraData(k, out var p); return (hr, p); }, "IMachine"), machineNameOrId); break;
            default: throw new NotSupportedException($"No machine extra-data adapter is registered for '{_profile.InteropNamespace}'.");
        }
        return result ?? new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(new Dictionary<string, string>());
    }

    /// <summary>Sets a machine extra-data value. An empty value removes the key.</summary>
    public void SetMachineExtraData(string machineNameOrId, string key, string value)
    {
        ValidateMachineNameOrId(machineNameOrId);
        ValidateExtraData(key, value);
        using var keyHandle = BStrHandle.Allocate(key);
        using var valueHandle = BStrHandle.Allocate(value);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteMachine(root.Value, n => { var hr = root.Value.FindMachine(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IMachine>(p), machine => HResult.ThrowIfFailed(machine.SetExtraData(keyHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle()), "IMachine.SetExtraData"), machineNameOrId); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteMachine(root.Value, n => { var hr = root.Value.FindMachine(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IMachine>(p), machine => HResult.ThrowIfFailed(machine.SetExtraData(keyHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle()), "IMachine.SetExtraData"), machineNameOrId); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteMachine(root.Value, n => { var hr = root.Value.FindMachine(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IMachine>(p), machine => HResult.ThrowIfFailed(machine.SetExtraData(keyHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle()), "IMachine.SetExtraData"), machineNameOrId); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteMachine(root.Value, n => { var hr = root.Value.FindMachine(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IMachine>(p), machine => HResult.ThrowIfFailed(machine.SetExtraData(keyHandle.DangerousGetHandle(), valueHandle.DangerousGetHandle()), "IMachine.SetExtraData"), machineNameOrId); break;
            default: throw new NotSupportedException($"No machine extra-data adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static IReadOnlyDictionary<string, string> ReadExtraData<T>(T instance,
        Func<T, (int Result, IntPtr Pointer)> getKeys, Func<T, IntPtr, (int Result, IntPtr Value)> getValue, string operation)
    {
        var keys = ReadCloudBstrArray(instance, getKeys, operation + ".GetExtraDataKeys");
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            using var keyHandle = BStrHandle.Allocate(key);
            values[key] = ReadNatBstr(instance, item => getValue(item, keyHandle.DangerousGetHandle()), operation + ".GetExtraData");
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(values);
    }

    private static void ExecuteMachine<TRoot, TMachine>(TRoot root, Func<IntPtr, (int Result, IntPtr Pointer)> find,
        Func<IntPtr, TMachine> marshal, Action<TMachine> action, string machineNameOrId) where TMachine : class
    {
        using var name = BStrHandle.Allocate(machineNameOrId);
        var (result, pointer) = find(name.DangerousGetHandle());
        HResult.ThrowIfFailed(result, "IVirtualBox.FindMachine");
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no machine named or identified by '{machineNameOrId}'.");
        var machine = marshal(pointer);
        try { action(machine); }
        finally { ComObjectMarshaller.Release(machine); }
    }

    private static void ValidateMachineNameOrId(string machineNameOrId)
    {
        if (string.IsNullOrWhiteSpace(machineNameOrId)) throw new ArgumentException("A machine name or UUID is required.", nameof(machineNameOrId));
    }

    private static void ValidateExtraData(string key, string value)
    {
        if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("An extra-data key is required.", nameof(key));
        if (value is null) throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Gets immutable snapshots of configured cloud networks (VirtualBox 7.0 and later).</summary>
    public IReadOnlyList<VirtualBoxCloudNetwork> GetCloudNetworks()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) return ReadCloudNetworks(root.Value, v => { var hr = v.CloudNetworks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudNetwork>(p), n => { var hr = n.NetworkName(out var v); return (hr, v); }, n => { var hr = n.Enabled(out var v); return (hr, v); }, n => { var hr = n.Provider(out var v); return (hr, v); }, n => { var hr = n.Profile(out var v); return (hr, v); }, n => { var hr = n.NetworkId(out var v); return (hr, v); });
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) return ReadCloudNetworks(root.Value, v => { var hr = v.CloudNetworks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudNetwork>(p), n => { var hr = n.NetworkName(out var v); return (hr, v); }, n => { var hr = n.Enabled(out var v); return (hr, v); }, n => { var hr = n.Provider(out var v); return (hr, v); }, n => { var hr = n.Profile(out var v); return (hr, v); }, n => { var hr = n.NetworkId(out var v); return (hr, v); });
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) return ReadCloudNetworks(root.Value, v => { var hr = v.CloudNetworks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudNetwork>(p), n => { var hr = n.NetworkName(out var v); return (hr, v); }, n => { var hr = n.Enabled(out var v); return (hr, v); }, n => { var hr = n.Provider(out var v); return (hr, v); }, n => { var hr = n.Profile(out var v); return (hr, v); }, n => { var hr = n.NetworkId(out var v); return (hr, v); });
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) return ReadCloudNetworks(root.Value, v => { var hr = v.CloudNetworks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudNetwork>(p), n => { var hr = n.NetworkName(out var v); return (hr, v); }, n => { var hr = n.Enabled(out var v); return (hr, v); }, n => { var hr = n.Provider(out var v); return (hr, v); }, n => { var hr = n.Profile(out var v); return (hr, v); }, n => { var hr = n.NetworkId(out var v); return (hr, v); });
            default: throw new NotSupportedException($"No cloud network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static IReadOnlyList<VirtualBoxCloudNetwork> ReadCloudNetworks<THost, TNetwork>(THost host,
        Func<THost, (int Result, IntPtr Pointer)> getNetworks, Func<IntPtr, TNetwork> createNetwork,
        Func<TNetwork, (int Result, IntPtr Value)> getName, Func<TNetwork, (int Result, int Value)> getEnabled,
        Func<TNetwork, (int Result, IntPtr Value)> getProvider, Func<TNetwork, (int Result, IntPtr Value)> getProfile,
        Func<TNetwork, (int Result, IntPtr Value)> getNetworkId) where TNetwork : class
    {
        var result = getNetworks(host);
        using var array = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, "IVirtualBox.CloudNetworks");
        var networks = ComSafeArrayMarshaller.ReadInterfaceArray<TNetwork>(array);
        try
        {
            var snapshots = new List<VirtualBoxCloudNetwork>(networks.Count);
            foreach (var network in networks)
                snapshots.Add(new VirtualBoxCloudNetwork(ReadNatBstr(network, getName, "ICloudNetwork.NetworkName"),
                    ReadNatBoolean(network, getEnabled, "ICloudNetwork.Enabled"),
                    ReadNatBstr(network, getProvider, "ICloudNetwork.Provider"),
                    ReadNatBstr(network, getProfile, "ICloudNetwork.Profile"),
                    ReadNatBstr(network, getNetworkId, "ICloudNetwork.NetworkId")));
            return snapshots.AsReadOnly();
        }
        finally { foreach (var network in networks) ComObjectMarshaller.Release(network); }
    }

    /// <summary>Creates a cloud network (VirtualBox 7.0 and later).</summary>
    public void CreateCloudNetwork(string networkName)
    {
        ValidateCloudNetworkName(networkName);
        using var name = BStrHandle.Allocate(networkName);
        IntPtr network = IntPtr.Zero;
        try
        {
            switch (_profile.InteropNamespace)
            {
                case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateCloudNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateCloudNetwork"); break;
                case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateCloudNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateCloudNetwork"); break;
                case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateCloudNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateCloudNetwork"); break;
                case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) HResult.ThrowIfFailed(root.Value.CreateCloudNetwork(name.DangerousGetHandle(), out network), "IVirtualBox.CreateCloudNetwork"); break;
                default: throw new NotSupportedException($"No cloud network adapter is registered for '{_profile.InteropNamespace}'.");
            }
            if (network == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no cloud network after creating '{networkName}'.");
        }
        finally { if (network != IntPtr.Zero) Marshal.Release(network); }
    }

    /// <summary>Removes a cloud network by name (VirtualBox 7.0 and later).</summary>
    public void RemoveCloudNetwork(string networkName)
    {
        ValidateCloudNetworkName(networkName);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteCloudNetworkPointer(networkName, n => { var hr = root.Value.FindCloudNetworkByName(n, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveCloudNetwork(p), "IVirtualBox.RemoveCloudNetwork")); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteCloudNetworkPointer(networkName, n => { var hr = root.Value.FindCloudNetworkByName(n, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveCloudNetwork(p), "IVirtualBox.RemoveCloudNetwork")); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteCloudNetworkPointer(networkName, n => { var hr = root.Value.FindCloudNetworkByName(n, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveCloudNetwork(p), "IVirtualBox.RemoveCloudNetwork")); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteCloudNetworkPointer(networkName, n => { var hr = root.Value.FindCloudNetworkByName(n, out var p); return (hr, p); }, p => HResult.ThrowIfFailed(root.Value.RemoveCloudNetwork(p), "IVirtualBox.RemoveCloudNetwork")); break;
            default: throw new NotSupportedException($"No cloud network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Updates selected cloud network properties; null values leave existing settings unchanged.</summary>
    public void SetCloudNetworkConfiguration(string networkName, bool? enabled = null, string? provider = null, string? profile = null, string? networkId = null)
    {
        ValidateCloudNetworkName(networkName);
        if (!enabled.HasValue && provider is null && profile is null && networkId is null) throw new ArgumentException("Specify at least one cloud network setting to update.");
        void Configure<T>(T network, Func<T, int, int> setEnabled, Func<T, IntPtr, int> setProvider, Func<T, IntPtr, int> setProfile, Func<T, IntPtr, int> setNetworkId)
        {
            if (enabled.HasValue) HResult.ThrowIfFailed(setEnabled(network, enabled.Value ? 1 : 0), "ICloudNetwork.Enabled");
            if (provider is not null) { using var value = BStrHandle.Allocate(provider); HResult.ThrowIfFailed(setProvider(network, value.DangerousGetHandle()), "ICloudNetwork.Provider"); }
            if (profile is not null) { using var value = BStrHandle.Allocate(profile); HResult.ThrowIfFailed(setProfile(network, value.DangerousGetHandle()), "ICloudNetwork.Profile"); }
            if (networkId is not null) { using var value = BStrHandle.Allocate(networkId); HResult.ThrowIfFailed(setNetworkId(network, value.DangerousGetHandle()), "ICloudNetwork.NetworkId"); }
        }
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteCloudNetwork(networkName, n => { var hr = root.Value.FindCloudNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.ICloudNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.Provider(v), (x,v)=>x.Profile(v), (x,v)=>x.NetworkId(v))); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteCloudNetwork(networkName, n => { var hr = root.Value.FindCloudNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.ICloudNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.Provider(v), (x,v)=>x.Profile(v), (x,v)=>x.NetworkId(v))); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteCloudNetwork(networkName, n => { var hr = root.Value.FindCloudNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.ICloudNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.Provider(v), (x,v)=>x.Profile(v), (x,v)=>x.NetworkId(v))); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteCloudNetwork(networkName, n => { var hr = root.Value.FindCloudNetworkByName(n, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.ICloudNetwork>(p), s => Configure(s, (x,v)=>x.Enabled(v), (x,v)=>x.Provider(v), (x,v)=>x.Profile(v), (x,v)=>x.NetworkId(v))); break;
            default: throw new NotSupportedException($"No cloud network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static void ValidateCloudNetworkName(string networkName)
    {
        if (string.IsNullOrWhiteSpace(networkName)) throw new ArgumentException("A cloud network name is required.", nameof(networkName));
    }

    private static void ExecuteCloudNetwork<TNetwork>(string networkName, Func<IntPtr, (int Result, IntPtr Pointer)> find, Func<IntPtr, TNetwork> marshal, Action<TNetwork> action) where TNetwork : class
    {
        using var name = BStrHandle.Allocate(networkName);
        var (result, pointer) = find(name.DangerousGetHandle());
        HResult.ThrowIfFailed(result, "IVirtualBox.FindCloudNetworkByName");
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no cloud network named '{networkName}'.");
        var instance = marshal(pointer);
        try { action(instance); }
        finally { ComObjectMarshaller.Release(instance); }
    }

    private static void ExecuteCloudNetworkPointer(string networkName, Func<IntPtr, (int Result, IntPtr Pointer)> find, Action<IntPtr> action)
    {
        using var name = BStrHandle.Allocate(networkName);
        var (result, pointer) = find(name.DangerousGetHandle());
        HResult.ThrowIfFailed(result, "IVirtualBox.FindCloudNetworkByName");
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no cloud network named '{networkName}'.");
        try { action(pointer); }
        finally { Marshal.Release(pointer); }
    }

    /// <summary>Gets immutable snapshots of all installed VirtualBox extension packs.</summary>
    public IReadOnlyList<VirtualBoxExtensionPack> GetExtensionPacks()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>())
                {
                    HResult.ThrowIfFailed(root.Value.ExtensionPackManager(out var pointer), "IVirtualBox.ExtensionPackManager");
                    if (pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no extension pack manager.");
                    var manager = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IExtPackManager>(pointer);
                    try { return ReadExtensionPacks(manager, m => { var hr = m.InstalledExtPacks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IExtPackBase>(p), x => { var hr = x.Name(out var v); return (hr, v); }, x => { var hr = x.Description(out var v); return (hr, v); }, x => { var hr = x.Version(out var v); return (hr, v); }, x => { var hr = x.Revision(out var v); return (hr, v); }, x => { var hr = x.Edition(out var v); return (hr, v); }, x => { var hr = x.Usable(out var v); return (hr, v); }, x => { var hr = x.WhyUnusable(out var v); return (hr, v); }); }
                    finally { ComObjectMarshaller.Release(manager); }
                }
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                {
                    HResult.ThrowIfFailed(root.Value.ExtensionPackManager(out var pointer), "IVirtualBox.ExtensionPackManager");
                    if (pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no extension pack manager.");
                    var manager = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IExtPackManager>(pointer);
                    try { return ReadExtensionPacks(manager, m => { var hr = m.InstalledExtPacks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IExtPackBase>(p), x => { var hr = x.Name(out var v); return (hr, v); }, x => { var hr = x.Description(out var v); return (hr, v); }, x => { var hr = x.Version(out var v); return (hr, v); }, x => { var hr = x.Revision(out var v); return (hr, v); }, x => { var hr = x.Edition(out var v); return (hr, v); }, x => { var hr = x.Usable(out var v); return (hr, v); }, x => { var hr = x.WhyUnusable(out var v); return (hr, v); }); }
                    finally { ComObjectMarshaller.Release(manager); }
                }
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                {
                    HResult.ThrowIfFailed(root.Value.ExtensionPackManager(out var pointer), "IVirtualBox.ExtensionPackManager");
                    if (pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no extension pack manager.");
                    var manager = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IExtPackManager>(pointer);
                    try { return ReadExtensionPacks(manager, m => { var hr = m.InstalledExtPacks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IExtPackBase>(p), x => { var hr = x.Name(out var v); return (hr, v); }, x => { var hr = x.Description(out var v); return (hr, v); }, x => { var hr = x.Version(out var v); return (hr, v); }, x => { var hr = x.Revision(out var v); return (hr, v); }, x => { var hr = x.Edition(out var v); return (hr, v); }, x => { var hr = x.Usable(out var v); return (hr, v); }, x => { var hr = x.WhyUnusable(out var v); return (hr, v); }); }
                    finally { ComObjectMarshaller.Release(manager); }
                }
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                {
                    HResult.ThrowIfFailed(root.Value.ExtensionPackManager(out var pointer), "IVirtualBox.ExtensionPackManager");
                    if (pointer == IntPtr.Zero) throw new InvalidOperationException("VirtualBox returned no extension pack manager.");
                    var manager = ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IExtPackManager>(pointer);
                    try { return ReadExtensionPacks(manager, m => { var hr = m.InstalledExtPacks(out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IExtPackBase>(p), x => { var hr = x.Name(out var v); return (hr, v); }, x => { var hr = x.Description(out var v); return (hr, v); }, x => { var hr = x.Version(out var v); return (hr, v); }, x => { var hr = x.Revision(out var v); return (hr, v); }, x => { var hr = x.Edition(out var v); return (hr, v); }, x => { var hr = x.Usable(out var v); return (hr, v); }, x => { var hr = x.WhyUnusable(out var v); return (hr, v); }); }
                    finally { ComObjectMarshaller.Release(manager); }
                }
            default:
                throw new NotSupportedException($"No extension-pack adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static IReadOnlyList<VirtualBoxExtensionPack> ReadExtensionPacks<TManager, TExtensionPack>(
        TManager manager, Func<TManager, (int Result, IntPtr Pointer)> getPacks,
        Func<IntPtr, TExtensionPack> createPack,
        Func<TExtensionPack, (int Result, IntPtr Value)> getName,
        Func<TExtensionPack, (int Result, IntPtr Value)> getDescription,
        Func<TExtensionPack, (int Result, IntPtr Value)> getVersion,
        Func<TExtensionPack, (int Result, uint Value)> getRevision,
        Func<TExtensionPack, (int Result, IntPtr Value)> getEdition,
        Func<TExtensionPack, (int Result, int Value)> getUsable,
        Func<TExtensionPack, (int Result, IntPtr Value)> getWhyUnusable)
        where TExtensionPack : class
    {
        var result = getPacks(manager);
        using var array = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, "IExtPackManager.InstalledExtPacks");
        var packs = ComSafeArrayMarshaller.ReadInterfaceArray<TExtensionPack>(array);
        try
        {
            var snapshots = new List<VirtualBoxExtensionPack>(packs.Count);
            foreach (var pack in packs)
            {
                var revision = getRevision(pack);
                HResult.ThrowIfFailed(revision.Result, "IExtPackBase.Revision");
                snapshots.Add(new VirtualBoxExtensionPack(
                    ReadNatBstr(pack, getName, "IExtPackBase.Name"),
                    ReadNatBstr(pack, getDescription, "IExtPackBase.Description"),
                    ReadNatBstr(pack, getVersion, "IExtPackBase.Version"),
                    revision.Value,
                    ReadNatBstr(pack, getEdition, "IExtPackBase.Edition"),
                    ReadNatBoolean(pack, getUsable, "IExtPackBase.Usable"),
                    ReadNatBstr(pack, getWhyUnusable, "IExtPackBase.WhyUnusable")));
            }
            return snapshots.AsReadOnly();
        }
        finally { foreach (var pack in packs) ComObjectMarshaller.Release(pack); }
    }

    /// <summary>Gets immutable snapshots of all configured NAT networks.</summary>
    public IReadOnlyList<VirtualBoxNatNetwork> GetNatNetworks()
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>())
                    return ReadNatNetworks(root.Value,
                        item => { var hr = item.NATNetworks(out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.INATNetwork>(pointer),
                        item => { var hr = item.NetworkName(out var value); return (hr, value); },
                        item => { var hr = item.Enabled(out var value); return (hr, value); },
                        item => { var hr = item.Network(out var value); return (hr, value); },
                        item => { var hr = item.Gateway(out var value); return (hr, value); },
                        item => { var hr = item.IPv6Enabled(out var value); return (hr, value); },
                        item => { var hr = item.IPv6Prefix(out var value); return (hr, value); },
                        item => { var hr = item.AdvertiseDefaultIPv6RouteEnabled(out var value); return (hr, value); });
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                    return ReadNatNetworks(root.Value,
                        item => { var hr = item.NATNetworks(out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.INATNetwork>(pointer),
                        item => { var hr = item.NetworkName(out var value); return (hr, value); },
                        item => { var hr = item.Enabled(out var value); return (hr, value); },
                        item => { var hr = item.Network(out var value); return (hr, value); },
                        item => { var hr = item.Gateway(out var value); return (hr, value); },
                        item => { var hr = item.IPv6Enabled(out var value); return (hr, value); },
                        item => { var hr = item.IPv6Prefix(out var value); return (hr, value); },
                        item => { var hr = item.AdvertiseDefaultIPv6RouteEnabled(out var value); return (hr, value); });
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                    return ReadNatNetworks(root.Value,
                        item => { var hr = item.NATNetworks(out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.INATNetwork>(pointer),
                        item => { var hr = item.NetworkName(out var value); return (hr, value); },
                        item => { var hr = item.Enabled(out var value); return (hr, value); },
                        item => { var hr = item.Network(out var value); return (hr, value); },
                        item => { var hr = item.Gateway(out var value); return (hr, value); },
                        item => { var hr = item.IPv6Enabled(out var value); return (hr, value); },
                        item => { var hr = item.IPv6Prefix(out var value); return (hr, value); },
                        item => { var hr = item.AdvertiseDefaultIPv6RouteEnabled(out var value); return (hr, value); });
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                    return ReadNatNetworks(root.Value,
                        item => { var hr = item.NATNetworks(out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.INATNetwork>(pointer),
                        item => { var hr = item.NetworkName(out var value); return (hr, value); },
                        item => { var hr = item.Enabled(out var value); return (hr, value); },
                        item => { var hr = item.Network(out var value); return (hr, value); },
                        item => { var hr = item.Gateway(out var value); return (hr, value); },
                        item => { var hr = item.IPv6Enabled(out var value); return (hr, value); },
                        item => { var hr = item.IPv6Prefix(out var value); return (hr, value); },
                        item => { var hr = item.AdvertiseDefaultIPv6RouteEnabled(out var value); return (hr, value); });
            default:
                throw new NotSupportedException($"No NAT-network adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static IReadOnlyList<VirtualBoxNatNetwork> ReadNatNetworks<TVirtualBox, TNatNetwork>(
        TVirtualBox virtualBox,
        Func<TVirtualBox, (int Result, IntPtr Pointer)> getNetworks,
        Func<IntPtr, TNatNetwork> createNetwork,
        Func<TNatNetwork, (int Result, IntPtr Value)> getName,
        Func<TNatNetwork, (int Result, int Value)> getEnabled,
        Func<TNatNetwork, (int Result, IntPtr Value)> getNetwork,
        Func<TNatNetwork, (int Result, IntPtr Value)> getGateway,
        Func<TNatNetwork, (int Result, int Value)> getIpv6Enabled,
        Func<TNatNetwork, (int Result, IntPtr Value)> getIpv6Prefix,
        Func<TNatNetwork, (int Result, int Value)> getAdvertiseDefaultIpv6Route)
        where TNatNetwork : class
    {
        var result = getNetworks(virtualBox);
        using var array = ComSafeArrayHandle.FromOwned(result.Pointer);
        HResult.ThrowIfFailed(result.Result, "IVirtualBox.NATNetworks");
        var networks = ComSafeArrayMarshaller.ReadInterfaceArray<TNatNetwork>(array);
        try
        {
            var snapshots = new List<VirtualBoxNatNetwork>(networks.Count);
            foreach (var network in networks)
            {
                snapshots.Add(new VirtualBoxNatNetwork(
                    ReadNatBstr(network, getName, "INATNetwork.NetworkName"),
                    ReadNatBoolean(network, getEnabled, "INATNetwork.Enabled"),
                    ReadNatBstr(network, getNetwork, "INATNetwork.Network"),
                    ReadNatBstr(network, getGateway, "INATNetwork.Gateway"),
                    ReadNatBoolean(network, getIpv6Enabled, "INATNetwork.IPv6Enabled"),
                    ReadNatBstr(network, getIpv6Prefix, "INATNetwork.IPv6Prefix"),
                    ReadNatBoolean(network, getAdvertiseDefaultIpv6Route, "INATNetwork.AdvertiseDefaultIPv6RouteEnabled")));
            }
            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var network in networks) ComObjectMarshaller.Release(network);
        }
    }

    private static string ReadNatBstr<T>(T instance, Func<T, (int Result, IntPtr Value)> getter, string operation)
    {
        var result = getter(instance);
        using var value = BStrHandle.FromOwned(result.Value);
        HResult.ThrowIfFailed(result.Result, operation);
        return value.ToManagedString();
    }

    private static bool ReadNatBoolean<T>(T instance, Func<T, (int Result, int Value)> getter, string operation)
    {
        var result = getter(instance);
        HResult.ThrowIfFailed(result.Result, operation);
        return result.Value != 0;
    }

    /// <summary>Gets immutable snapshots of all registered DHCP servers.</summary>
    public IReadOnlyList<VirtualBoxDhcpServer> GetDhcpServers() => Adapter.GetDhcpServers();

    /// <summary>Creates a DHCP server for the specified network name.</summary>
    public void CreateDhcpServer(string networkName)
    {
        ValidateDhcpNetworkName(networkName);
        using var name = BStrHandle.Allocate(networkName);
        IntPtr server = IntPtr.Zero;
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>())
                    HResult.ThrowIfFailed(root.Value.CreateDHCPServer(name.DangerousGetHandle(), out server), "IVirtualBox.CreateDHCPServer");
                break;
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                    HResult.ThrowIfFailed(root.Value.CreateDHCPServer(name.DangerousGetHandle(), out server), "IVirtualBox.CreateDHCPServer");
                break;
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                    HResult.ThrowIfFailed(root.Value.CreateDHCPServer(name.DangerousGetHandle(), out server), "IVirtualBox.CreateDHCPServer");
                break;
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                    HResult.ThrowIfFailed(root.Value.CreateDHCPServer(name.DangerousGetHandle(), out server), "IVirtualBox.CreateDHCPServer");
                break;
            default:
                throw new NotSupportedException($"No DHCP-server adapter is registered for '{_profile.InteropNamespace}'.");
        }
        if (server == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no DHCP server after creating network '{networkName}'.");
        Marshal.Release(server);
    }

    /// <summary>Removes a registered DHCP server by network name.</summary>
    public void RemoveDhcpServer(string networkName)
    {
        ValidateDhcpNetworkName(networkName);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>())
                    ExecuteDhcpServerPointer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => HResult.ThrowIfFailed(root.Value.RemoveDHCPServer(pointer), "IVirtualBox.RemoveDHCPServer"));
                break;
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                    ExecuteDhcpServerPointer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => HResult.ThrowIfFailed(root.Value.RemoveDHCPServer(pointer), "IVirtualBox.RemoveDHCPServer"));
                break;
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                    ExecuteDhcpServerPointer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => HResult.ThrowIfFailed(root.Value.RemoveDHCPServer(pointer), "IVirtualBox.RemoveDHCPServer"));
                break;
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                    ExecuteDhcpServerPointer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => HResult.ThrowIfFailed(root.Value.RemoveDHCPServer(pointer), "IVirtualBox.RemoveDHCPServer"));
                break;
            default:
                throw new NotSupportedException($"No DHCP-server adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Starts a registered DHCP server on the specified trunk.</summary>
    public void StartDhcpServer(string networkName, string trunkName, string trunkType)
    {
        ValidateDhcpNetworkName(networkName);
        if (string.IsNullOrWhiteSpace(trunkName)) throw new ArgumentException("A DHCP trunk name is required.", nameof(trunkName));
        if (string.IsNullOrWhiteSpace(trunkType)) throw new ArgumentException("A DHCP trunk type is required.", nameof(trunkType));
        void Start<TServer>(TServer server, Func<TServer, IntPtr, IntPtr, int> start)
        {
            using var name = BStrHandle.Allocate(trunkName);
            using var type = BStrHandle.Allocate(trunkType);
            HResult.ThrowIfFailed(start(server, name.DangerousGetHandle(), type.DangerousGetHandle()), "IDHCPServer.Start");
        }
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); }, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IDHCPServer>(pointer), server => Start(server, (s, n, t) => s.Start(n, t)));
                break;
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); }, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IDHCPServer>(pointer), server => Start(server, (s, n, t) => s.Start(n, t)));
                break;
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); }, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IDHCPServer>(pointer), server => Start(server, (s, n, t) => s.Start(n, t)));
                break;
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); }, pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IDHCPServer>(pointer), server => Start(server, (s, n, t) => s.Start(n, t)));
                break;
            default:
                throw new NotSupportedException($"No DHCP-server adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Stops a registered DHCP server.</summary>
    public void StopDhcpServer(string networkName)
    {
        ValidateDhcpNetworkName(networkName);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IDHCPServer>(p), s => HResult.ThrowIfFailed(s.Stop(), "IDHCPServer.Stop")); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IDHCPServer>(p), s => HResult.ThrowIfFailed(s.Stop(), "IDHCPServer.Stop")); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IDHCPServer>(p), s => HResult.ThrowIfFailed(s.Stop(), "IDHCPServer.Stop")); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IDHCPServer>(p), s => HResult.ThrowIfFailed(s.Stop(), "IDHCPServer.Stop")); break;
            default: throw new NotSupportedException($"No DHCP-server adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Restarts a registered DHCP server.</summary>
    public void RestartDhcpServer(string networkName)
    {
        ValidateDhcpNetworkName(networkName);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4": using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>()) ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IDHCPServer>(p), s => HResult.ThrowIfFailed(s.Restart(), "IDHCPServer.Restart")); break;
            case "VirtualBox.Interop.V7_0_6": using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>()) ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IDHCPServer>(p), s => HResult.ThrowIfFailed(s.Restart(), "IDHCPServer.Restart")); break;
            case "VirtualBox.Interop.V7_1_8": using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>()) ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IDHCPServer>(p), s => HResult.ThrowIfFailed(s.Restart(), "IDHCPServer.Restart")); break;
            case "VirtualBox.Interop.V7_2_24": using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>()) ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var p); return (hr, p); }, p => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IDHCPServer>(p), s => HResult.ThrowIfFailed(s.Restart(), "IDHCPServer.Restart")); break;
            default: throw new NotSupportedException($"No DHCP-server adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private void ExecuteDhcpServerPointer(string networkName, Func<IntPtr, (int Result, IntPtr Pointer)> find, Action<IntPtr> action)
    {
        using var name = BStrHandle.Allocate(networkName);
        var (result, pointer) = find(name.DangerousGetHandle());
        HResult.ThrowIfFailed(result, "IVirtualBox.FindDHCPServerByNetworkName");
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no DHCP server for network '{networkName}'.");
        try { action(pointer); }
        finally { Marshal.Release(pointer); }
    }

    /// <summary>Enables or disables a registered DHCP server.</summary>
    public void SetDhcpServerEnabled(string networkName, bool enabled)
    {
        ValidateDhcpNetworkName(networkName);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IDHCPServer>(pointer),
                        server => HResult.ThrowIfFailed(server.Enabled(enabled ? 1 : 0), "IDHCPServer.Enabled"));
                break;
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IDHCPServer>(pointer),
                        server => HResult.ThrowIfFailed(server.Enabled(enabled ? 1 : 0), "IDHCPServer.Enabled"));
                break;
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IDHCPServer>(pointer),
                        server => HResult.ThrowIfFailed(server.Enabled(enabled ? 1 : 0), "IDHCPServer.Enabled"));
                break;
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IDHCPServer>(pointer),
                        server => HResult.ThrowIfFailed(server.Enabled(enabled ? 1 : 0), "IDHCPServer.Enabled"));
                break;
            default:
                throw new NotSupportedException($"No DHCP-server adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Updates the IPv4 address, mask and lease range of a registered DHCP server.</summary>
    public void SetDhcpServerConfiguration(string networkName, string ipAddress, string networkMask, string lowerIP, string upperIP)
    {
        ValidateDhcpNetworkName(networkName);
        if (string.IsNullOrWhiteSpace(ipAddress)) throw new ArgumentException("A DHCP server IPv4 address is required.", nameof(ipAddress));
        if (string.IsNullOrWhiteSpace(networkMask)) throw new ArgumentException("A DHCP network mask is required.", nameof(networkMask));
        if (string.IsNullOrWhiteSpace(lowerIP)) throw new ArgumentException("A lower DHCP lease address is required.", nameof(lowerIP));
        if (string.IsNullOrWhiteSpace(upperIP)) throw new ArgumentException("An upper DHCP lease address is required.", nameof(upperIP));

        void Apply<TServer>(TServer server, Func<TServer, IntPtr, IntPtr, IntPtr, IntPtr, int> setConfiguration) where TServer : class
        {
            using var address = BStrHandle.Allocate(ipAddress);
            using var mask = BStrHandle.Allocate(networkMask);
            using var lower = BStrHandle.Allocate(lowerIP);
            using var upper = BStrHandle.Allocate(upperIP);
            HResult.ThrowIfFailed(setConfiguration(server, address.DangerousGetHandle(), mask.DangerousGetHandle(), lower.DangerousGetHandle(), upper.DangerousGetHandle()), "IDHCPServer.SetConfiguration");
        }

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var root = GetRootInterface<VirtualBox.Interop.V6_1_4.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IDHCPServer>(pointer),
                        server => Apply(server, (s, a, m, l, u) => s.SetConfiguration(a, m, l, u)));
                break;
            case "VirtualBox.Interop.V7_0_6":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_0_6.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IDHCPServer>(pointer),
                        server => Apply(server, (s, a, m, l, u) => s.SetConfiguration(a, m, l, u)));
                break;
            case "VirtualBox.Interop.V7_1_8":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_1_8.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IDHCPServer>(pointer),
                        server => Apply(server, (s, a, m, l, u) => s.SetConfiguration(a, m, l, u)));
                break;
            case "VirtualBox.Interop.V7_2_24":
                using (var root = GetRootInterface<VirtualBox.Interop.V7_2_24.IVirtualBox>())
                    ExecuteDhcpServer(networkName, name => { var hr = root.Value.FindDHCPServerByNetworkName(name, out var pointer); return (hr, pointer); },
                        pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IDHCPServer>(pointer),
                        server => Apply(server, (s, a, m, l, u) => s.SetConfiguration(a, m, l, u)));
                break;
            default:
                throw new NotSupportedException($"No DHCP-server adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    private static void ValidateDhcpNetworkName(string networkName)
    {
        if (string.IsNullOrWhiteSpace(networkName)) throw new ArgumentException("A DHCP network name is required.", nameof(networkName));
    }

    private static void ExecuteDhcpServer<TServer>(string networkName, Func<IntPtr, (int Result, IntPtr Pointer)> find,
        Func<IntPtr, TServer> marshal, Action<TServer> action) where TServer : class
    {
        using var name = BStrHandle.Allocate(networkName);
        var (result, pointer) = find(name.DangerousGetHandle());
        HResult.ThrowIfFailed(result, "IVirtualBox.FindDHCPServerByNetworkName");
        if (pointer == IntPtr.Zero) throw new InvalidOperationException($"VirtualBox returned no DHCP server for network '{networkName}'.");
        var server = marshal(pointer);
        try { action(server); }
        finally { ComObjectMarshaller.Release(server); }
    }
    public IReadOnlyList<VirtualBoxHostUsbDevice> GetHostUsbDevices() => Adapter.GetHostUsbDevices();
    public IReadOnlyList<VirtualBoxUsbDeviceFilter> GetHostUsbDeviceFilters() => Adapter.GetHostUsbDeviceFilters();

    /// <summary>Creates and inserts a host USB-device filter at the specified zero-based position.</summary>
    /// <remarks>The filter is owned by the VirtualBox host after insertion. Use <see cref="RemoveHostUsbDeviceFilter"/> to remove it.</remarks>
    public void AddHostUsbDeviceFilter(VirtualBoxUsbDeviceFilterOptions options, uint position)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        options.Validate();

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>();
                AddHostUsbDeviceFilterCore(host.Value, options, position,
                    (value, name) => { var hr = value.CreateUSBDeviceFilter(name, out var pointer); return (hr, pointer); },
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter>(pointer),
                    (filter, value) => filter.VendorId(value), (filter, value) => filter.ProductId(value),
                    (filter, value) => filter.Revision(value), (filter, value) => filter.Manufacturer(value),
                    (filter, value) => filter.Product(value), (filter, value) => filter.SerialNumber(value),
                    (filter, value) => filter.Port(value), (filter, value) => filter.Remote(value),
                    (filter, value) => filter.Active(value), (filter, value) => filter.Action((VirtualBox.Interop.V6_1_4.USBDeviceFilterAction)value), (filter, value) => filter.MaskedInterfaces(value),
                    (value, index, pointer) => value.InsertUSBDeviceFilter(index, pointer));
                break;
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>();
                AddHostUsbDeviceFilterCore(host.Value, options, position,
                    (value, name) => { var hr = value.CreateUSBDeviceFilter(name, out var pointer); return (hr, pointer); },
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter>(pointer),
                    (filter, value) => filter.VendorId(value), (filter, value) => filter.ProductId(value),
                    (filter, value) => filter.Revision(value), (filter, value) => filter.Manufacturer(value),
                    (filter, value) => filter.Product(value), (filter, value) => filter.SerialNumber(value),
                    (filter, value) => filter.Port(value), (filter, value) => filter.Remote(value),
                    (filter, value) => filter.Active(value), (filter, value) => filter.Action((VirtualBox.Interop.V7_0_6.USBDeviceFilterAction)value), (filter, value) => filter.MaskedInterfaces(value),
                    (value, index, pointer) => value.InsertUSBDeviceFilter(index, pointer));
                break;
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>();
                AddHostUsbDeviceFilterCore(host.Value, options, position,
                    (value, name) => { var hr = value.CreateUSBDeviceFilter(name, out var pointer); return (hr, pointer); },
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter>(pointer),
                    (filter, value) => filter.VendorId(value), (filter, value) => filter.ProductId(value),
                    (filter, value) => filter.Revision(value), (filter, value) => filter.Manufacturer(value),
                    (filter, value) => filter.Product(value), (filter, value) => filter.SerialNumber(value),
                    (filter, value) => filter.Port(value), (filter, value) => filter.Remote(value),
                    (filter, value) => filter.Active(value), (filter, value) => filter.Action((VirtualBox.Interop.V7_1_8.USBDeviceFilterAction)value), (filter, value) => filter.MaskedInterfaces(value),
                    (value, index, pointer) => value.InsertUSBDeviceFilter(index, pointer));
                break;
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>();
                AddHostUsbDeviceFilterCore(host.Value, options, position,
                    (value, name) => { var hr = value.CreateUSBDeviceFilter(name, out var pointer); return (hr, pointer); },
                    pointer => ComObjectMarshaller.FromIUnknown<VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter>(pointer),
                    (filter, value) => filter.VendorId(value), (filter, value) => filter.ProductId(value),
                    (filter, value) => filter.Revision(value), (filter, value) => filter.Manufacturer(value),
                    (filter, value) => filter.Product(value), (filter, value) => filter.SerialNumber(value),
                    (filter, value) => filter.Port(value), (filter, value) => filter.Remote(value),
                    (filter, value) => filter.Active(value), (filter, value) => filter.Action((VirtualBox.Interop.V7_2_24.USBDeviceFilterAction)value), (filter, value) => filter.MaskedInterfaces(value),
                    (value, index, pointer) => value.InsertUSBDeviceFilter(index, pointer));
                break;
            }
            default:
                throw new NotSupportedException($"No host USB-filter adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Updates an existing host USB-device filter at the specified zero-based position.</summary>
    /// <remarks>Null optional match expressions leave their current values unchanged; empty strings clear a match expression.</remarks>
    public void UpdateHostUsbDeviceFilter(uint position, VirtualBoxUsbDeviceFilterOptions options)
    {
        if (options is null) throw new ArgumentNullException(nameof(options));
        options.Validate();

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>();
                UpdateHostUsbDeviceFilterCore(host.Value, position, options,
                    value => { var hr = value.USBDeviceFilters(out var pointer); return (hr, pointer); },
                    array => ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V6_1_4.IHostUSBDeviceFilter>(array),
                    (filter, value) => filter.Name(value), (filter, value) => filter.VendorId(value),
                    (filter, value) => filter.ProductId(value), (filter, value) => filter.Revision(value),
                    (filter, value) => filter.Manufacturer(value), (filter, value) => filter.Product(value),
                    (filter, value) => filter.SerialNumber(value), (filter, value) => filter.Port(value),
                    (filter, value) => filter.Remote(value), (filter, value) => filter.Active(value),
                    (filter, value) => filter.Action((VirtualBox.Interop.V6_1_4.USBDeviceFilterAction)value),
                    (filter, value) => filter.MaskedInterfaces(value));
                break;
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>();
                UpdateHostUsbDeviceFilterCore(host.Value, position, options,
                    value => { var hr = value.USBDeviceFilters(out var pointer); return (hr, pointer); },
                    array => ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V7_0_6.IHostUSBDeviceFilter>(array),
                    (filter, value) => filter.Name(value), (filter, value) => filter.VendorId(value),
                    (filter, value) => filter.ProductId(value), (filter, value) => filter.Revision(value),
                    (filter, value) => filter.Manufacturer(value), (filter, value) => filter.Product(value),
                    (filter, value) => filter.SerialNumber(value), (filter, value) => filter.Port(value),
                    (filter, value) => filter.Remote(value), (filter, value) => filter.Active(value),
                    (filter, value) => filter.Action((VirtualBox.Interop.V7_0_6.USBDeviceFilterAction)value),
                    (filter, value) => filter.MaskedInterfaces(value));
                break;
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>();
                UpdateHostUsbDeviceFilterCore(host.Value, position, options,
                    value => { var hr = value.USBDeviceFilters(out var pointer); return (hr, pointer); },
                    array => ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V7_1_8.IHostUSBDeviceFilter>(array),
                    (filter, value) => filter.Name(value), (filter, value) => filter.VendorId(value),
                    (filter, value) => filter.ProductId(value), (filter, value) => filter.Revision(value),
                    (filter, value) => filter.Manufacturer(value), (filter, value) => filter.Product(value),
                    (filter, value) => filter.SerialNumber(value), (filter, value) => filter.Port(value),
                    (filter, value) => filter.Remote(value), (filter, value) => filter.Active(value),
                    (filter, value) => filter.Action((VirtualBox.Interop.V7_1_8.USBDeviceFilterAction)value),
                    (filter, value) => filter.MaskedInterfaces(value));
                break;
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>();
                UpdateHostUsbDeviceFilterCore(host.Value, position, options,
                    value => { var hr = value.USBDeviceFilters(out var pointer); return (hr, pointer); },
                    array => ComSafeArrayMarshaller.ReadInterfaceArray<VirtualBox.Interop.V7_2_24.IHostUSBDeviceFilter>(array),
                    (filter, value) => filter.Name(value), (filter, value) => filter.VendorId(value),
                    (filter, value) => filter.ProductId(value), (filter, value) => filter.Revision(value),
                    (filter, value) => filter.Manufacturer(value), (filter, value) => filter.Product(value),
                    (filter, value) => filter.SerialNumber(value), (filter, value) => filter.Port(value),
                    (filter, value) => filter.Remote(value), (filter, value) => filter.Active(value),
                    (filter, value) => filter.Action((VirtualBox.Interop.V7_2_24.USBDeviceFilterAction)value),
                    (filter, value) => filter.MaskedInterfaces(value));
                break;
            }
            default:
                throw new NotSupportedException($"No host USB-filter adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Removes the host USB-device filter at the specified zero-based position.</summary>
    public void RemoveHostUsbDeviceFilter(uint position)
    {
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
                using (var host = GetHostInterface<VirtualBox.Interop.V6_1_4.IHost>())
                    HResult.ThrowIfFailed(host.Value.RemoveUSBDeviceFilter(position), "IHost.RemoveUSBDeviceFilter (6.1)");
                break;
            case "VirtualBox.Interop.V7_0_6":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_0_6.IHost>())
                    HResult.ThrowIfFailed(host.Value.RemoveUSBDeviceFilter(position), "IHost.RemoveUSBDeviceFilter (7.0)");
                break;
            case "VirtualBox.Interop.V7_1_8":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_1_8.IHost>())
                    HResult.ThrowIfFailed(host.Value.RemoveUSBDeviceFilter(position), "IHost.RemoveUSBDeviceFilter (7.1)");
                break;
            case "VirtualBox.Interop.V7_2_24":
                using (var host = GetHostInterface<VirtualBox.Interop.V7_2_24.IHost>())
                    HResult.ThrowIfFailed(host.Value.RemoveUSBDeviceFilter(position), "IHost.RemoveUSBDeviceFilter (7.2)");
                break;
            default:
                throw new NotSupportedException($"No host USB-filter adapter is registered for '{_profile.InteropNamespace}'.");
        }
    }

    /// <summary>Gets system properties as the 7.2 interface. Use GetSystemPropertiesObject for other releases.</summary>
    public ComObjectLease<ISystemProperties> GetSystemProperties()
    {
        var adapter = Adapter;
        if (!string.Equals(_profile.InteropNamespace, "VirtualBox.Interop.V7_2_24", StringComparison.Ordinal))
            throw new NotSupportedException("GetSystemProperties exposes only the VirtualBox 7.2 interface. Use GetSystemPropertiesInterface<TInterface> for other release families.");
        var value = adapter.GetSystemPropertiesObject();
        if (value is ISystemProperties properties)
            return new ComObjectLease<ISystemProperties>(properties);

        ComObjectMarshaller.Release(value);
        throw new NotSupportedException("The typed GetSystemProperties method exposes only the VirtualBox 7.2 interface. Use GetSystemPropertiesObject for other release families.");
    }

    public ComObjectLease<object> GetSystemPropertiesObject() =>
        new ComObjectLease<object>(Adapter.GetSystemPropertiesObject());

    /// <summary>Queries the system-properties COM object for a generated interface from the selected VirtualBox release.</summary>
    /// <typeparam name="TInterface">A generated COM interface with an explicit Guid attribute.</typeparam>
    /// <remarks>The returned interface lease owns an independent COM reference and must be disposed.</remarks>
    public ComObjectLease<TInterface> GetSystemPropertiesInterface<TInterface>() where TInterface : class
    {
        lock (_lifetimeSync)
        {
            var adapter = _adapter ?? throw new ObjectDisposedException(nameof(VirtualBoxConnection));
            if (!string.Equals(typeof(TInterface).Namespace, _profile.InteropNamespace, StringComparison.Ordinal))
                throw new ArgumentException("Use an interface from the same VirtualBox release namespace as this connection.", nameof(TInterface));
            using var properties = new ComObjectLease<object>(adapter.GetSystemPropertiesObject());
            return properties.QueryInterface<TInterface>();
        }
    }

    /// <summary>Gets the maximum number of network adapters supported by a chipset.</summary>
    public uint GetMaxNetworkAdapters(VirtualBoxChipsetType chipset)
    {
        ValidateChipsetType(chipset);
        EnsureChipsetSupported(chipset);

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxNetworkAdapters((VirtualBox.Interop.V6_1_4.ChipsetType)(int)chipset, out var value);
                    return (result, value);
                }, "ISystemProperties.GetMaxNetworkAdapters");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxNetworkAdapters((VirtualBox.Interop.V7_0_6.ChipsetType)(int)chipset, out var value);
                    return (result, value);
                }, "ISystemProperties.GetMaxNetworkAdapters");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties, VirtualBox.Interop.V7_1_8.IPlatformProperties>(
                    item => { var result = item.Platform(out var pointer); return (result, pointer); },
                    "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxNetworkAdapters((VirtualBox.Interop.V7_1_8.ChipsetType)(int)chipset, out var value);
                    return (result, value);
                }, "IPlatformProperties.GetMaxNetworkAdapters");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties, VirtualBox.Interop.V7_2_24.IPlatformProperties>(
                    item => { var result = item.Platform(out var pointer); return (result, pointer); },
                    "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxNetworkAdapters((VirtualBox.Interop.V7_2_24.ChipsetType)(int)chipset, out var value);
                    return (result, value);
                }, "IPlatformProperties.GetMaxNetworkAdapters");
            }
            default:
                throw new NotSupportedException($"Network adapter capability queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the maximum number of network adapters of a given attachment type supported by a chipset.</summary>
    public uint GetMaxNetworkAdaptersOfType(VirtualBoxChipsetType chipset, VirtualBoxNetworkAttachmentType attachmentType)
    {
        ValidateChipsetType(chipset);
        ValidateNetworkAttachmentType(attachmentType);
        EnsureChipsetSupported(chipset);
        if (string.Equals(_profile.InteropNamespace, "VirtualBox.Interop.V6_1_4", StringComparison.Ordinal) &&
            attachmentType == VirtualBoxNetworkAttachmentType.HostOnlyNetwork)
            throw new NotSupportedException("The HostOnlyNetwork attachment type is not defined by the VirtualBox 6.1.4 contract.");

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxNetworkAdaptersOfType((VirtualBox.Interop.V6_1_4.ChipsetType)(int)chipset, (VirtualBox.Interop.V6_1_4.NetworkAttachmentType)(int)attachmentType, out var value);
                    return (result, value);
                }, "ISystemProperties.GetMaxNetworkAdaptersOfType");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxNetworkAdaptersOfType((VirtualBox.Interop.V7_0_6.ChipsetType)(int)chipset, (VirtualBox.Interop.V7_0_6.NetworkAttachmentType)(int)attachmentType, out var value);
                    return (result, value);
                }, "ISystemProperties.GetMaxNetworkAdaptersOfType");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties, VirtualBox.Interop.V7_1_8.IPlatformProperties>(
                    item => { var result = item.Platform(out var pointer); return (result, pointer); },
                    "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxNetworkAdaptersOfType((VirtualBox.Interop.V7_1_8.ChipsetType)(int)chipset, (VirtualBox.Interop.V7_1_8.NetworkAttachmentType)(int)attachmentType, out var value);
                    return (result, value);
                }, "IPlatformProperties.GetMaxNetworkAdaptersOfType");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties, VirtualBox.Interop.V7_2_24.IPlatformProperties>(
                    item => { var result = item.Platform(out var pointer); return (result, pointer); },
                    "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxNetworkAdaptersOfType((VirtualBox.Interop.V7_2_24.ChipsetType)(int)chipset, (VirtualBox.Interop.V7_2_24.NetworkAttachmentType)(int)attachmentType, out var value);
                    return (result, value);
                }, "IPlatformProperties.GetMaxNetworkAdaptersOfType");
            }
            default:
                throw new NotSupportedException($"Network adapter capability queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the maximum number of USB controllers of a given type supported by a chipset.</summary>
    public uint GetMaxInstancesOfUsbControllerType(VirtualBoxChipsetType chipset, VirtualBoxUsbControllerType controllerType)
    {
        ValidateChipsetType(chipset);
        if (!Enum.IsDefined(typeof(VirtualBoxUsbControllerType), controllerType))
            throw new ArgumentOutOfRangeException(nameof(controllerType));
        EnsureChipsetSupported(chipset);

        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxInstancesOfUSBControllerType((VirtualBox.Interop.V6_1_4.ChipsetType)(int)chipset, (VirtualBox.Interop.V6_1_4.USBControllerType)(int)controllerType, out var value);
                    return (result, value);
                }, "ISystemProperties.GetMaxInstancesOfUSBControllerType");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxInstancesOfUSBControllerType((VirtualBox.Interop.V7_0_6.ChipsetType)(int)chipset, (VirtualBox.Interop.V7_0_6.USBControllerType)(int)controllerType, out var value);
                    return (result, value);
                }, "ISystemProperties.GetMaxInstancesOfUSBControllerType");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties, VirtualBox.Interop.V7_1_8.IPlatformProperties>(
                    item => { var result = item.Platform(out var pointer); return (result, pointer); },
                    "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxInstancesOfUSBControllerType((VirtualBox.Interop.V7_1_8.ChipsetType)(int)chipset, (VirtualBox.Interop.V7_1_8.USBControllerType)(int)controllerType, out var value);
                    return (result, value);
                }, "IPlatformProperties.GetMaxInstancesOfUSBControllerType");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties, VirtualBox.Interop.V7_2_24.IPlatformProperties>(
                    item => { var result = item.Platform(out var pointer); return (result, pointer); },
                    "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item =>
                {
                    var result = item.GetMaxInstancesOfUSBControllerType((VirtualBox.Interop.V7_2_24.ChipsetType)(int)chipset, (VirtualBox.Interop.V7_2_24.USBControllerType)(int)controllerType, out var value);
                    return (result, value);
                }, "IPlatformProperties.GetMaxInstancesOfUSBControllerType");
            }
            default:
                throw new NotSupportedException($"USB controller capability queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the maximum number of devices supported per port on a storage bus.</summary>
    public uint GetMaxDevicesPerPortForStorageBus(VirtualBoxStorageBus bus)
    {
        ValidateStorageBus(bus);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxDevicesPerPortForStorageBus((VirtualBox.Interop.V6_1_4.StorageBus)(int)bus, out var value); return (result, value); }, "ISystemProperties.GetMaxDevicesPerPortForStorageBus");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxDevicesPerPortForStorageBus((VirtualBox.Interop.V7_0_6.StorageBus)(int)bus, out var value); return (result, value); }, "ISystemProperties.GetMaxDevicesPerPortForStorageBus");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties, VirtualBox.Interop.V7_1_8.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxDevicesPerPortForStorageBus((VirtualBox.Interop.V7_1_8.StorageBus)(int)bus, out var value); return (result, value); }, "IPlatformProperties.GetMaxDevicesPerPortForStorageBus");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties, VirtualBox.Interop.V7_2_24.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxDevicesPerPortForStorageBus((VirtualBox.Interop.V7_2_24.StorageBus)(int)bus, out var value); return (result, value); }, "IPlatformProperties.GetMaxDevicesPerPortForStorageBus");
            }
            default: throw new NotSupportedException($"Storage bus capability queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the minimum port count supported by a storage bus.</summary>
    public uint GetMinPortCountForStorageBus(VirtualBoxStorageBus bus)
    {
        ValidateStorageBus(bus);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                return InvokeUInt32(properties.Value, item => { var result = item.GetMinPortCountForStorageBus((VirtualBox.Interop.V6_1_4.StorageBus)(int)bus, out var value); return (result, value); }, "ISystemProperties.GetMinPortCountForStorageBus");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                return InvokeUInt32(properties.Value, item => { var result = item.GetMinPortCountForStorageBus((VirtualBox.Interop.V7_0_6.StorageBus)(int)bus, out var value); return (result, value); }, "ISystemProperties.GetMinPortCountForStorageBus");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties, VirtualBox.Interop.V7_1_8.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item => { var result = item.GetMinPortCountForStorageBus((VirtualBox.Interop.V7_1_8.StorageBus)(int)bus, out var value); return (result, value); }, "IPlatformProperties.GetMinPortCountForStorageBus");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties, VirtualBox.Interop.V7_2_24.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item => { var result = item.GetMinPortCountForStorageBus((VirtualBox.Interop.V7_2_24.StorageBus)(int)bus, out var value); return (result, value); }, "IPlatformProperties.GetMinPortCountForStorageBus");
            }
            default: throw new NotSupportedException($"Storage bus capability queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the maximum port count supported by a storage bus.</summary>
    public uint GetMaxPortCountForStorageBus(VirtualBoxStorageBus bus)
    {
        ValidateStorageBus(bus);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxPortCountForStorageBus((VirtualBox.Interop.V6_1_4.StorageBus)(int)bus, out var value); return (result, value); }, "ISystemProperties.GetMaxPortCountForStorageBus");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxPortCountForStorageBus((VirtualBox.Interop.V7_0_6.StorageBus)(int)bus, out var value); return (result, value); }, "ISystemProperties.GetMaxPortCountForStorageBus");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties, VirtualBox.Interop.V7_1_8.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxPortCountForStorageBus((VirtualBox.Interop.V7_1_8.StorageBus)(int)bus, out var value); return (result, value); }, "IPlatformProperties.GetMaxPortCountForStorageBus");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties, VirtualBox.Interop.V7_2_24.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxPortCountForStorageBus((VirtualBox.Interop.V7_2_24.StorageBus)(int)bus, out var value); return (result, value); }, "IPlatformProperties.GetMaxPortCountForStorageBus");
            }
            default: throw new NotSupportedException($"Storage bus capability queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the maximum number of instances of a storage bus supported by a chipset.</summary>
    public uint GetMaxInstancesOfStorageBus(VirtualBoxChipsetType chipset, VirtualBoxStorageBus bus)
    {
        ValidateChipsetType(chipset);
        ValidateStorageBus(bus);
        EnsureChipsetSupported(chipset);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxInstancesOfStorageBus((VirtualBox.Interop.V6_1_4.ChipsetType)(int)chipset, (VirtualBox.Interop.V6_1_4.StorageBus)(int)bus, out var value); return (result, value); }, "ISystemProperties.GetMaxInstancesOfStorageBus");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxInstancesOfStorageBus((VirtualBox.Interop.V7_0_6.ChipsetType)(int)chipset, (VirtualBox.Interop.V7_0_6.StorageBus)(int)bus, out var value); return (result, value); }, "ISystemProperties.GetMaxInstancesOfStorageBus");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties, VirtualBox.Interop.V7_1_8.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxInstancesOfStorageBus((VirtualBox.Interop.V7_1_8.ChipsetType)(int)chipset, (VirtualBox.Interop.V7_1_8.StorageBus)(int)bus, out var value); return (result, value); }, "IPlatformProperties.GetMaxInstancesOfStorageBus");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties, VirtualBox.Interop.V7_2_24.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeUInt32(properties.Value, item => { var result = item.GetMaxInstancesOfStorageBus((VirtualBox.Interop.V7_2_24.ChipsetType)(int)chipset, (VirtualBox.Interop.V7_2_24.StorageBus)(int)bus, out var value); return (result, value); }, "IPlatformProperties.GetMaxInstancesOfStorageBus");
            }
            default: throw new NotSupportedException($"Storage bus capability queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the device types supported by a storage bus.</summary>
    public IReadOnlyList<VirtualBoxDeviceType> GetDeviceTypesForStorageBus(VirtualBoxStorageBus bus)
    {
        ValidateStorageBus(bus);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                var result = properties.Value.GetDeviceTypesForStorageBus((VirtualBox.Interop.V6_1_4.StorageBus)(int)bus, out var pointer);
                return ReadOwnedEnumArray<VirtualBoxDeviceType>(result, pointer, "ISystemProperties.GetDeviceTypesForStorageBus");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                var result = properties.Value.GetDeviceTypesForStorageBus((VirtualBox.Interop.V7_0_6.StorageBus)(int)bus, out var pointer);
                return ReadOwnedEnumArray<VirtualBoxDeviceType>(result, pointer, "ISystemProperties.GetDeviceTypesForStorageBus");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties, VirtualBox.Interop.V7_1_8.IPlatformProperties>(item => { var result = item.Platform(out var platformPointer); return (result, platformPointer); }, "ISystemProperties.Platform");
                var result = properties.Value.GetDeviceTypesForStorageBus((VirtualBox.Interop.V7_1_8.StorageBus)(int)bus, out var pointer);
                return ReadOwnedEnumArray<VirtualBoxDeviceType>(result, pointer, "IPlatformProperties.GetDeviceTypesForStorageBus");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties, VirtualBox.Interop.V7_2_24.IPlatformProperties>(item => { var result = item.Platform(out var platformPointer); return (result, platformPointer); }, "ISystemProperties.Platform");
                var result = properties.Value.GetDeviceTypesForStorageBus((VirtualBox.Interop.V7_2_24.StorageBus)(int)bus, out var pointer);
                return ReadOwnedEnumArray<VirtualBoxDeviceType>(result, pointer, "IPlatformProperties.GetDeviceTypesForStorageBus");
            }
            default: throw new NotSupportedException($"Storage bus capability queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the storage bus associated with a storage controller type (VirtualBox 6.1 and 7.0).</summary>
    public VirtualBoxStorageBus GetStorageBusForStorageControllerType(VirtualBoxStorageControllerType controllerType)
    {
        ValidateStorageControllerType(controllerType);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                var value = InvokeInt32(properties.Value, item => { var result = item.GetStorageBusForStorageControllerType((VirtualBox.Interop.V6_1_4.StorageControllerType)(int)controllerType, out var bus); return (result, (int)bus); }, "ISystemProperties.GetStorageBusForStorageControllerType");
                return (VirtualBoxStorageBus)value;
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                var value = InvokeInt32(properties.Value, item => { var result = item.GetStorageBusForStorageControllerType((VirtualBox.Interop.V7_0_6.StorageControllerType)(int)controllerType, out var bus); return (result, (int)bus); }, "ISystemProperties.GetStorageBusForStorageControllerType");
                return (VirtualBoxStorageBus)value;
            }
            case "VirtualBox.Interop.V7_1_8":
            case "VirtualBox.Interop.V7_2_24":
                throw new NotSupportedException("GetStorageBusForStorageControllerType is not present in the VirtualBox 7.1/7.2 Main API contracts.");
            default: throw new NotSupportedException($"Storage controller-to-bus mapping is not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the storage controller types supported by a bus (VirtualBox 6.1 and 7.0).</summary>
    public IReadOnlyList<VirtualBoxStorageControllerType> GetStorageControllerTypesForStorageBus(VirtualBoxStorageBus bus)
    {
        ValidateStorageBus(bus);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                var result = properties.Value.GetStorageControllerTypesForStorageBus((VirtualBox.Interop.V6_1_4.StorageBus)(int)bus, out var pointer);
                return ReadOwnedEnumArray<VirtualBoxStorageControllerType>(result, pointer, "ISystemProperties.GetStorageControllerTypesForStorageBus");
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                var result = properties.Value.GetStorageControllerTypesForStorageBus((VirtualBox.Interop.V7_0_6.StorageBus)(int)bus, out var pointer);
                return ReadOwnedEnumArray<VirtualBoxStorageControllerType>(result, pointer, "ISystemProperties.GetStorageControllerTypesForStorageBus");
            }
            case "VirtualBox.Interop.V7_1_8":
            case "VirtualBox.Interop.V7_2_24":
                throw new NotSupportedException("GetStorageControllerTypesForStorageBus is not present in the VirtualBox 7.1/7.2 Main API contracts.");
            default: throw new NotSupportedException($"Storage controller type enumeration is not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the default I/O cache setting for a storage controller type.</summary>
    public bool GetDefaultIoCacheSettingForStorageController(VirtualBoxStorageControllerType controllerType)
    {
        ValidateStorageControllerType(controllerType);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                return InvokeInt32(properties.Value, item => { var result = item.GetDefaultIoCacheSettingForStorageController((VirtualBox.Interop.V6_1_4.StorageControllerType)(int)controllerType, out var enabled); return (result, enabled); }, "ISystemProperties.GetDefaultIoCacheSettingForStorageController") != 0;
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                return InvokeInt32(properties.Value, item => { var result = item.GetDefaultIoCacheSettingForStorageController((VirtualBox.Interop.V7_0_6.StorageControllerType)(int)controllerType, out var enabled); return (result, enabled); }, "ISystemProperties.GetDefaultIoCacheSettingForStorageController") != 0;
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties>();
                return InvokeInt32(properties.Value, item => { var result = item.GetDefaultIoCacheSettingForStorageController((VirtualBox.Interop.V7_1_8.StorageControllerType)(int)controllerType, out var enabled); return (result, enabled); }, "ISystemProperties.GetDefaultIoCacheSettingForStorageController") != 0;
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties>();
                return InvokeInt32(properties.Value, item => { var result = item.GetDefaultIoCacheSettingForStorageController((VirtualBox.Interop.V7_2_24.StorageControllerType)(int)controllerType, out var enabled); return (result, enabled); }, "ISystemProperties.GetDefaultIoCacheSettingForStorageController") != 0;
            }
            default: throw new NotSupportedException($"Default storage I/O cache queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets whether a storage controller type supports hotplug.</summary>
    public bool GetStorageControllerHotplugCapable(VirtualBoxStorageControllerType controllerType)
    {
        ValidateStorageControllerType(controllerType);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V6_1_4":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V6_1_4.ISystemProperties>();
                return InvokeInt32(properties.Value, item => { var result = item.GetStorageControllerHotplugCapable((VirtualBox.Interop.V6_1_4.StorageControllerType)(int)controllerType, out var capable); return (result, capable); }, "ISystemProperties.GetStorageControllerHotplugCapable") != 0;
            }
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                return InvokeInt32(properties.Value, item => { var result = item.GetStorageControllerHotplugCapable((VirtualBox.Interop.V7_0_6.StorageControllerType)(int)controllerType, out var capable); return (result, capable); }, "ISystemProperties.GetStorageControllerHotplugCapable") != 0;
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties, VirtualBox.Interop.V7_1_8.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeInt32(properties.Value, item => { var result = item.GetStorageControllerHotplugCapable((VirtualBox.Interop.V7_1_8.StorageControllerType)(int)controllerType, out var capable); return (result, capable); }, "IPlatformProperties.GetStorageControllerHotplugCapable") != 0;
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetPlatformPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties, VirtualBox.Interop.V7_2_24.IPlatformProperties>(item => { var result = item.Platform(out var pointer); return (result, pointer); }, "ISystemProperties.Platform");
                return InvokeInt32(properties.Value, item => { var result = item.GetStorageControllerHotplugCapable((VirtualBox.Interop.V7_2_24.StorageControllerType)(int)controllerType, out var capable); return (result, capable); }, "IPlatformProperties.GetStorageControllerHotplugCapable") != 0;
            }
            default: throw new NotSupportedException($"Storage controller hotplug queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets CPU profiles for an architecture, using simple '*' and '?' wildcard matching on profile names.</summary>
    /// <param name="architecture">The CPU architecture to query.</param>
    /// <param name="namePattern">A simple wildcard name pattern; defaults to all profiles.</param>
    public IReadOnlyList<VirtualBoxCpuProfile> GetCpuProfiles(VirtualBoxCpuArchitecture architecture, string namePattern = "*")
    {
        ValidateCpuArchitecture(architecture);
        if (namePattern is null)
            throw new ArgumentNullException(nameof(namePattern));
        if (_profile.InteropNamespace == "VirtualBox.Interop.V6_1_4")
            throw new NotSupportedException("CPU profile queries are not available in the VirtualBox 6.1.4 Main API contract.");
        if (_profile.InteropNamespace == "VirtualBox.Interop.V7_0_6" &&
            (architecture == VirtualBoxCpuArchitecture.ARMv8_32 || architecture == VirtualBoxCpuArchitecture.ARMv8_64))
            throw new NotSupportedException("ARM CPU architectures are not defined by the VirtualBox 7.0.6 CPU profile contract.");

        using var pattern = BStrHandle.Allocate(namePattern);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V7_0_6":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_0_6.ISystemProperties>();
                var result = properties.Value.GetCPUProfiles((VirtualBox.Interop.V7_0_6.CPUArchitecture)(int)architecture, pattern.DangerousGetHandle(), out var pointer);
                return ReadCpuProfiles<VirtualBox.Interop.V7_0_6.ICPUProfile>(result, pointer, ReadCpuProfile, "ISystemProperties.GetCPUProfiles");
            }
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties>();
                var result = properties.Value.GetCPUProfiles((VirtualBox.Interop.V7_1_8.CPUArchitecture)(int)architecture, pattern.DangerousGetHandle(), out var pointer);
                return ReadCpuProfiles<VirtualBox.Interop.V7_1_8.ICPUProfile>(result, pointer, ReadCpuProfile, "ISystemProperties.GetCPUProfiles");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties>();
                var result = properties.Value.GetCPUProfiles((VirtualBox.Interop.V7_2_24.CPUArchitecture)(int)architecture, pattern.DangerousGetHandle(), out var pointer);
                return ReadCpuProfiles<VirtualBox.Interop.V7_2_24.ICPUProfile>(result, pointer, ReadCpuProfile, "ISystemProperties.GetCPUProfiles");
            }
            default:
                throw new NotSupportedException($"CPU profile queries are not supported by {_profile.InteropNamespace}.");
        }
    }

    /// <summary>Gets the valid execution engines for a VM CPU architecture (VirtualBox 7.1 and later).</summary>
    public IReadOnlyList<VirtualBoxVmExecutionEngine> GetExecutionEnginesForVmCpuArchitecture(VirtualBoxCpuArchitecture architecture)
    {
        ValidateCpuArchitecture(architecture);
        switch (_profile.InteropNamespace)
        {
            case "VirtualBox.Interop.V7_1_8":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_1_8.ISystemProperties>();
                var result = properties.Value.GetExecutionEnginesForVmCpuArchitecture((VirtualBox.Interop.V7_1_8.CPUArchitecture)(int)architecture, out var pointer);
                return ReadOwnedEnumArray<VirtualBoxVmExecutionEngine>(result, pointer, "ISystemProperties.GetExecutionEnginesForVmCpuArchitecture");
            }
            case "VirtualBox.Interop.V7_2_24":
            {
                using var properties = GetSystemPropertiesInterface<VirtualBox.Interop.V7_2_24.ISystemProperties>();
                var result = properties.Value.GetExecutionEnginesForVmCpuArchitecture((VirtualBox.Interop.V7_2_24.CPUArchitecture)(int)architecture, out var pointer);
                return ReadOwnedEnumArray<VirtualBoxVmExecutionEngine>(result, pointer, "ISystemProperties.GetExecutionEnginesForVmCpuArchitecture");
            }
            default:
                throw new NotSupportedException("Execution-engine enumeration by VM CPU architecture is available from VirtualBox 7.1.8.");
        }
    }

    /// <summary>Gets a release-neutral snapshot of guest limits and VirtualBox defaults.</summary>
    public VirtualBoxSystemProperties GetSystemPropertiesInfo() => Adapter.GetSystemProperties();

    public void Dispose()
    {
        IVirtualBoxRuntimeAdapter? adapter;
        lock (_lifetimeSync)
        {
            adapter = _adapter;
            _adapter = null;
        }

        adapter?.Dispose();
    }

    private ComObjectLease<TPlatform> GetPlatformPropertiesInterface<TSystem, TPlatform>(
        Func<TSystem, (int ResultCode, IntPtr Pointer)> getPlatform,
        string operation)
        where TSystem : class
        where TPlatform : class
    {
        using var systemProperties = GetSystemPropertiesInterface<TSystem>();
        var result = getPlatform(systemProperties.Value);
        if (result.ResultCode < 0)
        {
            if (result.Pointer != IntPtr.Zero)
                ComObjectLease<TPlatform>.FromOwnedIUnknown(result.Pointer).Dispose();
            HResult.ThrowIfFailed(result.ResultCode, operation);
        }

        if (result.Pointer == IntPtr.Zero)
            throw new InvalidOperationException($"{operation} succeeded without returning a platform-properties interface.");

        return ComObjectLease<TPlatform>.FromOwnedIUnknown(result.Pointer);
    }

    private static int InvokeInt32<TInterface>(
        TInterface instance,
        Func<TInterface, (int ResultCode, int Value)> invoke,
        string operation)
    {
        var result = invoke(instance);
        HResult.ThrowIfFailed(result.ResultCode, operation);
        return result.Value;
    }

    private static IReadOnlyList<VirtualBoxCpuProfile> ReadCpuProfiles<TProfile>(
        int resultCode,
        IntPtr pointer,
        Func<TProfile, VirtualBoxCpuProfile> readProfile,
        string operation)
        where TProfile : class
    {
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(resultCode, operation);
        var profiles = ComSafeArrayMarshaller.ReadInterfaceArray<TProfile>(array);
        try
        {
            var snapshots = new List<VirtualBoxCpuProfile>(profiles.Count);
            foreach (var profile in profiles)
                snapshots.Add(readProfile(profile));
            return snapshots.AsReadOnly();
        }
        finally
        {
            foreach (var profile in profiles)
                ComObjectMarshaller.Release(profile);
        }
    }

    private static VirtualBoxCpuProfile ReadCpuProfile(VirtualBox.Interop.V7_0_6.ICPUProfile profile)
    {
        var name = ReadOwnedHostBstr(profile.Name(out var namePointer), namePointer, "ICPUProfile.Name");
        var fullName = ReadOwnedHostBstr(profile.FullName(out var fullNamePointer), fullNamePointer, "ICPUProfile.FullName");
        var result = profile.Architecture(out var architecture);
        HResult.ThrowIfFailed(result, "ICPUProfile.Architecture");
        return new VirtualBoxCpuProfile(name, fullName, (VirtualBoxCpuArchitecture)(int)architecture);
    }

    private static VirtualBoxCpuProfile ReadCpuProfile(VirtualBox.Interop.V7_1_8.ICPUProfile profile)
    {
        var name = ReadOwnedHostBstr(profile.Name(out var namePointer), namePointer, "ICPUProfile.Name");
        var fullName = ReadOwnedHostBstr(profile.FullName(out var fullNamePointer), fullNamePointer, "ICPUProfile.FullName");
        var result = profile.Architecture(out var architecture);
        HResult.ThrowIfFailed(result, "ICPUProfile.Architecture");
        return new VirtualBoxCpuProfile(name, fullName, (VirtualBoxCpuArchitecture)(int)architecture);
    }

    private static VirtualBoxCpuProfile ReadCpuProfile(VirtualBox.Interop.V7_2_24.ICPUProfile profile)
    {
        var name = ReadOwnedHostBstr(profile.Name(out var namePointer), namePointer, "ICPUProfile.Name");
        var fullName = ReadOwnedHostBstr(profile.FullName(out var fullNamePointer), fullNamePointer, "ICPUProfile.FullName");
        var result = profile.Architecture(out var architecture);
        HResult.ThrowIfFailed(result, "ICPUProfile.Architecture");
        return new VirtualBoxCpuProfile(name, fullName, (VirtualBoxCpuArchitecture)(int)architecture);
    }

    private static void ValidateCpuArchitecture(VirtualBoxCpuArchitecture architecture)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxCpuArchitecture), architecture))
            throw new ArgumentOutOfRangeException(nameof(architecture));
    }

    private static IReadOnlyList<TEnum> ReadOwnedEnumArray<TEnum>(int resultCode, IntPtr pointer, string operation)
        where TEnum : struct, Enum
    {
        using var array = ComSafeArrayHandle.FromOwned(pointer);
        HResult.ThrowIfFailed(resultCode, operation);
        var values = ComSafeArrayMarshaller.ReadInt32Array(array);
        var result = new List<TEnum>(values.Count);
        foreach (var value in values)
            result.Add((TEnum)Enum.ToObject(typeof(TEnum), value));
        return result.AsReadOnly();
    }

    private static void ValidateStorageBus(VirtualBoxStorageBus bus)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxStorageBus), bus))
            throw new ArgumentOutOfRangeException(nameof(bus));
    }

    private static void ValidateStorageControllerType(VirtualBoxStorageControllerType controllerType)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxStorageControllerType), controllerType))
            throw new ArgumentOutOfRangeException(nameof(controllerType));
    }

    private static uint InvokeUInt32<TInterface>(
        TInterface instance,
        Func<TInterface, (int ResultCode, uint Value)> invoke,
        string operation)
    {
        var result = invoke(instance);
        HResult.ThrowIfFailed(result.ResultCode, operation);
        return result.Value;
    }

    private void EnsureChipsetSupported(VirtualBoxChipsetType chipset)
    {
        if (chipset == VirtualBoxChipsetType.ARMv8Virtual &&
            (_profile.InteropNamespace == "VirtualBox.Interop.V6_1_4" || _profile.InteropNamespace == "VirtualBox.Interop.V7_0_6"))
            throw new NotSupportedException("The ARMv8Virtual chipset is available only in VirtualBox 7.1 and later.");
    }

    private static void ValidateChipsetType(VirtualBoxChipsetType chipset)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxChipsetType), chipset))
            throw new ArgumentOutOfRangeException(nameof(chipset));
    }

    private static void ValidateNetworkAttachmentType(VirtualBoxNetworkAttachmentType attachmentType)
    {
        if (!Enum.IsDefined(typeof(VirtualBoxNetworkAttachmentType), attachmentType))
            throw new ArgumentOutOfRangeException(nameof(attachmentType));
    }

    private static void AddHostUsbDeviceFilterCore<THost, TFilter>(
        THost host,
        VirtualBoxUsbDeviceFilterOptions options,
        uint position,
        Func<THost, IntPtr, (int Result, IntPtr Pointer)> create,
        Func<IntPtr, TFilter> wrap,
        Func<TFilter, IntPtr, int> setVendorId,
        Func<TFilter, IntPtr, int> setProductId,
        Func<TFilter, IntPtr, int> setRevision,
        Func<TFilter, IntPtr, int> setManufacturer,
        Func<TFilter, IntPtr, int> setProduct,
        Func<TFilter, IntPtr, int> setSerialNumber,
        Func<TFilter, IntPtr, int> setPort,
        Func<TFilter, IntPtr, int> setRemote,
        Func<TFilter, int, int> setActive,
        Func<TFilter, int, int> setAction,
        Func<TFilter, uint, int> setMaskedInterfaces,
        Func<THost, uint, IntPtr, int> insert)
        where TFilter : class
    {
        using var name = BStrHandle.Allocate(options.Name);
        var created = create(host, name.DangerousGetHandle());
        if (created.Result < 0)
        {
            if (created.Pointer != IntPtr.Zero) Marshal.Release(created.Pointer);
            HResult.ThrowIfFailed(created.Result, "IHost.CreateUSBDeviceFilter");
        }
        if (created.Pointer == IntPtr.Zero)
            throw new InvalidOperationException("IHost.CreateUSBDeviceFilter succeeded without returning a filter interface.");

        var filter = wrap(created.Pointer);
        try
        {
            SetUsbFilterString(filter, options.VendorId, setVendorId, "IUSBDeviceFilter.VendorId");
            SetUsbFilterString(filter, options.ProductId, setProductId, "IUSBDeviceFilter.ProductId");
            SetUsbFilterString(filter, options.Revision, setRevision, "IUSBDeviceFilter.Revision");
            SetUsbFilterString(filter, options.Manufacturer, setManufacturer, "IUSBDeviceFilter.Manufacturer");
            SetUsbFilterString(filter, options.Product, setProduct, "IUSBDeviceFilter.Product");
            SetUsbFilterString(filter, options.SerialNumber, setSerialNumber, "IUSBDeviceFilter.SerialNumber");
            SetUsbFilterString(filter, options.Port, setPort, "IUSBDeviceFilter.Port");
            SetUsbFilterString(filter, options.Remote, setRemote, "IUSBDeviceFilter.Remote");
            HResult.ThrowIfFailed(setActive(filter, options.Active ? 1 : 0), "IUSBDeviceFilter.Active");
            HResult.ThrowIfFailed(setAction(filter, (int)options.Action), "IHostUSBDeviceFilter.Action");
            HResult.ThrowIfFailed(setMaskedInterfaces(filter, options.MaskedInterfaces), "IUSBDeviceFilter.MaskedInterfaces");

            var filterPointer = ComObjectMarshaller.GetInterfacePointer<TFilter>(filter);
            try
            {
                HResult.ThrowIfFailed(insert(host, position, filterPointer), "IHost.InsertUSBDeviceFilter");
            }
            finally
            {
                Marshal.Release(filterPointer);
            }
        }
        finally
        {
            ComObjectMarshaller.Release(filter);
        }
    }

    private static void UpdateHostUsbDeviceFilterCore<THost, TFilter>(
        THost host,
        uint position,
        VirtualBoxUsbDeviceFilterOptions options,
        Func<THost, (int Result, IntPtr Pointer)> getFilters,
        Func<ComSafeArrayHandle, IReadOnlyList<TFilter>> readFilters,
        Func<TFilter, IntPtr, int> setName,
        Func<TFilter, IntPtr, int> setVendorId,
        Func<TFilter, IntPtr, int> setProductId,
        Func<TFilter, IntPtr, int> setRevision,
        Func<TFilter, IntPtr, int> setManufacturer,
        Func<TFilter, IntPtr, int> setProduct,
        Func<TFilter, IntPtr, int> setSerialNumber,
        Func<TFilter, IntPtr, int> setPort,
        Func<TFilter, IntPtr, int> setRemote,
        Func<TFilter, int, int> setActive,
        Func<TFilter, int, int> setAction,
        Func<TFilter, uint, int> setMaskedInterfaces)
        where TFilter : class
    {
        var response = getFilters(host);
        if (response.Result < 0)
        {
            if (response.Pointer != IntPtr.Zero)
                ComSafeArrayHandle.FromOwned(response.Pointer).Dispose();
            HResult.ThrowIfFailed(response.Result, "IHost.USBDeviceFilters");
        }
        if (response.Pointer == IntPtr.Zero)
            throw new InvalidOperationException("IHost.USBDeviceFilters succeeded without returning a SAFEARRAY.");

        using var safeArray = ComSafeArrayHandle.FromOwned(response.Pointer);
        var filters = readFilters(safeArray);
        try
        {
            if (position >= (uint)filters.Count)
                throw new ArgumentOutOfRangeException(nameof(position), position, "The host USB filter position is outside the current collection.");

            var filter = filters[(int)position];
            SetUsbFilterString(filter, options.Name, setName, "IUSBDeviceFilter.Name");
            SetUsbFilterString(filter, options.VendorId, setVendorId, "IUSBDeviceFilter.VendorId");
            SetUsbFilterString(filter, options.ProductId, setProductId, "IUSBDeviceFilter.ProductId");
            SetUsbFilterString(filter, options.Revision, setRevision, "IUSBDeviceFilter.Revision");
            SetUsbFilterString(filter, options.Manufacturer, setManufacturer, "IUSBDeviceFilter.Manufacturer");
            SetUsbFilterString(filter, options.Product, setProduct, "IUSBDeviceFilter.Product");
            SetUsbFilterString(filter, options.SerialNumber, setSerialNumber, "IUSBDeviceFilter.SerialNumber");
            SetUsbFilterString(filter, options.Port, setPort, "IUSBDeviceFilter.Port");
            SetUsbFilterString(filter, options.Remote, setRemote, "IUSBDeviceFilter.Remote");
            HResult.ThrowIfFailed(setActive(filter, options.Active ? 1 : 0), "IUSBDeviceFilter.Active");
            HResult.ThrowIfFailed(setAction(filter, (int)options.Action), "IHostUSBDeviceFilter.Action");
            HResult.ThrowIfFailed(setMaskedInterfaces(filter, options.MaskedInterfaces), "IUSBDeviceFilter.MaskedInterfaces");
        }
        finally
        {
            foreach (var filter in filters)
                ComObjectMarshaller.Release(filter);
        }
    }

    private static void SetUsbFilterString<TFilter>(
        TFilter filter,
        string? value,
        Func<TFilter, IntPtr, int> setter,
        string operation)
        where TFilter : class
    {
        if (value is null) return;
        using var valueHandle = BStrHandle.Allocate(value);
        HResult.ThrowIfFailed(setter(filter, valueHandle.DangerousGetHandle()), operation);
    }

    private IVirtualBoxRuntimeAdapter Adapter =>
        Volatile.Read(ref _adapter) ?? throw new ObjectDisposedException(nameof(VirtualBoxConnection));
}
